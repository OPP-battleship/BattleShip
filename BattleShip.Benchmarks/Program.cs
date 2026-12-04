using BenchmarkDotNet.Running;

namespace BattleShip.Benchmarks;

/// <summary>
/// Proxy pattern measurements for the report (real subject vs virtual proxy). Run in Release:
///   dotnet run -c Release --project BattleShip.Benchmarks -- --footprint        (retained memory table, ~seconds)
///   dotnet run -c Release --project BattleShip.Benchmarks -- --filter * --job short   (speed + allocations, a few minutes)
///   dotnet run -c Release --project BattleShip.Benchmarks -- --filter *               (full-precision run, much longer)
/// BenchmarkDotNet writes its tables to BenchmarkDotNet.Artifacts/results/*-report-github.md.
/// </summary>
public static class Program
{
    public static void Main(string[] args)
    {
        if (args.Contains("--footprint", StringComparer.OrdinalIgnoreCase))
        {
            FootprintReport.Run("proxy-footprint.md");
            return;
        }

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
