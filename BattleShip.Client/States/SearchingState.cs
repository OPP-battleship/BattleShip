using BattleShip.Shared;

namespace BattleShip.Client.States;

/// <summary>
/// Start screen: the player is idle or waiting in the matchmaking queue.
/// </summary>
public sealed class SearchingState(string? status = null) : GameStateBase
{
    public override string Name => "Searching";

    public override bool CanSearchForMatch => true;

    public override void Enter(GameStateContext context) => context.Screen.ShowSearching(status);

    public override void OnPlacementStarted(GameStateContext context, PlacementStartedMessage message)
    {
        context.TransitionTo(new PlacementState());
        context.State.OnPlacementStarted(context, message);
    }

    public override void OnGameResumed(GameStateContext context, GameResumedMessage message)
    {
        context.TransitionTo(new PlayingState());
        context.State.OnGameResumed(context, message);
    }

    public override void OnOpponentDisconnected(GameStateContext context, OpponentDisconnectedMessage message)
    {
    }
}
