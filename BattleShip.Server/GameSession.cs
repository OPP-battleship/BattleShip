using BattleShip.Server.TurnActions;
using BattleShip.Server.ActionValidation;
using BattleShip.Shared;

namespace BattleShip.Server;

public class GameSession : IPrototype<GameSession>
{
    public string SessionId { get; } = Guid.NewGuid().ToString();
    public string PlayerAConnectionId { get; }
    public string PlayerBConnectionId { get; }

    public GridModel GridA { get; private set; }
    public GridModel GridB { get; private set; }

    public string CurrentTurnConnectionId { get; private set; }

    private LevelFactory _levelFactory;
    private readonly object _lock = new();
    private static readonly IGameActionValidationHandler<FireShotRequest> FireShotValidationChain =
        GameActionValidationChains.CreateFireShotChain();
    private static readonly IGameActionValidationHandler<MoveShipRequest> MoveShipValidationChain =
        GameActionValidationChains.CreateMoveShipChain();
    private bool _playerAReady;
    private bool _playerBReady;
    private bool _isGameStarted;
    private string? _winnerConnectionId;

    public bool IsGameOver
    {
        get
        {
            lock (_lock)
            {
                return _winnerConnectionId is not null;
            }
        }
    }

    public string? WinnerConnectionId
    {
        get
        {
            lock (_lock)
            {
                return _winnerConnectionId;
            }
        }
    }

    public GameSession(string playerA, string playerB, LevelFactory levelFactory)
    {
        PlayerAConnectionId = playerA;
        PlayerBConnectionId = playerB;
        _levelFactory = levelFactory;
        GridA = new GridModel(
            levelFactory.GetObstacles(BoardLayout.PlayerA),
            Array.Empty<PowerUp>());
        GridB = new GridModel(
            levelFactory.GetObstacles(BoardLayout.PlayerB),
            Array.Empty<PowerUp>());
        CurrentTurnConnectionId = playerA; // player A always go first
    }

    private GameSession(GameSession source)
    {
        lock (source._lock)
        {
            SessionId = source.SessionId;
            PlayerAConnectionId = source.PlayerAConnectionId;
            PlayerBConnectionId = source.PlayerBConnectionId;
            _levelFactory = source._levelFactory;
            GridA = source.GridA.Clone();
            GridB = source.GridB.Clone();
            CurrentTurnConnectionId = source.CurrentTurnConnectionId;
            _playerAReady = source._playerAReady;
            _playerBReady = source._playerBReady;
            _isGameStarted = source._isGameStarted;
            _winnerConnectionId = source._winnerConnectionId;
        }
    }

    private GameSession(string sessionId, string playerA, string playerB, LevelFactory levelFactory)
    {
        SessionId = sessionId;
        PlayerAConnectionId = playerA;
        PlayerBConnectionId = playerB;
        _levelFactory = levelFactory;
        GridA = new GridModel(levelFactory.GetObstacles(BoardLayout.PlayerA), Array.Empty<PowerUp>());
        GridB = new GridModel(levelFactory.GetObstacles(BoardLayout.PlayerB), Array.Empty<PowerUp>());
        CurrentTurnConnectionId = playerA;
    }

    private GameSession(GameSessionMemento memento, string playerA, string playerB)
        : this(memento.SessionId, playerA, playerB, memento.LevelFactory)
    {
        RestoreMemento(memento);
    }

    public GameSession Clone() => new(this);

    public bool IsGameStarted
    {
        get
        {
            lock (_lock)
            {
                return _isGameStarted;
            }
        }
    }

    internal GameSessionMemento CreateMemento()
    {
        lock (_lock)
        {
            return new GameSessionMemento(
                SessionId,
                _levelFactory,
                GridA.Clone(),
                GridB.Clone(),
                CurrentTurnConnectionId == PlayerAConnectionId,
                _playerAReady,
                _playerBReady,
                _isGameStarted,
                _winnerConnectionId);
        }
    }

    internal void RestoreMemento(GameSessionMemento memento)
    {
        ArgumentNullException.ThrowIfNull(memento);

        lock (_lock)
        {
            memento.RestoreTo(this);
        }
    }

    internal void RestoreState(
        string sessionId,
        LevelFactory levelFactory,
        GridModel gridA,
        GridModel gridB,
        bool isPlayerATurn,
        bool playerAReady,
        bool playerBReady,
        bool isGameStarted,
        string? winnerConnectionId)
    {
        if (sessionId != SessionId)
        {
            throw new InvalidOperationException("A game session can only restore its own memento.");
        }

        _levelFactory = levelFactory;
        GridA = gridA;
        GridB = gridB;
        CurrentTurnConnectionId = isPlayerATurn ? PlayerAConnectionId : PlayerBConnectionId;
        _playerAReady = playerAReady;
        _playerBReady = playerBReady;
        _isGameStarted = isGameStarted;
        _winnerConnectionId = winnerConnectionId;
    }

    public GameSessionSnapshot ToSnapshot() => CreateMemento().ToSnapshot();

    public static GameSession FromSnapshot(GameSessionSnapshot snapshot, string playerA, string playerB) =>
        new(GameSessionMemento.FromSnapshot(snapshot), playerA, playerB);

    public string OpponentOf(string connectionId) =>
        connectionId == PlayerAConnectionId ? PlayerBConnectionId : PlayerAConnectionId;

    internal GridModel GridOf(string connectionId) =>
        connectionId == PlayerAConnectionId ? GridA : GridB;

    internal bool IsParticipant(string connectionId) =>
        connectionId == PlayerAConnectionId || connectionId == PlayerBConnectionId;

    /// <summary>Lock shared with <see cref="TurnAction"/> so a whole turn runs atomically.</summary>
    internal object SyncRoot => _lock;

    /// <summary>Called by the <see cref="TurnAction"/> template method at the end of a turn.</summary>
    internal void PassTurnTo(string connectionId)
    {
        lock (_lock)
        {
            CurrentTurnConnectionId = connectionId;
        }
    }

    internal bool TryFireShotPattern(string shooterConnectionId, FireShotRequest request, out IReadOnlyList<ShotOutcome> outcomes)
    {
        outcomes = [];
        var results = new List<ShotOutcome>();

        lock (_lock)
        {
            if (!FireShotValidationChain.Handle(
                    new ActionValidationContext<FireShotRequest>(this, shooterConnectionId, request)))
            {
                return false;
            }

            var shooterGrid = GridOf(shooterConnectionId);
            bool shotAreaUpActive = shooterGrid.HasShotAreaUp;
            bool freeShotActive = shooterGrid.HasFreeShot;
            IShotStrategy strategy = ShotStrategyFactory.Create(request.Strategy, request.LineOrientation);
            if (shotAreaUpActive)
            {
                strategy = new ShotAreaUpShotStrategyAdapter(strategy);
            }

            var targets = strategy
                .GetTargets(request.OriginX, request.OriginY);
            if (targets.Count == 0) return false;

            var defenderId = OpponentOf(shooterConnectionId);
            var defenderGrid = GridOf(defenderId);

            var seenTargets = new HashSet<ShotTarget>();
            foreach (var target in targets)
            {
                if (!seenTargets.Add(target))
                {
                    continue;
                }

                if (!GridModel.IsInsideBounds(target.X, target.Y))
                {
                    continue;
                }

                var cellState = defenderGrid.GetCell(target.X, target.Y);
                bool isHit = cellState == CellState.Ship;
                bool isObstacle = cellState == CellState.Obstacle;
                if (!defenderGrid.TryMarkFired(target.X, target.Y, out var powerUp))
                {
                    continue;
                }

                PowerUpType? collectedPowerUp = null;
                if (powerUp is not null)
                {
                    new PowerUpAdapter(powerUp).ApplyTo(shooterGrid);
                    collectedPowerUp = powerUp.GetPowerUpType();
                }

                results.Add(new ShotOutcome(target.X, target.Y, isHit, isObstacle, collectedPowerUp));
            }

            if (results.Count == 0) return false;

            if (shotAreaUpActive)
            {
                shooterGrid.TryConsumeShotAreaUp();
            }

            if (freeShotActive)
            {
                shooterGrid.TryConsumeFreeShot();
            }

            if (defenderGrid.AreAllShipsSunk)
            {
                _winnerConnectionId = shooterConnectionId;
            }

            CurrentTurnConnectionId = shooterGrid.TryConsumeExtraTurn()
                ? shooterConnectionId
                : defenderId;
            outcomes = results;
            return true;
        }
    }

    internal bool TryMoveShip(string movingConnectionId, MoveShipRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_lock)
        {
            if (!MoveShipValidationChain.Handle(
                    new ActionValidationContext<MoveShipRequest>(this, movingConnectionId, request)) ||
                !GridOf(movingConnectionId).TryMoveShip(
                    request.FromX, request.FromY, request.DeltaX, request.DeltaY))
            {
                return false;
            }

            CurrentTurnConnectionId = OpponentOf(movingConnectionId);
            return true;
        }
    }

    internal bool TrySubmitShipPlacement(string connectionId, IReadOnlyList<ShipPlacement>? placements, out bool gameStarted)
    {
        gameStarted = false;

        lock (_lock)
        {
            if (_isGameStarted || (connectionId != PlayerAConnectionId && connectionId != PlayerBConnectionId))
            {
                return false;
            }

            bool isPlayerA = connectionId == PlayerAConnectionId;
            if ((isPlayerA && _playerAReady) || (!isPlayerA && _playerBReady))
            {
                return false;
            }

            if (!ShipPlacementRules.HasCompleteFleet(placements) || !GridOf(connectionId).TryPlaceShips(placements))
            {
                return false;
            }

            var boardLayout = isPlayerA ? BoardLayout.PlayerA : BoardLayout.PlayerB;
            var grid = GridOf(connectionId);
            var powerUps = _levelFactory.GetPowerUps(boardLayout, grid);
            if (!grid.TryAddPowerUps(powerUps))
            {
                throw new InvalidOperationException("Generated power-ups conflict with the placed fleet.");
            }

            if (isPlayerA)
            {
                _playerAReady = true;
            }
            else
            {
                _playerBReady = true;
            }

            if (_playerAReady && _playerBReady)
            {
                _isGameStarted = true;
                CurrentTurnConnectionId = PlayerAConnectionId;
                gameStarted = true;
            }

            return true;
        }
    }

    internal PlacementCompletedMessage? CreatePlacementCompletedMessage(string connectionId)
    {
        lock (_lock)
        {
            if (connectionId != PlayerAConnectionId && connectionId != PlayerBConnectionId)
            {
                return null;
            }

            return new PlacementCompletedMessage(SessionId, GridOf(connectionId).ToFlatArray());
        }
    }

    internal GameResumedMessage? CreateGameResumedMessage(string connectionId)
    {
        lock (_lock)
        {
            if (!_isGameStarted || (connectionId != PlayerAConnectionId && connectionId != PlayerBConnectionId))
            {
                return null;
            }

            var ownGrid = GridOf(connectionId);
            var enemyGrid = GridOf(OpponentOf(connectionId));

            return new GameResumedMessage(
                SessionId,
                IsYourTurn: connectionId == CurrentTurnConnectionId,
                ownGrid.ToUnfiredFlatArray(),
                ownGrid.GetShotMarks().ToArray(),
                enemyGrid.GetShotMarks().ToArray(),
                HasSubmarine: ownGrid.HasShip(ShipType.Submarine),
                SubmarineCells: ownGrid.GetShipCells(ShipType.Submarine));
        }
    }

    internal PlacementStartedMessage CreatePlacementStartedMessage(string connectionId)
    {
        lock (_lock)
        {
            return new PlacementStartedMessage(SessionId, GridOf(connectionId).ToFlatArray());
        }
    }

    internal GameStartedMessage? CreateGameStartedMessage(string connectionId)
    {
        lock (_lock)
        {
            if (!_isGameStarted || (connectionId != PlayerAConnectionId && connectionId != PlayerBConnectionId))
            {
                return null;
            }

            return new GameStartedMessage(
                SessionId,
                YouGoFirst: connectionId == PlayerAConnectionId,
                GridOf(connectionId).ToFlatArray(),
                GridOf(connectionId).GetAvailableShotStrategies().ToArray(),
                HasSubmarine: GridOf(connectionId).HasShip(ShipType.Submarine),
                SubmarineCells: GridOf(connectionId).GetShipCells(ShipType.Submarine));
        }
    }

    internal ShipMovedMessage CreateShipMovedMessage(string receivingConnectionId, string movingConnectionId)
    {
        lock (_lock)
        {
            bool isMovingPlayer = receivingConnectionId == movingConnectionId;
            var ownGrid = GridOf(receivingConnectionId);
            return new ShipMovedMessage(
                movingConnectionId,
                IsYourTurnNext: receivingConnectionId == CurrentTurnConnectionId,
                YourBoard: isMovingPlayer ? ownGrid.ToUnfiredFlatArray() : null,
                YourShotsAtYou: isMovingPlayer ? ownGrid.GetShotMarks().ToArray() : null,
                SubmarineCells: isMovingPlayer ? ownGrid.GetShipCells(ShipType.Submarine) : null);
        }
    }

    internal IReadOnlyList<ShotStrategyType> GetAvailableShotStrategies(string connectionId)
    {
        lock (_lock)
        {
            return GridOf(connectionId).GetAvailableShotStrategies();
        }
    }

    internal bool IsPlayersTurn(string connectionId)
    {
        lock (_lock)
        {
            return CurrentTurnConnectionId == connectionId;
        }
    }
}
