using System.Text.Json;
using BattleShip.Server.SavedGames;

namespace BattleShip.Server;

/// <summary>
/// Reads and writes game session snapshots as JSON in the saves folder. Saved games are handed out as
/// <see cref="ISavedGame"/>, so callers cannot tell the proxy from the real saved game.
/// </summary>
public sealed class GameSnapshotStore(string saveDirectory)
{
    public string SaveDirectory { get; } = saveDirectory;

    internal Task<string> SaveMementoAsync(GameSessionMemento memento)
    {
        ArgumentNullException.ThrowIfNull(memento);
        return SaveAsync(memento.ToSnapshot());
    }

    public async Task<string> SaveAsync(GameSessionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(SaveDirectory);

        var fileName = SavedGameFile.CreateFileName(snapshot);
        await File.WriteAllBytesAsync(
            Path.Combine(SaveDirectory, fileName),
            JsonSerializer.SerializeToUtf8Bytes(snapshot, SavedGameFile.JsonOptions));
        return fileName;
    }

    /// <summary>All saves, newest first. Thanks to the proxy, no file content is read here.</summary>
    public IReadOnlyList<ISavedGame> List()
    {
        if (!Directory.Exists(SaveDirectory))
        {
            return [];
        }

        return Directory.GetFiles(SaveDirectory, SavedGameFile.SearchPattern)
            .Select(CreateSavedGame)
            .OrderByDescending(save => save.Info.SavedAtUtc)
            .ToList();
    }

    public ISavedGame? Latest() => List().FirstOrDefault();

    /// <summary>Opens one save by the file name a client sent; only a bare file name inside the saves folder is accepted.</summary>
    public ISavedGame Open(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName != Path.GetFileName(fileName))
        {
            throw new ArgumentException("A save is identified by its file name only.", nameof(fileName));
        }

        var path = Path.Combine(SaveDirectory, fileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Save '{fileName}' was not found.", fileName);
        }

        return CreateSavedGame(path);
    }

    // The only place that decides what stands behind ISavedGame. Swap the proxy here
    // (e.g. `new SavedGame(path)` to load eagerly without a proxy).
    private static ISavedGame CreateSavedGame(string path) => new LazySavedGameProxy(path);
}
