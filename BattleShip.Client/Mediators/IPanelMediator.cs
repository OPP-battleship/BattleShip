using BattleShip.Shared;

namespace BattleShip.Client.Mediators;

/// <summary>
/// Mediator: the panels report what happened here instead of talking to each
/// other or to the window, so none of them depends on the others.
/// </summary>
public interface IPanelMediator
{
    void Notify(Panel sender, PanelEvent panelEvent, GridPosition? cell = null);
}
