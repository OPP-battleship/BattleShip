using System.Text;

namespace BattleShip.Shared;

/// <summary>
/// Concrete visitor 3: walks a whole fleet and accumulates a report (one line per ship, plus totals),
/// the same way the lecture's RepairCostVisitor accumulates <c>totalCost</c>.
/// </summary>
public sealed class FleetReportVisitor : IShipVisitor
{
    private readonly List<string> _lines = [];

    public int ShipCount { get; private set; }
    public int TotalPoints { get; private set; }
    public int TotalCells { get; private set; }

    public void Visit(AircraftCarrier carrier) =>
        Add(carrier, "largest hull, no special shot");

    public void Visit(Submarine submarine)
    {
        string movement = submarine.MovementCapability is { } capability
            ? $"moves up to {capability.MaximumDistance} cells" +
              (capability.CanPassObstaclesAwayFromEdges ? " and can pass under obstacles" : string.Empty)
            : "cannot move";
        Add(submarine, $"{movement}; uses your turn to move");
    }

    public void Visit(Cruiser cruiser) =>
        Add(cruiser, UnlocksText(cruiser));

    public void Visit(PatrolBoat patrolBoat) =>
        Add(patrolBoat, "cheapest ship, good for filling the budget");

    public void Visit(Destroyer destroyer) =>
        Add(destroyer, UnlocksText(destroyer));

    public void Visit(Flagship flagship) =>
        Add(flagship, UnlocksText(flagship));

    public string GetReport()
    {
        if (ShipCount == 0)
        {
            return "No ships placed yet.";
        }

        var report = new StringBuilder();
        foreach (string line in _lines)
        {
            report.AppendLine(line);
        }

        report.Append(
            $"Total: {ShipCount} ships, {TotalCells} cells, {TotalPoints}/{ShipCatalogue.PointBudget} points.");
        return report.ToString();
    }

    private void Add(Ship ship, string detail)
    {
        int cells = ship.Shape.Count;
        ShipCount++;
        TotalPoints += ship.PointCost;
        TotalCells += cells;
        _lines.Add($"{ShipCatalogue.GetDisplayName(ship.Type)}: {Plural(ship.PointCost, "point")}, {Plural(cells, "cell")}; {detail}.");
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private static string UnlocksText(Ship ship) =>
        ship.UnlockedStrategy is { } strategy ? $"unlocks the {strategy} shot" : "no special shot";
}
