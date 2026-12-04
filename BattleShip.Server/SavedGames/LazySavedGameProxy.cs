using BattleShip.Shared;

namespace BattleShip.Server.SavedGames;

/// <summary>
/// Proxy pattern – <b>Virtual proxy</b> (delayed creation). Answers <see cref="Info"/> from the
/// file name alone and creates the expensive <see cref="SavedGame"/> only on the first
/// <see cref="GetSnapshot"/> call. A save list of hundreds of files therefore costs almost nothing
/// until the player actually opens one.
/// </summary>
public sealed class LazySavedGameProxy : ISavedGame
{
    private readonly string _path;
    private readonly object _creationLock = new();
    private volatile SavedGame? _realSubject;

    public LazySavedGameProxy(string path)
    {
        _path = path;
        Info = SavedGameFile.ReadInfo(path);
    }

    public SavedGameInfo Info { get; }

    public bool IsLoaded => _realSubject is not null;

    public GameSessionSnapshot GetSnapshot() => RealSubject.GetSnapshot();

    // Double-checked locking: two hub calls racing on the same proxy still create only one SavedGame.
    private SavedGame RealSubject
    {
        get
        {
            if (_realSubject is null)
            {
                lock (_creationLock)
                {
                    _realSubject ??= new SavedGame(_path);
                }
            }

            return _realSubject;
        }
    }
}
