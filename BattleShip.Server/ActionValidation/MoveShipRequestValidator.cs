using BattleShip.Shared;

namespace BattleShip.Server.ActionValidation;

internal sealed class MoveShipRequestValidator : GameActionValidationHandler<MoveShipRequest>
{
    protected override bool IsValid(ActionValidationContext<MoveShipRequest> context)
    {
        var request = context.Request;
        return request is not null &&
            GridModel.IsValidMoveRequest(
                request.FromX, request.FromY, request.DeltaX, request.DeltaY);
    }
}
