using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace BattleShip.Benchmarks;

/// <summary>
/// Measures what BenchmarkDotNet does not: memory that stays <b>retained</b> while the save list is held
/// (live heap after a full GC), first without opening anything and then after opening the newest save.
/// Writes a Markdown table to the console and to proxy-footprint.md.
/// </summary>
public static class FootprintReport
{
    private static readonly int[] SaveCounts = [10, 100, 500];

    public static void Run(string outputPath)
    {
        var report = new StringBuilder();
        report.AppendLine("| Saves | Implementation | List time (ms) | Retained after list (KB) | Retained after opening newest (KB) |");
        report.AppendLine("|---:|---|---:|---:|---:|");

        Warmup();

        foreach (int count in SaveCounts)
        {
            using var fixture = SaveFixture.Create(count);
            foreach (var implementation in Enum.GetValues<Implementation>())
            {
                var (listTime, afterList, afterOpen) = Measure(fixture, implementation);
                report.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"| {count} | {implementation} | {listTime.TotalMilliseconds:0.00} | {afterList / 1024.0:0.0} | {afterOpen / 1024.0:0.0} |"));
            }
        }

        Console.WriteLine(report);
        File.WriteAllText(outputPath, report.ToString());
        Console.WriteLine($"Written to {Path.GetFullPath(outputPath)}");
    }

    // Kept out of line so nothing from one measurement is still reachable when the next one takes its baseline.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (TimeSpan ListTime, long RetainedAfterList, long RetainedAfterOpen) Measure(SaveFixture fixture, Implementation implementation)
    {
        long before = LiveHeapBytes();

        var stopwatch = Stopwatch.StartNew();
        var saves = fixture.List(implementation);
        stopwatch.Stop();
        long afterList = LiveHeapBytes();

        saves[0].GetSnapshot();
        long afterOpen = LiveHeapBytes();

        GC.KeepAlive(saves);
        return (stopwatch.Elapsed, afterList - before, afterOpen - before);
    }

    private static void Warmup()
    {
        using var fixture = SaveFixture.Create(5);
        foreach (var implementation in Enum.GetValues<Implementation>())
        {
            foreach (var save in fixture.List(implementation))
            {
                save.GetSnapshot();
            }
        }
    }

    private static long LiveHeapBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(forceFullCollection: true);
    }
}
