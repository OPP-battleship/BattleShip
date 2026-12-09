namespace BattleShip.Client.States;

/// <summary>
/// The match is in progress: players take turns shooting and moving ships.
/// </summary>
public sealed class PlayingState : GameStateBase
{
    public override string Name => "Playing";

    public override bool CanStartGame => true;

    public override bool CanResumeGame => true;

    public override bool CanPlay => true;

    public override bool CanEndGame => true;

    public override bool CanReturnToSearch => true;
}
