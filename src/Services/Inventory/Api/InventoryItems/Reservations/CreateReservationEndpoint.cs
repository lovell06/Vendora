namespace Vendora.Services.Inventory.Api.InventoryItems.Reservations;

public static class CreateReservationEndpoint
{
    public static void MapCreateReservationEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(CreateReservationRequest.Pattern, Handle)
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Handle(
        CreateReservationRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(request.ToCommand(), cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok();
    }
}
