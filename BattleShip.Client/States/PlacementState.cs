using BattleShip.Shared;

namespace BattleShip.Client.States;

public sealed class PlacementState : GameStateBase
{
    public override string Name => "ShipPlacement";

    public override bool CanPlaceShips => true;

    public override void Enter(GameStateContext context)
    {
    }

    public override void OnPlacementStarted(GameStateContext context, PlacementStartedMessage message) =>
        context.Screen.ShowPlacement(message);

    public override void OnPlacementCompleted(GameStateContext context, PlacementCompletedMessage message) =>
        context.Screen.ApplyPlacementCompleted(message);

    public override void OnGameStarted(GameStateContext context, GameStartedMessage message)
    {
        context.TransitionTo(new PlayingState());
        context.State.OnGameStarted(context, message);
    }

    public override void OnGameResumed(GameStateContext context, GameResumedMessage message)
    {
        context.TransitionTo(new PlayingState());
        context.State.OnGameResumed(context, message);
    }
}
