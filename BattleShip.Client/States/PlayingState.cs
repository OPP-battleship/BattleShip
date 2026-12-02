using BattleShip.Shared;

namespace BattleShip.Client.States;

public sealed class PlayingState : GameStateBase
{
    public override string Name => "Playing";

    public override bool CanPlay => true;

    public override void Enter(GameStateContext context)
    {
    }

    public override void OnGameStarted(GameStateContext context, GameStartedMessage message) =>
        context.Screen.ShowGame(message);

    public override void OnGameResumed(GameStateContext context, GameResumedMessage message) =>
        context.Screen.ShowResumedGame(message);

    public override void OnShotResult(GameStateContext context, ShotResultMessage message) =>
        context.Screen.ApplyShotResult(message);

    public override void OnShipMoved(GameStateContext context, ShipMovedMessage message) =>
        context.Screen.ApplyShipMoved(message);

    public override void OnGameOver(GameStateContext context, GameOverMessage message) =>
        context.TransitionTo(new GameOverState(message.YouWon));
}
