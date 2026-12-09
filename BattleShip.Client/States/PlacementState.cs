namespace BattleShip.Client.States;

/// <summary>
/// Both players are placing their fleets.
/// </summary>
public sealed class PlacementState : GameStateBase
{
    public override string Name => "ShipPlacement";

    public override bool CanStartPlacement => true;

    public override bool CanPlaceShips => true;

    public override bool CanStartGame => true;

    public override bool CanResumeGame => true;

    public override bool CanReturnToSearch => true;
}
