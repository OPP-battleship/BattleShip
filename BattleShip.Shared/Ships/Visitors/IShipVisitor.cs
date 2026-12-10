namespace BattleShip.Shared;

/// <summary>
/// Visitor: one overloaded <c>Visit</c> per concrete ship (element). Each concrete ship calls
/// <c>visitor.Visit(this)</c> from its <see cref="Ship.Accept"/>, so the overload is chosen by the
/// ship's runtime type and the visitor's runtime type (double dispatch). New ship operations are
/// added as new visitors; the ship classes stay unchanged.
/// </summary>
public interface IShipVisitor
{
    void Visit(AircraftCarrier carrier);
    void Visit(Submarine submarine);
    void Visit(Cruiser cruiser);
    void Visit(PatrolBoat patrolBoat);
    void Visit(Destroyer destroyer);
    void Visit(Flagship flagship);
}
