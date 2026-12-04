namespace BattleShip.Server.ActionValidation;

internal readonly record struct ActionValidationContext<TRequest>(
    GameSession Session,
    string ActorConnectionId,
    TRequest Request);
