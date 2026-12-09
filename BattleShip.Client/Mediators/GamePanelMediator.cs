using System;
using System.Collections.Generic;
using BattleShip.Client.Views;
using BattleShip.Shared;

namespace BattleShip.Client.Mediators;

/// <summary>
/// Concrete mediator: owns the panels, routes what one panel reports to the
/// others, and keeps panels that change together (a board and the scoreboard,
/// the placement board and the ship list) in step.
/// </summary>
internal sealed class GamePanelMediator : IPanelMediator
{
    private readonly MainWindow _window;
    private readonly Avalonia.Controls.Panel _placementSlot;
    private readonly Avalonia.Controls.Panel _yourBoardSlot;
    private readonly Avalonia.Controls.Panel _enemyBoardSlot;
    private readonly Avalonia.Controls.Panel _scoreboardSlot;

    private readonly ControlsPanel _controls;
    private readonly ShipPanel _ships;
    private BoardPanel? _placementBoard;
    private BoardPanel? _yourBoard;
    private BoardPanel? _enemyBoard;
    private ScoreboardPanel? _scoreboard;

    public GamePanelMediator(
        MainWindow window,
        Avalonia.Controls.Panel controlsSlot,
        Avalonia.Controls.Panel shipSlot,
        Avalonia.Controls.Panel placementSlot,
        Avalonia.Controls.Panel yourBoardSlot,
        Avalonia.Controls.Panel enemyBoardSlot,
        Avalonia.Controls.Panel scoreboardSlot)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _placementSlot = placementSlot;
        _yourBoardSlot = yourBoardSlot;
        _enemyBoardSlot = enemyBoardSlot;
        _scoreboardSlot = scoreboardSlot;

        _controls = (ControlsPanel)PanelFactory.Create(PanelFactory.Controls, mediator: this);
        controlsSlot.Children.Add(_controls);

        _ships = (ShipPanel)PanelFactory.Create(PanelFactory.Ships, mediator: this);
        shipSlot.Children.Add(_ships);
    }

    // ---- Colleague -> mediator ------------------------------------------------

    public void Notify(Panel sender, PanelEvent panelEvent, GridPosition? cell = null)
    {
        switch (panelEvent)
        {
            case PanelEvent.CellClicked when cell is { } clicked && ReferenceEquals(sender, _placementBoard):
                OnPlacementCellClicked(clicked);
                break;
            case PanelEvent.CellClicked when cell is { } clicked && ReferenceEquals(sender, _enemyBoard):
                OnEnemyCellClicked(clicked);
                break;
            case PanelEvent.CellClicked when cell is { } clicked && ReferenceEquals(sender, _yourBoard):
                _window.SelectMoveCell(clicked, _yourBoard.IsSubmarineCell(clicked.X, clicked.Y));
                break;
            case PanelEvent.ReadyRequested when ReferenceEquals(sender, _ships):
                if (_ships.HasCompleteFleet)
                {
                    _window.SubmitFleet();
                }
                break;
            case PanelEvent.UndoRequested when ReferenceEquals(sender, _ships):
                _window.UndoPlacement();
                break;
            case PanelEvent.MoveRequested when ReferenceEquals(sender, _controls):
                _window.ToggleMoveMode();
                break;
        }
    }

    // A placement-board click only says "where"; the ship panel says "what" and "which way".
    private void OnPlacementCellClicked(GridPosition cell)
    {
        if (!_ships.CanPlaceSelectedShip)
        {
            return;
        }

        _window.PlaceShip(new ShipPlacement(cell.X, cell.Y, _ships.SelectedShipType, _ships.SelectedOrientation));
    }

    // An enemy-board click only says "where"; the controls panel says "how".
    private void OnEnemyCellClicked(GridPosition cell)
    {
        var lineOrientation = _controls.LineOrientationSelectedIndex == 1
            ? ShotOrientation.Vertical
            : ShotOrientation.Horizontal;
        _window.FireShot(_controls.SelectedShotStrategy, cell.X, cell.Y, lineOrientation);
    }

    // ---- Placement screen -----------------------------------------------------

    public bool CanPlaceShip(ShipType type) => _placementBoard is not null && _ships.CanPlaceShip(type);

    public bool CanUndo => _ships.CanUndo;

    public bool HasCompleteFleet => _ships.HasCompleteFleet;

    public int PointsRemaining => _ships.PointsRemaining;

    public void ResetFleet()
    {
        _ships.Reset();
        _ships.SetUndoEnabled(false);
    }

    public void ClearPlacementBoard() => _placementBoard = null;

    public void ShowPlacementBoard(CellState[] board, IEnumerable<ShipPlacement> placements)
    {
        _placementBoard = (BoardPanel)PanelFactory.Create(PanelFactory.Board, BoardCellOwner.Placement, board, this);
        foreach (var placement in placements)
        {
            _placementBoard.ApplyShipPlacement(placement);
        }

        _placementSlot.Children.Clear();
        _placementSlot.Children.Add(_placementBoard);
    }

    public void ShipPlaced(ShipPlacement placement, CellState[] board, IEnumerable<ShipPlacement> placements)
    {
        ShowPlacementBoard(board, placements);
        _ships.MarkShipPlaced(placement.Type);
    }

    public void ShipRemoved(ShipPlacement placement, CellState[] board, IEnumerable<ShipPlacement> placements)
    {
        ShowPlacementBoard(board, placements);
        _ships.MarkShipRemoved(placement.Type);
    }

    public void SetUndoEnabled(bool enabled) => _ships.SetUndoEnabled(enabled);

    public void MarkFleetReady() => _ships.MarkReady();

    public void CancelFleetReady() => _ships.CancelReady();

    // ---- Game screen ----------------------------------------------------------

    public void ShowGameBoards(CellState[] yourBoard, IReadOnlyList<GridPosition> submarineCells)
    {
        _yourBoardSlot.Children.Clear();
        _enemyBoardSlot.Children.Clear();

        ShowYourBoard(yourBoard, submarineCells);

        var hiddenEnemyBoard = new CellState[GridModel.Size * GridModel.Size];
        _enemyBoard = (BoardPanel)PanelFactory.Create(PanelFactory.Board, BoardCellOwner.Enemy, hiddenEnemyBoard, this);
        _enemyBoardSlot.Children.Add(_enemyBoard);

        _scoreboard = (ScoreboardPanel)PanelFactory.Create(PanelFactory.Scoreboard, mediator: this);
        _scoreboardSlot.Children.Clear();
        _scoreboardSlot.Children.Add(_scoreboard);
    }

    public void ShowYourBoard(CellState[] board, IReadOnlyList<GridPosition> submarineCells)
    {
        _yourBoardSlot.Children.Clear();
        _yourBoard = (BoardPanel)PanelFactory.Create(PanelFactory.Board, BoardCellOwner.Player, board, this);
        _yourBoard.SetSubmarineCells(submarineCells);
        _yourBoardSlot.Children.Add(_yourBoard);
    }

    /// <summary>
    /// Marks a shot on the right board and, for a hit, gives the shooter a point.
    /// </summary>
    public void ApplyShot(bool firedByYou, int x, int y, bool isHit, bool isObstacle, bool countScore = true)
    {
        var target = firedByYou ? _enemyBoard : _yourBoard;
        target?.ApplyShot(x, y, isHit, isObstacle);

        if (isHit && countScore)
        {
            _scoreboard?.AddPoint(isYou: firedByYou);
        }
    }

    public void SetAvailableShotStrategies(IEnumerable<ShotStrategyType> strategies) =>
        _controls.SetAvailableShotStrategies(strategies);

    public void SetMoveButton(bool isVisible, bool isEnabled, bool isMoveMode) =>
        _controls.SetMoveButton(isVisible, isEnabled, isMoveMode);

    public void SetSelectedMoveCell(GridPosition? cell) => _yourBoard?.SetSelectedMoveCell(cell);
}
