namespace BattleShip.Server.ActionValidation;

internal sealed class ParticipantValidator<TRequest> : GameActionValidationHandler<TRequest>
{
    protected override bool IsValid(ActionValidationContext<TRequest> context) =>
        context.Session.IsParticipant(context.ActorConnectionId);
}
