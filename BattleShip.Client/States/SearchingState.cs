namespace BattleShip.Client.States;

/// <summary>
/// Start screen: the player is idle or waiting in the matchmaking queue.
/// </summary>
public sealed class SearchingState : GameStateBase
{
    public override string Name => "Searching";

    public override bool CanSearchForMatch => true;

    public override bool CanStartPlacement => true;

    public override bool CanResumeGame => true;
}
