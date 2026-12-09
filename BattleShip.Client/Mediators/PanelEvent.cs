namespace BattleShip.Client.Mediators;

/// <summary>
/// The things a panel can report to its mediator.
/// </summary>
public enum PanelEvent
{
    CellClicked,
    ReadyRequested,
    UndoRequested,
    MoveRequested
}
