namespace BattleShip.Shared;

public sealed class PatrolBoat : Ship
{
    public override ShipType Type => ShipType.PatrolBoat;

    public override void Accept(IShipVisitor visitor) => visitor.Visit(this);

    internal PatrolBoat()
    {
    }
}
