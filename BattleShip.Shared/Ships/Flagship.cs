namespace BattleShip.Shared;

public sealed class Flagship : Ship
{
    public override ShipType Type => ShipType.Flagship;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal Flagship()
    {
    }
}
