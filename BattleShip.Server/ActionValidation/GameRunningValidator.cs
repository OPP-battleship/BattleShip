namespace BattleShip.Server.ActionValidation;

internal sealed class GameRunningValidator<TRequest> : GameActionValidationHandler<TRequest>
{
    protected override bool IsValid(ActionValidationContext<TRequest> context) =>
        context.Session.IsGameStarted && !context.Session.IsGameOver;
}
