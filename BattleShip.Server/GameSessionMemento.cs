using BattleShip.Shared;

namespace BattleShip.Server;

internal sealed class GameSessionMemento
{
    private readonly string _sessionId;
    private readonly LevelFactory _levelFactory;
    private readonly GridModel _gridA;
    private readonly GridModel _gridB;
    private readonly bool _isPlayerATurn;
    private readonly bool _playerAReady;
    private readonly bool _playerBReady;
    private readonly bool _isGameStarted;
    private readonly string? _winnerConnectionId;

    internal GameSessionMemento(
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
        _sessionId = sessionId;
        _levelFactory = levelFactory;
        _gridA = gridA;
        _gridB = gridB;
        _isPlayerATurn = isPlayerATurn;
        _playerAReady = playerAReady;
        _playerBReady = playerBReady;
        _isGameStarted = isGameStarted;
        _winnerConnectionId = winnerConnectionId;
    }

    internal string SessionId => _sessionId;
    internal LevelFactory LevelFactory => _levelFactory;

    internal static GameSessionMemento FromSnapshot(GameSessionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        LevelFactory levelFactory = snapshot.LevelId switch
        {
            "Level1" => new Level1Factory(),
            "Level2" => new Level2Factory(),
            _ => throw new ArgumentException($"Unknown level '{snapshot.LevelId}'.", nameof(snapshot))
        };

        var gridA = GridModel.FromFlatArray(
            snapshot.GridA.Select(c => (CellState)c).ToArray(),
            snapshot.ShotsA.Length == 0 ? null : snapshot.ShotsA,
            snapshot.PowerUpsA.Length == 0 ? null : snapshot.PowerUpsA,
            snapshot.ShotAreaUpA,
            snapshot.ExtraTurnsA,
            snapshot.FreeShotsA,
            snapshot.ShipsA,
            levelFactory.CreatePowerUp);
        var gridB = GridModel.FromFlatArray(
            snapshot.GridB.Select(c => (CellState)c).ToArray(),
            snapshot.ShotsB.Length == 0 ? null : snapshot.ShotsB,
            snapshot.PowerUpsB.Length == 0 ? null : snapshot.PowerUpsB,
            snapshot.ShotAreaUpB,
            snapshot.ExtraTurnsB,
            snapshot.FreeShotsB,
            snapshot.ShipsB,
            levelFactory.CreatePowerUp);

        return new GameSessionMemento(
            snapshot.SessionId,
            levelFactory,
            gridA,
            gridB,
            snapshot.IsPlayerATurn,
            snapshot.PlayerAReady,
            snapshot.PlayerBReady,
            snapshot.IsGameStarted,
            winnerConnectionId: null);
    }

    internal GameSessionSnapshot ToSnapshot() =>
        new()
        {
            SessionId = _sessionId,
            LevelId = _levelFactory.LevelId,
            GridA = _gridA.ToFlatArray().Select(c => (int)c).ToArray(),
            GridB = _gridB.ToFlatArray().Select(c => (int)c).ToArray(),
            ShipsA = _gridA.GetShipSnapshots(),
            ShipsB = _gridB.GetShipSnapshots(),
            ShotsA = _gridA.ToShotCodes(),
            ShotsB = _gridB.ToShotCodes(),
            PowerUpsA = _gridA.ToPowerUpCodes(),
            PowerUpsB = _gridB.ToPowerUpCodes(),
            ShotAreaUpA = _gridA.GetPowerUpCounts().ShotAreaUp,
            ShotAreaUpB = _gridB.GetPowerUpCounts().ShotAreaUp,
            ExtraTurnsA = _gridA.GetPowerUpCounts().ExtraTurn,
            ExtraTurnsB = _gridB.GetPowerUpCounts().ExtraTurn,
            FreeShotsA = _gridA.GetPowerUpCounts().FreeShot,
            FreeShotsB = _gridB.GetPowerUpCounts().FreeShot,
            IsPlayerATurn = _isPlayerATurn,
            PlayerAReady = _playerAReady,
            PlayerBReady = _playerBReady,
            IsGameStarted = _isGameStarted,
            Timestamp = DateTime.UtcNow
        };

    internal void RestoreTo(GameSession session) =>
        session.RestoreState(
            _sessionId,
            _levelFactory,
            _gridA.Clone(),
            _gridB.Clone(),
            _isPlayerATurn,
            _playerAReady,
            _playerBReady,
            _isGameStarted,
            _winnerConnectionId);
}
