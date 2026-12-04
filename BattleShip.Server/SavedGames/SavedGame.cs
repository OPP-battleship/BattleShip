using System.Text.Json;
using BattleShip.Shared;

namespace BattleShip.Server.SavedGames;

/// <summary>
/// Proxy pattern – <b>RealSubject</b>. A saved game that is fully loaded: the constructor reads
/// the whole file and deserializes every grid, ship, shot and power-up straight away
/// (the "load the 3D model" step from the lecture's plane example).
/// </summary>
public sealed class SavedGame : ISavedGame
{
    private readonly GameSessionSnapshot _snapshot;

    public SavedGame(string path)
    {
        Info = SavedGameFile.ReadInfo(path);
        _snapshot = JsonSerializer.Deserialize<GameSessionSnapshot>(File.ReadAllBytes(path), SavedGameFile.JsonOptions)
                    ?? throw new InvalidDataException($"'{Info.FileName}' does not contain a saved game.");
    }

    public SavedGameInfo Info { get; }

    /// <remarks>Callers only read the snapshot (see <see cref="GameSession.FromSnapshot"/>), so it is shared, not copied.</remarks>
    public GameSessionSnapshot GetSnapshot() => _snapshot;
}
