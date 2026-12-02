using System;
using BattleShip.Shared;

namespace BattleShip.Client.States;

/// <summary>
/// Holds the current <see cref="IGameState"/> and delegates game events to it.
/// </summary>
public sealed class GameStateContext
{
    public GameStateContext(IGameScreen screen)
    {
        Screen = screen ?? throw new ArgumentNullException(nameof(screen));
        State = new SearchingState();
        State.Enter(this);
    }

    public IGameScreen Screen { get; }

    public IGameState State { get; private set; }

    public void TransitionTo(IGameState state)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        State.Enter(this);
    }

    public void OnPlacementStarted(PlacementStartedMessage message) => State.OnPlacementStarted(this, message);

    public void OnPlacementCompleted(PlacementCompletedMessage message) => State.OnPlacementCompleted(this, message);

    public void OnGameStarted(GameStartedMessage message) => State.OnGameStarted(this, message);

    public void OnGameResumed(GameResumedMessage message) => State.OnGameResumed(this, message);

    public void OnShotResult(ShotResultMessage message) => State.OnShotResult(this, message);

    public void OnShipMoved(ShipMovedMessage message) => State.OnShipMoved(this, message);

    public void OnGameOver(GameOverMessage message) => State.OnGameOver(this, message);

    public void OnOpponentDisconnected(OpponentDisconnectedMessage message) => State.OnOpponentDisconnected(this, message);

    public void RequestSearch() => State.OnSearchRequested(this);
}
