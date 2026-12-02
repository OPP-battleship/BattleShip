using BattleShip.Shared;

namespace BattleShip.Client.States;

/// <summary>
/// Ignores every event by default; concrete states override only what they accept.
/// </summary>
public abstract class GameStateBase : IGameState
{
    public abstract string Name { get; }

    public virtual bool CanSearchForMatch => false;

    public virtual bool CanPlaceShips => false;

    public virtual bool CanPlay => false;

    public abstract void Enter(GameStateContext context);

    public virtual void OnPlacementStarted(GameStateContext context, PlacementStartedMessage message)
    {
    }

    public virtual void OnPlacementCompleted(GameStateContext context, PlacementCompletedMessage message)
    {
    }

    public virtual void OnGameStarted(GameStateContext context, GameStartedMessage message)
    {
    }

    public virtual void OnGameResumed(GameStateContext context, GameResumedMessage message)
    {
    }

    public virtual void OnShotResult(GameStateContext context, ShotResultMessage message)
    {
    }

    public virtual void OnShipMoved(GameStateContext context, ShipMovedMessage message)
    {
    }

    public virtual void OnGameOver(GameStateContext context, GameOverMessage message)
    {
    }

    // A lost opponent always sends the player back to the start screen.
    public virtual void OnOpponentDisconnected(GameStateContext context, OpponentDisconnectedMessage message) =>
        context.TransitionTo(new SearchingState("Opponent disconnected."));

    public virtual void OnSearchRequested(GameStateContext context)
    {
    }
}
