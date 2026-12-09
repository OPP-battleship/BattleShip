namespace BattleShip.Shared;

internal interface IIterator<out T>
{
    T Current { get; }

    bool MoveNext();

    void Reset();
}
