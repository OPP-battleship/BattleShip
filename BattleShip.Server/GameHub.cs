using System.Text.Json;
using BattleShip.Server.SavedGames;
using BattleShip.Shared;
using Microsoft.AspNetCore.SignalR;

namespace BattleShip.Server;

public class GameHub(GameSnapshotStore saves) : Hub
{
    public override async Task OnConnectedAsync()
    {
        SessionManager.Instance.RegisterConnection(Context.ConnectionId);

        await base.OnConnectedAsync();
    }

    public async Task FindMatch()
    {
        if (IsDebugConnection)
        {
            await StartDebugSessionAsync();
            return;
        }

        var session = SessionManager.Instance.TryMatch(Context.ConnectionId);
        if (session is null)
        {
            return; // waiting in queue
        }

        var opponentId = session.OpponentOf(Context.ConnectionId);

        await Groups.AddToGroupAsync(opponentId, session.SessionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, session.SessionId);

        await Clients.Client(opponentId)
            .SendAsync("PlacementStarted", new PlacementStartedMessage(
                session.SessionId,
                session.GridA.ToFlatArray()));

        await Clients.Client(Context.ConnectionId)
            .SendAsync("PlacementStarted", new PlacementStartedMessage(
                session.SessionId,
                session.GridB.ToFlatArray()));
    }

    private bool IsDebugConnection =>
        string.Equals(Context.GetHttpContext()?.Request.Query["debug"], "true", StringComparison.OrdinalIgnoreCase);

    private async Task StartDebugSessionAsync()
    {
        var latest = ReadSaves(saves.Latest);
        if (latest is null)
        {
            throw new HubException("No saved game found in the saves folder.");
        }

        await StartDebugSessionAsync(latest);
    }

    /// <summary>Debug clients list the saves; the virtual proxy means no file content is read here.</summary>
    public SavedGameInfo[] ListSavedGames()
    {
        RequireDebugConnection();
        return ReadSaves(() => saves.List().Select(save => save.Info).ToArray());
    }

    /// <summary>Starts a debug session from the chosen save once a second debug client joins.</summary>
    public async Task LoadSavedGame(string fileName)
    {
        RequireDebugConnection();

        ISavedGame savedGame;
        try
        {
            savedGame = saves.Open(fileName);
        }
        catch (Exception ex) when (ex is ArgumentException or FileNotFoundException)
        {
            throw new HubException(ex.Message);
        }

        await StartDebugSessionAsync(savedGame);
    }

    private void RequireDebugConnection()
    {
        if (!IsDebugConnection)
        {
            throw new HubException("Saved games can only be loaded by a client started with --debug.");
        }
    }

    private async Task StartDebugSessionAsync(ISavedGame savedGame)
    {
        var session = ReadSaves(() => SessionManager.Instance.TryStartDebugSession(Context.ConnectionId, savedGame));
        if (session is null)
        {
            return; // waiting for the second debug client
        }

        foreach (var playerId in new[] { session.PlayerAConnectionId, session.PlayerBConnectionId })
        {
            await Groups.AddToGroupAsync(playerId, session.SessionId);

            var resumed = session.CreateGameResumedMessage(playerId);
            if (resumed is not null)
            {
                await Clients.Client(playerId).SendAsync("GameResumed", resumed);
            }
            else
            {
                await Clients.Client(playerId).SendAsync("PlacementStarted", session.CreatePlacementStartedMessage(playerId));
            }
        }
    }

    /// <summary>Turns save-file failures (unreadable, invalid game state) into messages for the client.</summary>
    private static T ReadSaves<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
        {
            throw new HubException($"Could not read the saved game: {ex.Message}");
        }
        catch (ArgumentException ex)
        {
            // GameSession.FromSnapshot rejects a save whose boards, ships or shots are inconsistent.
            throw new HubException($"The saved game is not a valid game state: {ex.Message}");
        }
    }

    public async Task<string> SaveGame()
    {
        if (!SessionManager.Instance.TryGetSession(Context.ConnectionId, out var session) || session is null)
        {
            throw new HubException("No active game to save.");
        }

        var prototype = session.Clone();
        SessionManager.Instance.Prototypes.Register("saved", prototype);
        return await saves.SaveMementoAsync(prototype.CreateMemento());
    }

    public async Task SubmitShipPlacement(SubmitShipPlacementRequest request)
    {
        if (request is null ||
            !SessionManager.Instance.TryGetSession(Context.ConnectionId, out var session) ||
            session is null ||
            request.SessionId != session.SessionId)
        {
            return;
        }

        bool started;
        var placements = request.Ships ?? Array.Empty<ShipPlacement>();
        if (!session.TrySubmitShipPlacement(Context.ConnectionId, placements, out started))
        {
            return;
        }

        var placementCompleted = session.CreatePlacementCompletedMessage(Context.ConnectionId);
        if (placementCompleted is not null)
        {
            await Clients.Client(Context.ConnectionId).SendAsync("PlacementCompleted", placementCompleted);
        }

        if (!started)
        {
            return;
        }

        await Clients.Client(session.PlayerAConnectionId)
            .SendAsync("GameStarted", session.CreateGameStartedMessage(session.PlayerAConnectionId));
        await Clients.Client(session.PlayerBConnectionId)
            .SendAsync("GameStarted", session.CreateGameStartedMessage(session.PlayerBConnectionId));
    }

    public async Task<FireShotResponse> FireShot(FireShotRequest request)
    {
        var rejected = new FireShotResponse(Accepted: false, IsYourTurnNext: false);
        if (request is null) return rejected;
        if (!SessionManager.Instance.TryGetSession(Context.ConnectionId, out var session) || session is null) return rejected;

        bool success = session.TryFireShotPattern(Context.ConnectionId, request, out var outcomes);
        if (!success) return rejected; // Invalid move

        var opponentId = session.OpponentOf(Context.ConnectionId);
        var lastIndex = outcomes.Count - 1;
        var shooterStrategies = session.GetAvailableShotStrategies(Context.ConnectionId).ToArray();
        var defenderStrategies = session.GetAvailableShotStrategies(opponentId).ToArray();
        bool shooterKeepsTurn = session.IsPlayersTurn(Context.ConnectionId);

        for (int i = 0; i < outcomes.Count; i++)
        {
            var outcome = outcomes[i];
            bool isLastOutcome = i == lastIndex;

            await Clients.Client(Context.ConnectionId)
                .SendAsync("ShotResult", new ShotResultMessage(Context.ConnectionId, outcome.X, outcome.Y, outcome.IsHit, outcome.IsObstacle,
                    IsYourTurnNext: isLastOutcome && shooterKeepsTurn, AvailableShotStrategies: shooterStrategies,
                    CollectedPowerUp: outcome.CollectedPowerUp));

            await Clients.Client(opponentId)
                .SendAsync("ShotResult", new ShotResultMessage(Context.ConnectionId, outcome.X, outcome.Y, outcome.IsHit, outcome.IsObstacle,
                    IsYourTurnNext: isLastOutcome && !shooterKeepsTurn, AvailableShotStrategies: defenderStrategies));
        }

        if (session.IsGameOver)
        {
            var winnerId = session.WinnerConnectionId;
            SessionManager.Instance.EndSession(session);
            await Clients.Client(Context.ConnectionId)
                .SendAsync("GameOver", new GameOverMessage(session.SessionId, winnerId == Context.ConnectionId));
            await Clients.Client(opponentId)
                .SendAsync("GameOver", new GameOverMessage(session.SessionId, winnerId == opponentId));
            return new FireShotResponse(Accepted: true, IsYourTurnNext: false);
        }

        return new FireShotResponse(Accepted: true, IsYourTurnNext: shooterKeepsTurn);
    }

    public async Task<bool> MoveShip(MoveShipRequest request)
    {
        if (request is null ||
            !SessionManager.Instance.TryGetSession(Context.ConnectionId, out var session) ||
            session is null ||
            !session.TryMoveShip(Context.ConnectionId, request))
        {
            return false;
        }

        var opponentId = session.OpponentOf(Context.ConnectionId);
        await Clients.Client(Context.ConnectionId)
            .SendAsync("ShipMoved", session.CreateShipMovedMessage(Context.ConnectionId, Context.ConnectionId));
        await Clients.Client(opponentId)
            .SendAsync("ShipMoved", session.CreateShipMovedMessage(opponentId, Context.ConnectionId));
        return true;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (SessionManager.Instance.TryRemoveSession(Context.ConnectionId, out var session) && session is not null)
        {
            var opponentId = session.OpponentOf(Context.ConnectionId);
            await Clients.Client(opponentId)
                .SendAsync("OpponentDisconnected", new OpponentDisconnectedMessage(session.SessionId));
        }

        await base.OnDisconnectedAsync(exception);
    }
}
