namespace Vendora.Services.Inventory.Api.InventoryItems.ListAdjustments;

public static class ListInventoryAdjustmentsEndpoint
{
    public static void MapListInventoryAdjustmentsEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet(ListInventoryAdjustmentsRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageStock);
    }

    private static async Task<IResult> Handle(
        [AsParameters] ListInventoryAdjustmentsRequest request,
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
