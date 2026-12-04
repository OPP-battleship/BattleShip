using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BattleShip.Shared;

namespace BattleShip.Server.SavedGames;

/// <summary>
/// File-format helpers shared by the real saved game and its proxy: naming, JSON options and
/// cheap metadata reading.
/// </summary>
public static partial class SavedGameFile
{
    public const string SearchPattern = "game_save_*.json";
    private const string TimestampFormat = "yyyyMMdd_HHmmss_fff";
    private const string UnknownLevel = "Unknown";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>The time and level are part of the name so the list can be built without opening the file.</summary>
    public static string CreateFileName(GameSessionSnapshot snapshot) =>
        $"game_save_{snapshot.Timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture)}_{snapshot.LevelId}.json";

    /// <summary>
    /// Reads metadata from the file name and the file system only; the JSON content is never opened.
    /// Older saves without a level in the name fall back to the file's write time and "Unknown".
    /// </summary>
    public static SavedGameInfo ReadInfo(string path)
    {
        var file = new FileInfo(path);
        var match = FileNamePattern().Match(file.Name);

        var savedAtUtc = match.Success &&
                         DateTime.TryParseExact(
                             match.Groups["time"].Value,
                             TimestampFormat,
                             CultureInfo.InvariantCulture,
                             DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                             out var parsed)
            ? parsed
            : file.LastWriteTimeUtc;
        var levelId = match.Success && match.Groups["level"].Success
            ? match.Groups["level"].Value
            : UnknownLevel;

        return new SavedGameInfo(file.Name, savedAtUtc, levelId, file.Length);
    }

    [GeneratedRegex(@"^game_save_(?<time>\d{8}_\d{6}_\d{3})(?:_(?<level>[A-Za-z0-9]+))?\.json$")]
    private static partial Regex FileNamePattern();
}
