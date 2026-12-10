namespace BattleShip.Shared;

/// <summary>Bridge implementor: the backend contract of a ship, free of any UI concerns.</summary>
public interface IShipBackend
{
    ShipType Type { get; }
    int PointCost { get; }
    ShotStrategyType? UnlockedStrategy { get; }
    IReadOnlyList<GridPosition> GetOffsets(ShipOrientation orientation);

    /// <summary>Lets the UI side of the bridge run a ship visitor without knowing the concrete ship.</summary>
    void Accept(IShipVisitor visitor);
}
