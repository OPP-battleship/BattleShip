namespace BattleShip.Server.ActionValidation;

internal sealed class CurrentTurnValidator<TRequest> : GameActionValidationHandler<TRequest>
{
    protected override bool IsValid(ActionValidationContext<TRequest> context) =>
        context.Session.IsPlayersTurn(context.ActorConnectionId);
}
