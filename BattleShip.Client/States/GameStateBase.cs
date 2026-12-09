namespace BattleShip.Client.States;

/// <summary>
/// Allows nothing by default; concrete states override only what they permit.
/// </summary>
public abstract class GameStateBase : IGameState
{
    public abstract string Name { get; }

    public virtual bool CanSearchForMatch => false;

    public virtual bool CanStartPlacement => false;

    public virtual bool CanPlaceShips => false;

    public virtual bool CanStartGame => false;

    public virtual bool CanResumeGame => false;

    public virtual bool CanPlay => false;

    public virtual bool CanEndGame => false;

    public virtual bool CanReturnToSearch => false;
}
