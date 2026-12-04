using BattleShip.Shared;

namespace BattleShip.Server.ActionValidation;

internal sealed class FireShotRequestValidator : GameActionValidationHandler<FireShotRequest>
{
    protected override bool IsValid(ActionValidationContext<FireShotRequest> context)
    {
        var request = context.Request;
        if (request is null ||
            !Enum.IsDefined(request.Strategy) ||
            !Enum.IsDefined(request.LineOrientation) ||
            !GridModel.IsInsideBounds(request.OriginX, request.OriginY))
        {
            return false;
        }

        return context.Session.GridOf(context.ActorConnectionId)
            .GetAvailableShotStrategies()
            .Contains(request.Strategy);
    }
}
