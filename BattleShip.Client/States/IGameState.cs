namespace BattleShip.Client.States;

/// <summary>
/// State: describes what the player and the incoming server events are allowed
/// to do while the client is in this state. The window decides the transitions.
/// </summary>
public interface IGameState
{
    string Name { get; }

    /// <summary>The player may start matchmaking or load a saved game.</summary>
    bool CanSearchForMatch { get; }

    /// <summary>A placement-started event may open the placement screen.</summary>
    bool CanStartPlacement { get; }

    /// <summary>The player may place ships and receive placement updates.</summary>
    bool CanPlaceShips { get; }

    /// <summary>A game-started event may open the game screen.</summary>
    bool CanStartGame { get; }

    /// <summary>A game-resumed event may restore a game in progress.</summary>
    bool CanResumeGame { get; }

    /// <summary>The player may shoot and move ships, and receive their results.</summary>
    bool CanPlay { get; }

    /// <summary>A game-over event may end the match.</summary>
    bool CanEndGame { get; }

    /// <summary>The client may go back to the start screen (new search or opponent left).</summary>
    bool CanReturnToSearch { get; }
}
