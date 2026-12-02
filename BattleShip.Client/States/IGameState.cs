using BattleShip.Shared;

namespace BattleShip.Client.States;

public interface IGameState
{
    string Name { get; }

    bool CanSearchForMatch { get; }

    bool CanPlaceShips { get; }

    bool CanPlay { get; }

    void Enter(GameStateContext context);

    void OnPlacementStarted(GameStateContext context, PlacementStartedMessage message);

    void OnPlacementCompleted(GameStateContext context, PlacementCompletedMessage message);

    void OnGameStarted(GameStateContext context, GameStartedMessage message);

    void OnGameResumed(GameStateContext context, GameResumedMessage message);

    void OnShotResult(GameStateContext context, ShotResultMessage message);

    void OnShipMoved(GameStateContext context, ShipMovedMessage message);

    void OnGameOver(GameStateContext context, GameOverMessage message);

    void OnOpponentDisconnected(GameStateContext context, OpponentDisconnectedMessage message);

    void OnSearchRequested(GameStateContext context);
}
