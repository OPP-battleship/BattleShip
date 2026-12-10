namespace BattleShip.Shared;

public sealed class AircraftCarrier : Ship
{
    public override ShipType Type => ShipType.AircraftCarrier;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal AircraftCarrier()
    {
    }
}
