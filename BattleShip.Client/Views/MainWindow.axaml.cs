using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BattleShip.Client.Mediators;
using BattleShip.Client.Observers;
using BattleShip.Client.States;
using BattleShip.Shared;

namespace BattleShip.Client.Views;

public partial class MainWindow : Window, IGameEventObserver, IPlacementCommandReceiver, IConsoleCommandContext
{
    private const string ServerUrl = "http://localhost:5058";

    private readonly GameFacade _gameFacade = new(new ConnectionService());
    private readonly ShipPlacementClient _shipPlacementClient;
    private readonly IGameEventObserver _gameEventObserver;
    private readonly GamePanelMediator _panels;
    private readonly ConsoleCommandParser _consoleCommandParser = new();
    private readonly HashSet<ShotStrategyType> _availableShotStrategies = new();
    private ConsoleWindow? _consoleWindow;
    private IGameState _gameState = new SearchingState();

    private readonly PlacementCommandInvoker _placementCommands = new();
    private CellState[]? _placementBoardState;

    private string? _myConnectionId;
    private string? _sessionId;
    private string? _latestPowerUpNotice;
    private GridPosition? _moveOrigin;
    private bool _isMyTurn;
    private bool _isMoveMode;
    private bool _movePending;
    private bool _shotPending;
    private bool _hasSubmarine;
    private bool _hasAvailableShotStrategies;

    public MainWindow()
    {
        InitializeComponent();
        _shipPlacementClient = new ShipPlacementClient(_gameFacade);

        _panels = new GamePanelMediator(
            this, ControlsGrid, ShipSelectionGrid, PlacementGrid, YourGrid, EnemyGrid, ScoreboardGrid);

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

    private async Task OnConsoleCommandSubmitted(string input)
    {
        var consoleWindow = _consoleWindow;
        if (consoleWindow is null)
        {
            return;
        }

        consoleWindow.WriteLine($"> {input}");
        if (!_consoleCommandParser.TryParse(input, out var expression, out var errorMessage))
        {
            consoleWindow.WriteLine(errorMessage ?? "Invalid command.");
            return;
        }

        if (expression is null)
        {
            return;
        }

        try
        {
            var result = await expression.InterpretAsync(this);
            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                consoleWindow.WriteLine(result.Message);
            }

            if (result.ExitRequested)
            {
                consoleWindow.Close();
            }
        }
        catch (Exception ex)
        {
            consoleWindow.WriteLine($"Command failed: {ex.Message}");
        }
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
        _panels.ResetFleet();
        _placementCommands.Clear();
        RefreshPlacementBoard();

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
        SetAvailableShotStrategies(msg.AvailableShotStrategies);
        _panels.ShowGameBoards(msg.YourBoard, msg.SubmarineCells ?? []);
        MoveHintText.IsVisible = false;
        MoveHintText.Text = "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";
        PlacementPanel.IsVisible = false;
        GamePanel.IsVisible = true;
        UpdateTurnText();
    }

    private void SetAvailableShotStrategies(IEnumerable<ShotStrategyType> strategies)
    {
        _availableShotStrategies.Clear();
        _availableShotStrategies.Add(ShotStrategyType.Single);
        _availableShotStrategies.UnionWith(strategies);
        _hasAvailableShotStrategies = true;
        _panels.SetAvailableShotStrategies(_availableShotStrategies);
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
        _availableShotStrategies.Clear();
        _hasAvailableShotStrategies = false;
        _panels.ShowGameBoards(msg.YourBoard, msg.SubmarineCells ?? []);
        MoveHintText.IsVisible = false;
        MoveHintText.Text = "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";

        foreach (var shot in msg.ShotsAtYou)
        {
            _panels.ApplyShot(firedByYou: false, shot.X, shot.Y, shot.IsHit, shot.IsObstacle);
        }

        foreach (var shot in msg.ShotsByYou)
        {
            _panels.ApplyShot(firedByYou: true, shot.X, shot.Y, shot.IsHit, shot.IsObstacle);
        }

        MenuPanel.IsVisible = false;
        PlacementPanel.IsVisible = false;
        GamePanel.IsVisible = true;
        UpdateTurnText();
    }

    private void ApplyShotResult(ShotResultMessage msg)
    {
        SetAvailableShotStrategies(msg.AvailableShotStrategies);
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

        _panels.ApplyShot(iShotThis, msg.X, msg.Y, msg.IsHit, msg.IsObstacle);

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
            _panels.ShowYourBoard(board, msg.SubmarineCells ?? []);
            foreach (var shot in msg.YourShotsAtYou ?? [])
            {
                _panels.ApplyShot(firedByYou: false, shot.X, shot.Y, shot.IsHit, shot.IsObstacle, countScore: false);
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
        _panels.SetMoveButton(false, false, false);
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
        _availableShotStrategies.Clear();
        _hasAvailableShotStrategies = false;
        _sessionId = null;
        MoveHintText.IsVisible = false;
        _hasSubmarine = false;
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        _panels.SetMoveButton(false, false, false);
        _panels.ClearPlacementBoard();
        _placementBoardState = null;
        _placementCommands.Clear();
        _panels.ResetFleet();
        _latestPowerUpNotice = null;
    }

    internal void PlaceShip(ShipPlacement placement)
    {
        var result = TryPlaceShip(placement);
        if (!result.Succeeded)
        {
            PlacementStatusText.Text = result.Message;
        }
    }

    internal void UndoPlacement()
    {
        var result = TryUndoPlacement();
        if (!result.Succeeded)
        {
            PlacementStatusText.Text = result.Message;
        }
    }

    private CommandExecutionResult TryPlaceShip(ShipPlacement placement)
    {
        if (!_gameState.CanPlaceShips || !_panels.CanPlaceShip(placement.Type))
        {
            return CommandExecutionResult.Failure("Ship placement is not available right now.");
        }

        var command = new PlaceShipCommand(this, placement);
        if (!_placementCommands.TryExecute(command, out var failureMessage))
        {
            return CommandExecutionResult.Failure(
                failureMessage ?? "That ship does not fit there. Check the board edges, obstacles, and spacing.");
        }

        _panels.SetUndoEnabled(_placementCommands.CanUndo);
        return CommandExecutionResult.Success(
            $"Placed {ShipCatalogue.GetDisplayName(placement.Type)} at ({placement.X}, {placement.Y}).");
    }

    private CommandExecutionResult TryUndoPlacement()
    {
        if (!_panels.CanUndo)
        {
            return CommandExecutionResult.Failure(_placementCommands.CanUndo
                ? "Cannot undo after the fleet has been submitted."
                : "Nothing to undo.");
        }

        if (!_placementCommands.TryUndo(out var failureMessage))
        {
            return CommandExecutionResult.Failure(failureMessage ?? "Nothing to undo.");
        }

        _panels.SetUndoEnabled(_placementCommands.CanUndo);
        return CommandExecutionResult.Success("Undid the last ship placement.");
    }

    CommandExecutionResult IConsoleCommandContext.PlaceShip(ShipPlacement placement) => TryPlaceShip(placement);

    CommandExecutionResult IConsoleCommandContext.UndoPlacement() => TryUndoPlacement();

    CommandExecutionResult IConsoleCommandContext.DescribeFleet()
    {
        var report = new FleetReportVisitor();
        foreach (var placement in _shipPlacementClient.Placements)
        {
            ShipCatalogue.Create(placement.Type).Accept(report);
        }

        return CommandExecutionResult.Success(report.GetReport());
    }

    internal async void SubmitFleet()
    {
        if (!_gameState.CanPlaceShips || !_panels.HasCompleteFleet || string.IsNullOrEmpty(_sessionId))
        {
            return;
        }

        _panels.MarkFleetReady();
        PlacementStatusText.Text = "Fleet submitted. Waiting for your opponent to finish placing ships...";

        try
        {
            await _gameFacade.SubmitShipPlacementAsync(_sessionId, _shipPlacementClient.Placements);
        }
        catch (Exception ex)
        {
            _panels.CancelFleetReady();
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
        if (_placementBoardState is not null)
        {
            _panels.ShipPlaced(placement, _placementBoardState, _shipPlacementClient.Placements);
        }

        PlacementStatusText.Text = _panels.HasCompleteFleet
            ? "All points spent. Select Ready to start when your opponent is ready."
            : $"Placed {ShipCatalogue.GetDisplayName(placement.Type)}. {_panels.PointsRemaining} points remaining.";
    }

    public void RevertPlacement(ShipPlacement placement)
    {
        if (!_shipPlacementClient.RevertPlacement(placement))
        {
            return;
        }

        if (_placementBoardState is not null)
        {
            _panels.ShipRemoved(placement, _placementBoardState, _shipPlacementClient.Placements);
        }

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

        _panels.ShowPlacementBoard(_placementBoardState, _shipPlacementClient.Placements);
    }

    internal async void FireShot(ShotStrategyType strategy, int x, int y, ShotOrientation lineOrientation)
    {
        var result = await ExecuteFireShotAsync(strategy, new GridPosition(x, y), lineOrientation);
        if (!result.Succeeded)
        {
            TurnText.Text = result.Message;
        }
    }

    private async Task<CommandExecutionResult> ExecuteFireShotAsync(
        ShotStrategyType strategy,
        GridPosition origin,
        ShotOrientation orientation)
    {
        if (_shotPending)
        {
            return CommandExecutionResult.Failure("Wait for the previous shot to finish.");
        }

        if (!_gameState.CanPlay || !_isMyTurn || _isMoveMode || _movePending)
        {
            return CommandExecutionResult.Failure("You cannot fire right now.");
        }

        if (_hasAvailableShotStrategies && !_availableShotStrategies.Contains(strategy))
        {
            return CommandExecutionResult.Failure($"The {strategy} shot strategy is not currently available.");
        }

        _shotPending = true;
        try
        {
            var response = await _gameFacade.FireShotAsync(strategy, origin.X, origin.Y, orientation);
            if (!response.Accepted)
            {
                return CommandExecutionResult.Failure("The server rejected the shot.");
            }

            if (_gameState.CanPlay)
            {
                _isMyTurn = response.IsYourTurnNext;
                if (!_isMyTurn)
                {
                    CancelMoveMode();
                }

                UpdateTurnText();
            }

            string turn = response.IsYourTurnNext ? "You keep the turn." : "Your turn is over.";
            return CommandExecutionResult.Success($"Fired {strategy} shot at ({origin.X}, {origin.Y}). {turn}");
        }
        catch (Exception ex)
        {
            return CommandExecutionResult.Failure($"Could not fire: {ex.Message}");
        }
        finally
        {
            _shotPending = false;
        }
    }

    int IConsoleCommandContext.BoardSize => GridModel.Size;

    Task<CommandExecutionResult> IConsoleCommandContext.FireShotAsync(
        ShotStrategyType strategy,
        GridPosition origin,
        ShotOrientation orientation) => ExecuteFireShotAsync(strategy, origin, orientation);

    internal void ToggleMoveMode()
    {
        if (!_gameState.CanPlay || !_hasSubmarine || !_isMyTurn || _movePending)
        {
            return;
        }

        _isMoveMode = !_isMoveMode;
        _moveOrigin = null;
        _panels.SetSelectedMoveCell(null);
        MoveHintText.IsVisible = _isMoveMode;
        MoveHintText.Text = _isMoveMode
            ? "Move mode: click a cell marked S to select your submarine."
            : "Click a cell marked S to select your submarine, then a straight-line destination up to 2 cells away. Moving uses your turn.";
        UpdateTurnText();
    }

    internal async void SelectMoveCell(GridPosition clicked, bool isSubmarineCell)
    {
        if (!_gameState.CanPlay || !_isMyTurn || !_isMoveMode || _movePending)
        {
            return;
        }

        if (_moveOrigin is null)
        {
            if (!isSubmarineCell)
            {
                MoveHintText.Text = "That is not your submarine. Select a cell marked S on your board.";
                return;
            }

            _moveOrigin = clicked;
            _panels.SetSelectedMoveCell(clicked);
            MoveHintText.Text = "Submarine selected. Click a destination in a straight line, 1 or 2 cells away.";
            return;
        }

        var origin = _moveOrigin.Value;
        int deltaX = clicked.X - origin.X;
        int deltaY = clicked.Y - origin.Y;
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
                _panels.SetSelectedMoveCell(null);
                MoveHintText.Text = "Move rejected. Choose an undamaged submarine and a legal destination.";
                _panels.SetMoveButton(_hasSubmarine, _isMyTurn && !_movePending, _isMoveMode);
            }
        }
        catch (Exception ex)
        {
            _movePending = false;
            _moveOrigin = null;
            _panels.SetSelectedMoveCell(null);
            MoveHintText.Text = $"Could not move ship: {ex.Message}";
            _panels.SetMoveButton(_hasSubmarine, _isMyTurn && !_movePending, _isMoveMode);
        }
    }

    private void CancelMoveMode()
    {
        _isMoveMode = false;
        _moveOrigin = null;
        _movePending = false;
        MoveHintText.IsVisible = false;
        _panels.SetSelectedMoveCell(null);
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
        _panels.SetMoveButton(
            _hasSubmarine,
            _isMyTurn && !_movePending,
            _isMoveMode);
    }
}
