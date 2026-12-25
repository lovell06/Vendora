namespace Vendora.Services.Inventory.Api.InventoryItems.Availability;

public static class ListAvailabilityEndpoint
{
    public static void MapListAvailabilityEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(ListAvailabilityRequest.Pattern, Handle);
    }

    private static async Task<IResult> Handle(
        ListAvailabilityRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = request.ToQuery();

        var result = await sender.Send(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}
