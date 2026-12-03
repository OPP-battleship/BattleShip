using BattleShip.Shared;

namespace BattleShip.Server.ActionValidation;

internal static class GameActionValidationChains
{
    public static IGameActionValidationHandler<FireShotRequest> CreateFireShotChain() =>
        CreateChain(new FireShotRequestValidator());

    public static IGameActionValidationHandler<MoveShipRequest> CreateMoveShipChain() =>
        CreateChain(new MoveShipRequestValidator());

    private static IGameActionValidationHandler<TRequest> CreateChain<TRequest>(
        GameActionValidationHandler<TRequest> requestValidator)
    {
        var gameRunning = new GameRunningValidator<TRequest>();
        var participant = new ParticipantValidator<TRequest>();
        var currentTurn = new CurrentTurnValidator<TRequest>();

        gameRunning.SetNext(participant);
        participant.SetNext(currentTurn);
        currentTurn.SetNext(requestValidator);

        return gameRunning;
    }
}
