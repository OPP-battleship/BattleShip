using Avalonia.Media;
using BattleShip.Shared;

namespace BattleShip.Client;

/// <summary>
/// Concrete visitor 2: the colour a ship is drawn with. It lives in the Client because it needs Avalonia,
/// which shows the point of the pattern: a new ship operation is added in another assembly without
/// touching the ship classes in Shared.
/// </summary>
internal sealed class ShipFillVisitor : IShipVisitor
{
    public IBrush Fill { get; private set; } = Brushes.Gray;

    public void Visit(AircraftCarrier carrier) => Fill = Brushes.SlateGray;

    public void Visit(Submarine submarine) => Fill = Brushes.DarkSlateBlue;

    public void Visit(Cruiser cruiser) => Fill = Brushes.SteelBlue;

    public void Visit(PatrolBoat patrolBoat) => Fill = Brushes.CadetBlue;

    public void Visit(Destroyer destroyer) => Fill = Brushes.DarkCyan;

    public void Visit(Flagship flagship) => Fill = Brushes.Goldenrod;
}
