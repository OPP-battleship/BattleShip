namespace BattleShip.Shared;

/// <summary>Concrete visitor 1: the human-readable name of a ship. Replaces the old switch over <see cref="ShipType"/>.</summary>
public sealed class ShipDisplayNameVisitor : IShipVisitor
{
    public string DisplayName { get; private set; } = string.Empty;

    public void Visit(AircraftCarrier carrier) => DisplayName = "Aircraft Carrier";

    public void Visit(Submarine submarine) => DisplayName = "Submarine";

    public void Visit(Cruiser cruiser) => DisplayName = "Cruiser";

    public void Visit(PatrolBoat patrolBoat) => DisplayName = "Patrol Boat";

    public void Visit(Destroyer destroyer) => DisplayName = "Destroyer";

    public void Visit(Flagship flagship) => DisplayName = "Flagship";
}
