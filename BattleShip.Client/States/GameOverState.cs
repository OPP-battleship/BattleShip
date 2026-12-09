namespace BattleShip.Client.States;

/// <summary>
/// The match has ended; the player may search for a new opponent.
/// </summary>
public sealed class GameOverState : GameStateBase
{
    public override string Name => "GameOver";

    public override bool CanSearchForMatch => true;

    public override bool CanReturnToSearch => true;
}
