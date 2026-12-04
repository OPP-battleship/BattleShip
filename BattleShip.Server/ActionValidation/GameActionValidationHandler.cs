namespace BattleShip.Server.ActionValidation;

internal abstract class GameActionValidationHandler<TRequest> : IGameActionValidationHandler<TRequest>
{
    private GameActionValidationHandler<TRequest>? _next;

    public void SetNext(GameActionValidationHandler<TRequest> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        _next = next;
    }

    public bool Handle(ActionValidationContext<TRequest> context) =>
        IsValid(context) && (_next is null || _next.Handle(context));

    protected abstract bool IsValid(ActionValidationContext<TRequest> context);
}
