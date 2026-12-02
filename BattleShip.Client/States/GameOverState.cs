namespace BattleShip.Client.States;

/// <summary>
/// The match has ended; the player may search for a new opponent.
/// </summary>
public sealed class GameOverState(bool youWon) : GameStateBase
{
    public override string Name => "GameOver";

    public override bool CanSearchForMatch => true;

    public override void Enter(GameStateContext context) => context.Screen.ShowGameOver(youWon);

    public override void OnSearchRequested(GameStateContext context) =>
        context.TransitionTo(new SearchingState("Searching for an opponent..."));
}
