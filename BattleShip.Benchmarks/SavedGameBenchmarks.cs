using BenchmarkDotNet.Attributes;

namespace BattleShip.Benchmarks;

/// <summary>
/// The Load Game screen: list N saves, then open none, the newest, or all of them,
/// with the real subject (every file loaded while listing) or the virtual proxy.
/// </summary>
[MemoryDiagnoser]
public class SaveListBenchmarks
{
    private SaveFixture _fixture = null!;

    [Params(10, 100, 500)]
    public int SaveCount { get; set; }

    [Params(Implementation.RealSubject, Implementation.VirtualProxy)]
    public Implementation Implementation { get; set; }

    [GlobalSetup]
    public void Setup() => _fixture = SaveFixture.Create(SaveCount);

    [GlobalCleanup]
    public void Cleanup() => _fixture.Dispose();

    [Benchmark(Description = "List only")]
    public long ListOnly()
    {
        long totalSize = 0;
        foreach (var save in _fixture.List(Implementation))
        {
            totalSize += save.Info.SizeBytes;
        }

        return totalSize;
    }

    [Benchmark(Description = "List + open newest")]
    public int ListAndOpenNewest() => _fixture.List(Implementation)[0].GetSnapshot().GridA.Length;

    [Benchmark(Description = "List + open all")]
    public int ListAndOpenAll()
    {
        int cells = 0;
        foreach (var save in _fixture.List(Implementation))
        {
            cells += save.GetSnapshot().GridA.Length;
        }

        return cells;
    }
}
