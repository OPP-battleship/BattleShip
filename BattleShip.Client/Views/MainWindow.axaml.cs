using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BattleShip.Client.Observers;
using BattleShip.Client.States;
using BattleShip.Shared;

namespace BattleShip.Client.Views;

public partial class MainWindow : Window, IGameEventObserver, IPlacementCommandReceiver, IConsoleCommandExecutor
{
    private const string ServerUrl = "http://localhost:5058";

    private readonly GameFacade _gameFacade = new(new ConnectionService());
    private readonly ShipPlacementClient _shipPlacementClient;
    private readonly IGameEventObserver _gameEventObserver;
    private readonly ControlsPanel _controlsPanel;
    private readonly ShipPanel _shipPanel;
    private readonly ConsoleCommandInterpreter _consoleCommandInterpreter = new();
    private ConsoleWindow? _consoleWindow;
    private IGameState _gameState = new SearchingState();

    private BoardPanel? _yourBoard;
    private BoardPanel? _enemyBoard;
    private BoardPanel? _placementBoard;
    private ScoreboardPanel? _scoreboard;
    private readonly PlacementCommandInvoker _placementCommands = new();
    private CellState[]? _placementBoardState;

    private string? _myConnectionId;
    private string? _sessionId;
    private string? _latestPowerUpNotice;
    private GridPosition? _moveOrigin;
    private bool _isMyTurn;
    private bool _isMoveMode;
    private bool _movePending;
    private bool _hasSubmarine;

    public MainWindow()
    {
        InitializeComponent();
        _shipPlacementClient = new ShipPlacementClient(_gameFacade);

        _controlsPanel = (ControlsPanel)PanelFactory.Create(PanelFactory.Controls);
        _controlsPanel.MoveRequested += OnMoveRequested;
        ControlsGrid.Children.Add(_controlsPanel);

        _shipPanel = (ShipPanel)PanelFactory.Create(PanelFactory.Ships);
        _shipPanel.ReadyRequested += OnReadyRequested;
        _shipPanel.UndoRequested += OnUndoRequested;
        ShipSelectionGrid.Children.Add(_shipPanel);

        SavedGamesPanel.IsVisible = App.IsDebugMode;
        ShowSearching(null);

        _gameEventObserver = new UiThreadGameEventObserverDecorator(
            new ExceptionHandlingGameEventObserverDecorator(
                new LoggingGameEventObserverDecorator(this)));
        _gameFacade.Subscribe(_gameEventObserver);
        Closed += (_, _) =>
        {
            _gameFacade.Unsubscribe(_gameEventObserver);
            _consoleWindow?.Close();
        };
    }

    private void OnOpenConsoleClicked(object? sender, RoutedEventArgs e)
    {
        if (_consoleWindow is { IsVisible: true })
        {
            _consoleWindow.Activate();
            return;
        }

        var consoleWindow = new ConsoleWindow();
        consoleWindow.CommandSubmitted += OnConsoleCommandSubmitted;
        consoleWindow.Closed += (_, _) =>
        {
            consoleWindow.CommandSubmitted -= OnConsoleCommandSubmitted;
            if (ReferenceEquals(_consoleWindow, consoleWindow))
            {
                _consoleWindow = null;
            }
        };
        _consoleWindow = consoleWindow;
        consoleWindow.Show(this);
    }

    private void OnConsoleCommandSubmitted(string input)
    {
        if (_consoleWindow is null)
        {
            return;
        }

        _consoleWindow.WriteLine($"> {input}");
        if (!_consoleCommandInterpreter.TryInterpret(input, out var expression, out var errorMessage))
        {
            _consoleWindow.WriteLine(errorMessage ?? "Invalid command.");
            return;
        }

        if (expression is null)
        {
            return;
        }

        if (expression is ExitExpression)
        {
            _consoleWindow.Close();
            return;
        }

        _consoleWindow.WriteLine(expression.Interpret(this) ?? "Command completed.");
    }

    private async void OnFindMatchClicked(object? sender, RoutedEventArgs e)
    {
        if (!_gameState.CanSearchForMatch)
        {
            return;
        }

        ReturnToSearch("Searching for an opponent...");
        FindMatchButton.IsEnabled = false;
        StatusText.Text = "Connecting...";

        try
        {
            await EnsureConnectedAsync();

            StatusText.Text = "Searching for an opponent...";
            await _gameFacade.FindMatchAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Connection failed: {ex.Message}";
            FindMatchButton.IsEnabled = true;
        }
    }

    private async Task EnsureConnectedAsync()
    {
        if (!_gameFacade.IsConnected)
        {
            await _gameFacade.ConnectAsync(ServerUrl);
        }

        _myConnectionId = _gameFacade.MyConnectionId;
    }

    private async void OnRefreshSavesClicked(object? sender, RoutedEventArgs e) => await RefreshSavedGamesAsync();

    private async Task RefreshSavedGamesAsync()
    {
        RefreshSavesButton.IsEnabled = false;
        try
        {
            await EnsureConnectedAsync();
            var saves = await _gameFacade.ListSavedGamesAsync();
            SavedGamesList.ItemsSource = saves.Select(save => new SavedGameListItem(save)).ToList();
            StatusText.Text = saves.Length == 0 ? "No saved games yet." : $"{saves.Length} saved game(s).";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not list saved games: {ex.Message}";
        }
        finally
        {
            RefreshSavesButton.IsEnabled = true;
        }
    }

    private async void OnLoadSaveClicked(object? sender, RoutedEventArgs e)
    {
        if (!_gameState.CanSearchForMatch)
        {
            return;
        }

        if (SavedGamesList.SelectedItem is not SavedGameListItem selected)
        {
            StatusText.Text = "Select a saved game first.";
            return;
        }

        ReturnToSearch("Searching for an opponent...");
        FindMatchButton.IsEnabled = false;
        LoadSaveButton.IsEnabled = false;
        StatusText.Text = "Connecting...";

        try
        {
            await EnsureConnectedAsync();
            StatusText.Text = $"Waiting for a second debug player to load {selected.Info.FileName}...";
            await _gameFacade.LoadSavedGameAsync(selected.Info.FileName);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not load the saved game: {ex.Message}";
            FindMatchButton.IsEnabled = true;
            LoadSaveButton.IsEnabled = true;
        }
    }

    private sealed record SavedGameListItem(SavedGameInfo Info)
    {
        public override string ToString() =>
            $"{Info.SavedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}  ·  {Info.LevelId}  ·  {Info.SizeBytes / 1024.0:0.0} KB";
    }

    private void TransitionTo(IGameState state) =>
        _gameState = state ?? throw new ArgumentNullException(nameof(state));

    private void ReturnToSearch(string status)
    {
        if (!_gameState.CanReturnToSearch) return;

        TransitionTo(new SearchingState());
        ShowSearching(status);
    }

    public void OnPlacementStarted(PlacementStartedMessage msg)
    {
        if (!_gameState.CanStartPlacement) return;

        TransitionTo(new PlacementState());
        ShowPlacement(msg);
    }

    public void OnPlacementCompleted(PlacementCompletedMessage msg)
    {
        if (!_gameState.CanPlaceShips) return;

        ApplyPlacementCompleted(msg);
    }

    public void OnGameStarted(GameStartedMessage msg)
    {
        if (!_gameState.CanStartGame) return;

        TransitionTo(new PlayingState());
        ShowGame(msg);
    }

    public void OnGameResumed(GameResumedMessage msg)
    {
        if (!_gameState.CanResumeGame) return;

        TransitionTo(new PlayingState());
        ShowResumedGame(msg);
    }

    public void OnShotResult(ShotResultMessage msg)
    {
        if (!_gameState.CanPlay) return;

        ApplyShotResult(msg);
    }

    public void OnShipMoved(ShipMovedMessage msg)
    {
        if (!_gameState.CanPlay) return;

        ApplyShipMoved(msg);
    }

    public void OnGameOver(GameOverMessage msg)
    {
        if (!_gameState.CanEndGame) return;

        TransitionTo(new GameOverState());
        ShowGameOver(msg.YouWon);
    }

    public void OnOpponentDisconnected(OpponentDisconnectedMessage msg) => ReturnToSearch("Opponent disconnected.");

    private void ShowPlacement(PlacementStartedMessage msg)
    {
        _sessionId = msg.SessionId;
        _placementBoardState = (CellState[])msg.Board.Clone();
        _shipPlacementClient.BeginPlacement(msg.Board);
        _shipPanel.Reset();
        _placementCommands.Clear();
        RefreshPlacementBoard();
        _shipPanel.SetUndoEnabled(false);

        MenuPanel.IsVisible = false;
        GamePanel.IsVisible = false;
        PlacementPanel.IsVisible = true;
        PlacementStatusText.Text = $"Select ships and click their starting cell. Spend all {ShipCatalogue.PointBudget} points. Ships cannot touch.";
    }

    private void ApplyPlacementCompleted(PlacementCompletedMessage msg)
    {
        if (msg.SessionId != _sessionId || _placementBoardState is null)
        {
            return;
        }

        _placementBoardState = (CellState[])msg.Board.Clone();
        RefreshPlacementBoard();
        PlacementStatusText.Text = "Ships placed. Power-ups have appeared. Waiting for your opponent...";
    }

    private void ShowGame(GameStartedMessage msg)
    {
        _sessionId = msg.SessionId;
        _latestPowerUpNotice = null;
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        _hasSubmarine = msg.HasSubmarine;
        _isMyTurn = msg.YouGoFirst;
        _controlsPanel.SetAvailableShotStrategies(msg.AvailableShotStrategies);
        BuildGrids(msg.YourBoard, msg.SubmarineCells ?? []);
        MoveHintText.IsVisible = false;
        MoveHintText.Text = "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";
        BuildScoreboard();
        PlacementPanel.IsVisible = false;
        GamePanel.IsVisible = true;
        UpdateTurnText();
    }

    private void ShowResumedGame(GameResumedMessage msg)
    {
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        _hasSubmarine = msg.HasSubmarine;
        _sessionId = msg.SessionId;
        _myConnectionId = _gameFacade.MyConnectionId;
        _isMyTurn = msg.IsYourTurn;
        BuildGrids(msg.YourBoard, msg.SubmarineCells ?? []);
        MoveHintText.IsVisible = false;
        MoveHintText.Text = "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";
        BuildScoreboard();

        foreach (var shot in msg.ShotsAtYou)
        {
            _yourBoard?.ApplyShot(shot.X, shot.Y, shot.IsHit, shot.IsObstacle);
            if (shot.IsHit)
            {
                _scoreboard?.AddPoint(isYou: false);
            }
        }

        foreach (var shot in msg.ShotsByYou)
        {
            _enemyBoard?.ApplyShot(shot.X, shot.Y, shot.IsHit, shot.IsObstacle);
            if (shot.IsHit)
            {
                _scoreboard?.AddPoint(isYou: true);
            }
        }

        MenuPanel.IsVisible = false;
        PlacementPanel.IsVisible = false;
        GamePanel.IsVisible = true;
        UpdateTurnText();
    }

    private void ApplyShotResult(ShotResultMessage msg)
    {
        _controlsPanel.SetAvailableShotStrategies(msg.AvailableShotStrategies);
        bool iShotThis = msg.ShooterConnectionId == _myConnectionId;
        if (iShotThis && msg.CollectedPowerUp is { } powerUp)
        {
            _latestPowerUpNotice = powerUp switch
            {
                PowerUpType.ShotAreaUp => "Shot Area Up collected; your next shot is enlarged.",
                PowerUpType.ExtraTurn => "Extra Turn collected.",
                PowerUpType.FreeShot => "Free Shot collected; any strategy is available for your next shot.",
                _ => "Power-up collected."
            };
        }

        var target = iShotThis ? _enemyBoard : _yourBoard;
        target?.ApplyShot(msg.X, msg.Y, msg.IsHit, msg.IsObstacle);

        if (msg.IsHit)
        {
            _scoreboard?.AddPoint(isYou: iShotThis);
        }

        _isMyTurn = msg.IsYourTurnNext;
        if (!_isMyTurn)
        {
            CancelMoveMode();
        }

        UpdateTurnText();
    }

    private void ApplyShipMoved(ShipMovedMessage msg)
    {
        if (msg.YourBoard is { } board)
        {
            BuildYourBoard(board, msg.SubmarineCells ?? []);
            foreach (var shot in msg.YourShotsAtYou ?? [])
            {
                _yourBoard?.ApplyShot(shot.X, shot.Y, shot.IsHit, shot.IsObstacle);
            }
        }

        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        MoveHintText.IsVisible = false;
        _isMyTurn = msg.IsYourTurnNext;
        MoveHintText.Text = "Submarine moved. The move used your turn.";
        UpdateTurnText();
    }

    private void ShowGameOver(bool youWon)
    {
        _isMyTurn = false;
        CancelMoveMode();
        _controlsPanel.SetMoveButton(false, false, false);
        TurnText.Text = "Game over";
        GameOverText.Text = youWon ? "You won!" : "You lost";
        GameOverPanel.IsVisible = true;
    }

    private void ShowSearching(string? status)
    {
        StatusText.Text = status ?? string.Empty;
        GameOverPanel.IsVisible = false;
        PlacementPanel.IsVisible = false;
        GamePanel.IsVisible = false;
        MenuPanel.IsVisible = true;
        FindMatchButton.IsEnabled = true;
        LoadSaveButton.IsEnabled = true;
        SavedGamesPanel.IsVisible = App.IsDebugMode;
        _isMyTurn = false;
        _sessionId = null;
        MoveHintText.IsVisible = false;
        _hasSubmarine = false;
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        _controlsPanel.SetMoveButton(false, false, false);
        _placementBoard = null;
        _placementBoardState = null;
        _placementCommands.Clear();
        _shipPanel.Reset();
        _shipPanel.SetUndoEnabled(false);
        _latestPowerUpNotice = null;
    }

    private void OnPlacementCellClicked(int x, int y)
    {
        if (!_gameState.CanPlaceShips || _placementBoard is null || !_shipPanel.CanPlaceSelectedShip)
        {
            return;
        }

        var placement = new ShipPlacement(x, y, _shipPanel.SelectedShipType, _shipPanel.SelectedOrientation);
        var failureMessage = TryPlaceShip(placement);
        if (failureMessage is not null)
        {
            PlacementStatusText.Text = failureMessage;
        }
    }

    private void OnUndoRequested()
    {
        var failureMessage = TryUndoPlacement();
        if (failureMessage is not null)
        {
            PlacementStatusText.Text = failureMessage;
        }
    }

    private string? TryPlaceShip(ShipPlacement placement)
    {
        if (_placementBoard is null || !_shipPanel.CanPlaceShip(placement.Type))
        {
            return "Ship placement is not available right now.";
        }

        var command = new PlaceShipCommand(this, placement);
        if (!_placementCommands.TryExecute(command, out var failureMessage))
        {
            return failureMessage ?? "That ship does not fit there. Check the board edges, obstacles, and spacing.";
        }

        _shipPanel.SetUndoEnabled(_placementCommands.CanUndo);
        return $"Placed {ShipCatalogue.GetDisplayName(placement.Type)} at ({placement.X}, {placement.Y}).";
    }

    private string? TryUndoPlacement()
    {
        if (!_shipPanel.CanUndo)
        {
            return _placementCommands.CanUndo
                ? "Cannot undo after the fleet has been submitted."
                : "Nothing to undo.";
        }

        if (!_placementCommands.TryUndo(out var failureMessage))
        {
            return failureMessage ?? "Nothing to undo.";
        }

        _shipPanel.SetUndoEnabled(_placementCommands.CanUndo);
        return "Undid the last ship placement.";
    }

    string? IConsoleCommandExecutor.PlaceShip(ShipPlacement placement) => TryPlaceShip(placement);

    string? IConsoleCommandExecutor.UndoPlacement() => TryUndoPlacement();

    private async void OnReadyRequested()
    {
        if (!_gameState.CanPlaceShips || !_shipPanel.HasCompleteFleet || string.IsNullOrEmpty(_sessionId))
        {
            return;
        }

        _shipPanel.MarkReady();
        PlacementStatusText.Text = "Fleet submitted. Waiting for your opponent to finish placing ships...";

        try
        {
            await _gameFacade.SubmitShipPlacementAsync(_sessionId, _shipPlacementClient.Placements);
        }
        catch (Exception ex)
        {
            _shipPanel.CancelReady();
            PlacementStatusText.Text = $"Could not submit fleet: {ex.Message}";
        }
    }

    public bool CanPlaceShip(ShipPlacement placement, out string failureMessage)
    {
        return _shipPlacementClient.CanPlaceShip(placement, out failureMessage);
    }

    public void CommitPlacement(ShipPlacement placement)
    {
        _shipPlacementClient.CommitPlacement(placement);
        RefreshPlacementBoard();
        _shipPanel.MarkShipPlaced(placement.Type);
        PlacementStatusText.Text = _shipPanel.HasCompleteFleet
            ? "All points spent. Select Ready to start when your opponent is ready."
            : $"Placed {ShipCatalogue.GetDisplayName(placement.Type)}. {_shipPanel.PointsRemaining} points remaining.";
    }

    public void RevertPlacement(ShipPlacement placement)
    {
        if (!_shipPlacementClient.RevertPlacement(placement))
        {
            return;
        }

        RefreshPlacementBoard();
        _shipPanel.MarkShipRemoved(placement.Type);
        PlacementStatusText.Text = _shipPlacementClient.Placements.Count == 0
            ? $"Select ships and spend all {ShipCatalogue.PointBudget} points. Ships cannot touch."
            : "Last placement undone. Select another ship to continue.";
    }

    private void RefreshPlacementBoard()
    {
        if (_placementBoardState is null)
        {
            return;
        }

        _placementBoard = (BoardPanel)PanelFactory.Create(PanelFactory.Board, BoardCellOwner.Placement, _placementBoardState, OnPlacementCellClicked);
        foreach (var placement in _shipPlacementClient.Placements)
        {
            _placementBoard.ApplyShipPlacement(placement);
        }

        PlacementGrid.Children.Clear();
        PlacementGrid.Children.Add(_placementBoard);
    }

    private void BuildGrids(CellState[] board, IReadOnlyList<GridPosition> submarineCells)
    {
        YourGrid.Children.Clear();
        EnemyGrid.Children.Clear();

        BuildYourBoard(board, submarineCells);

        var hiddenEnemyBoard = new CellState[GridModel.Size * GridModel.Size];
        _enemyBoard = (BattleShip.Client.BoardPanel)PanelFactory.Create(PanelFactory.Board, BoardCellOwner.Enemy, hiddenEnemyBoard,
            OnEnemyCellClicked);
        EnemyGrid.Children.Add(_enemyBoard);
    }

    private void BuildYourBoard(CellState[] board, IReadOnlyList<GridPosition> submarineCells)
    {
        YourGrid.Children.Clear();
        _yourBoard = (BattleShip.Client.BoardPanel)PanelFactory.Create(
            PanelFactory.Board, BoardCellOwner.Player, board, OnYourCellClicked);
        _yourBoard.SetSubmarineCells(submarineCells);
        YourGrid.Children.Add(_yourBoard);
    }

    private void BuildScoreboard()
    {
        _scoreboard = (BattleShip.Client.ScoreboardPanel)PanelFactory.Create(PanelFactory.Scoreboard);

        ScoreboardGrid.Children.Clear();
        ScoreboardGrid.Children.Add(_scoreboard);
    }
    private async void OnEnemyCellClicked(int x, int y)
    {
        if (!_gameState.CanPlay || !_isMyTurn || _isMoveMode || _movePending) return;

        var lineOrientation = _controlsPanel.LineOrientationSelectedIndex == 1
            ? ShotOrientation.Vertical
            : ShotOrientation.Horizontal;
        await _gameFacade.FireShotAsync(_controlsPanel.SelectedShotStrategy, x, y, lineOrientation);
    }

    private void OnMoveRequested()
    {
        if (!_gameState.CanPlay || !_hasSubmarine || !_isMyTurn || _movePending)
        {
            return;
        }

        _isMoveMode = !_isMoveMode;
        _moveOrigin = null;
        _yourBoard?.SetSelectedMoveCell(null);
        MoveHintText.IsVisible = _isMoveMode;
        MoveHintText.Text = _isMoveMode
            ? "Move mode: click a cell marked S to select your submarine."
            : "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";
        UpdateTurnText();
    }

    private async void OnYourCellClicked(int x, int y)
    {
        if (!_gameState.CanPlay || !_isMyTurn || !_isMoveMode || _movePending)
        {
            return;
        }

        var clicked = new GridPosition(x, y);
        if (_moveOrigin is null)
        {
            if (_yourBoard?.IsSubmarineCell(x, y) != true)
            {
                MoveHintText.Text = "That is not your submarine. Select a cell marked S on your board.";
                return;
            }

            _moveOrigin = clicked;
            _yourBoard?.SetSelectedMoveCell(clicked);
            MoveHintText.Text = "Submarine selected. Click a destination in a straight line, 1 or 2 cells away.";
            return;
        }

        var origin = _moveOrigin.Value;
        int deltaX = x - origin.X;
        int deltaY = y - origin.Y;
        int distance = Math.Abs(deltaX) + Math.Abs(deltaY);
        if ((deltaX == 0 && deltaY == 0) ||
            (deltaX != 0 && deltaY != 0) ||
            distance > 2)
        {
            MoveHintText.Text = "Invalid destination. Select a different cell in a straight line, up to 2 cells away.";
            return;
        }

        _movePending = true;
        UpdateTurnText();
        try
        {
            bool moved = await _gameFacade.MoveShipAsync(origin.X, origin.Y, deltaX, deltaY);
            if (!moved)
            {
                _movePending = false;
                _moveOrigin = null;
                _yourBoard?.SetSelectedMoveCell(null);
                MoveHintText.Text = "Move rejected. Choose an undamaged submarine and a legal destination.";
                _controlsPanel.SetMoveButton(_hasSubmarine, _isMyTurn && !_movePending, _isMoveMode);
            }
        }
        catch (Exception ex)
        {
            _movePending = false;
            _moveOrigin = null;
            _yourBoard?.SetSelectedMoveCell(null);
            MoveHintText.Text = $"Could not move ship: {ex.Message}";
            _controlsPanel.SetMoveButton(_hasSubmarine, _isMyTurn && !_movePending, _isMoveMode);
        }
    }

    private void CancelMoveMode()
    {
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        MoveHintText.IsVisible = false;
        _yourBoard?.SetSelectedMoveCell(null);
    }

    private async void OnSaveGameClicked(object? sender, RoutedEventArgs e)
    {
        SaveGameButton.IsEnabled = false;
        try
        {
            var fileName = await _gameFacade.SaveGameAsync();
            SaveStatusText.Text = $"Game saved to saves/{fileName}";
        }
        catch (Exception ex)
        {
            SaveStatusText.Text = $"Failed to save game: {ex.Message}";
        }
        finally
        {
            SaveGameButton.IsEnabled = true;
        }
    }

    private void UpdateTurnText()
    {
        var turn = _isMyTurn ? "Your turn" : "Opponent's turn";
        TurnText.Text = _latestPowerUpNotice is null
            ? turn
            : $"{turn} — {_latestPowerUpNotice}";
        _controlsPanel.SetMoveButton(
            _hasSubmarine,
            _isMyTurn && !_movePending,
            _isMoveMode);
    }
}
