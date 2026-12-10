namespace BattleShip.Shared;

public sealed class Destroyer : Ship
{
    public override ShipType Type => ShipType.Destroyer;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal Destroyer()
    {
    }
}
