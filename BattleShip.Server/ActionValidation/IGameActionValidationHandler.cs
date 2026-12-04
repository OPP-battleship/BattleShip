namespace BattleShip.Server.ActionValidation;

internal interface IGameActionValidationHandler<TRequest>
{
    bool Handle(ActionValidationContext<TRequest> context);
}
