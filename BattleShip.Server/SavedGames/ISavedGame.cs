using BattleShip.Shared;

namespace BattleShip.Server.SavedGames;

/// <summary>
/// Proxy pattern – <b>Subject</b>. The common interface of the real saved game
/// (<see cref="SavedGame"/>) and of every proxy that stands in for it, so a proxy can be
/// used anywhere a saved game is expected.
/// </summary>
public interface ISavedGame
{
    /// <summary>Cheap metadata shown in the save list (file name, time, level, size).</summary>
    SavedGameInfo Info { get; }

    /// <summary>The heavy part: the fully deserialized game state.</summary>
    GameSessionSnapshot GetSnapshot();
}
