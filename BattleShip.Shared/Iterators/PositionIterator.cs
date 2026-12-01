using System.Collections;

namespace BattleShip.Shared;

internal sealed class PositionIterator : IEnumerator<GridPosition>
{
    private readonly IReadOnlyList<GridPosition> _positions;
    private int _index = -1;

    public PositionIterator(IReadOnlyList<GridPosition> positions)
    {
        ArgumentNullException.ThrowIfNull(positions);
        _positions = positions;
    }

    public GridPosition Current => _index >= 0 && _index < _positions.Count
        ? _positions[_index]
        : throw new InvalidOperationException("The iterator is not positioned on a cell.");

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        if (_index < _positions.Count)
        {
            _index++;
        }

        return _index < _positions.Count;
    }

    public void Reset() => _index = -1;

    public void Dispose() { }
}