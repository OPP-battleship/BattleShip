namespace BattleShip.Shared;

public sealed class CompositeObstacle : Obstacle
{
    private readonly IReadOnlyList<Obstacle> _children;

    public CompositeObstacle(GridPosition position, IEnumerable<Obstacle> children) : base(position)
    {
        ArgumentNullException.ThrowIfNull(children);

        var childArray = children.ToArray();
        if (childArray.Length == 0)
        {
            throw new ArgumentException("A composite obstacle must contain at least one obstacle.", nameof(children));
        }

        if (childArray.Any(child => child is null))
        {
            throw new ArgumentException("A composite obstacle cannot contain null children.", nameof(children));
        }

        _children = Array.AsReadOnly(childArray);
    }

    public IReadOnlyList<Obstacle> Children => _children;

    public override IEnumerable<GridPosition> GetOccupiedCells()
    {
        foreach (var child in _children)
        {
            foreach (var position in child.GetOccupiedCells())
            {
                yield return position;
            }
        }
    }
}