using BattleShip.Shared;

namespace BattleShip.Client.States;

/// <summary>
/// UI operations the game states drive; implemented by the main window.
/// </summary>
public interface IGameScreen
{
    void ShowSearching(string? status);

    void ShowPlacement(PlacementStartedMessage message);

    void ApplyPlacementCompleted(PlacementCompletedMessage message);

    void ShowGame(GameStartedMessage message);

    void ShowResumedGame(GameResumedMessage message);

    void ApplyShotResult(ShotResultMessage message);

    void ApplyShipMoved(ShipMovedMessage message);

    void ShowGameOver(bool youWon);
}
