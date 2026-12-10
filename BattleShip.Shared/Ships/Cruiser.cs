namespace BattleShip.Shared;

public sealed class Cruiser : Ship
{
    public override ShipType Type => ShipType.Cruiser;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal Cruiser()
    {
    }
}
