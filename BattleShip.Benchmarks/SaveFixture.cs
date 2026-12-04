using BattleShip.Server;
using BattleShip.Server.SavedGames;
using BattleShip.Shared;

namespace BattleShip.Benchmarks;

/// <summary>What the benchmark puts behind <see cref="ISavedGame"/>.</summary>
public enum Implementation
{
    /// <summary>No proxy: <see cref="SavedGame"/> reads the whole file when it is created.</summary>
    RealSubject,

    /// <summary><see cref="LazySavedGameProxy"/>: the file is read on the first GetSnapshot().</summary>
    VirtualProxy
}

/// <summary>
/// A temporary saves folder filled with <c>count</c> save files written by the real
/// <see cref="GameSnapshotStore"/> (so file names match production).
/// Every save is a real, resumable mid-game state (see <see cref="CreateSnapshot"/>).
/// </summary>
public sealed class SaveFixture : IDisposable
{
    private SaveFixture(string directory) => Directory = directory;

    public string Directory { get; }

    public static SaveFixture Create(int count, int seed = 42)
    {
        var directory = Path.Combine(Path.GetTempPath(), "battleship-proxy-bench", Guid.NewGuid().ToString("N"));
        var fixture = new SaveFixture(directory);
        var writer = new GameSnapshotStore(directory);
        var random = new Random(seed);
        var start = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        for (int i = 0; i < count; i++)
        {
            writer.SaveAsync(CreateSnapshot(start.AddSeconds(i), random)).GetAwaiter().GetResult();
        }

        return fixture;
    }

    /// <summary>The save list as the Load Game screen builds it, with either the real subject or the proxy.</summary>
    public IReadOnlyList<ISavedGame> List(Implementation implementation) =>
        System.IO.Directory.GetFiles(Directory, SavedGameFile.SearchPattern)
            .Select<string, ISavedGame>(path => implementation == Implementation.RealSubject
                ? new SavedGame(path)
                : new LazySavedGameProxy(path))
            .OrderByDescending(save => save.Info.SavedAtUtc)
            .ToList();

    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    /// <summary>
    /// Builds a valid mid-game save from real boards: level obstacles, one ship of every type,
    /// the level's power-ups and 40 shots per side. It is checked with <see cref="GameSession.FromSnapshot"/>,
    /// so every benchmark file is a save the server can actually resume.
    /// </summary>
    private static GameSessionSnapshot CreateSnapshot(DateTime timestamp, Random random)
    {
        LevelFactory level = random.Next(2) == 0 ? new Level1Factory() : new Level2Factory();
        var gridA = CreateBoard(level, BoardLayout.PlayerA, random);
        var gridB = CreateBoard(level, BoardLayout.PlayerB, random);

        var snapshot = new GameSessionSnapshot
        {
            SessionId = Guid.NewGuid().ToString(),
            LevelId = level.LevelId,
            GridA = gridA.ToFlatArray().Select(cell => (int)cell).ToArray(),
            GridB = gridB.ToFlatArray().Select(cell => (int)cell).ToArray(),
            ShipsA = gridA.GetShipSnapshots(),
            ShipsB = gridB.GetShipSnapshots(),
            ShotsA = gridA.ToShotCodes(),
            ShotsB = gridB.ToShotCodes(),
            PowerUpsA = gridA.ToPowerUpCodes(),
            PowerUpsB = gridB.ToPowerUpCodes(),
            IsPlayerATurn = random.Next(2) == 0,
            PlayerAReady = true,
            PlayerBReady = true,
            IsGameStarted = true,
            Timestamp = timestamp
        };

        GameSession.FromSnapshot(snapshot, "player-a", "player-b");
        return snapshot;
    }

    private static GridModel CreateBoard(LevelFactory level, BoardLayout layout, Random random)
    {
        var obstacles = level.GetObstacles(layout);
        var placements = new List<ShipPlacement>();

        foreach (var type in Enum.GetValues<ShipType>())
        {
            for (int attempt = 0; attempt < 500; attempt++)
            {
                var candidate = new ShipPlacement(
                    random.Next(GridModel.Size),
                    random.Next(GridModel.Size),
                    type,
                    random.Next(2) == 0 ? ShipOrientation.Horizontal : ShipOrientation.Vertical);
                if (new GridModel(obstacles, []).TryPlaceShips([.. placements, candidate]))
                {
                    placements.Add(candidate);
                    break;
                }
            }
        }

        var grid = new GridModel(obstacles, []);
        if (!grid.TryPlaceShips(placements) || !grid.TryAddPowerUps(level.GetPowerUps(layout, grid)))
        {
            throw new InvalidOperationException("Could not build a benchmark board.");
        }

        int shots = 0;
        while (shots < 40)
        {
            if (grid.TryMarkFired(random.Next(GridModel.Size), random.Next(GridModel.Size)))
            {
                shots++;
            }
        }

        return grid;
    }
}
