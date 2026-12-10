namespace BattleShip.Shared;

public sealed class Submarine : Ship
{
    public override ShipType Type => ShipType.Submarine;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal Submarine()
    {
    }
}
