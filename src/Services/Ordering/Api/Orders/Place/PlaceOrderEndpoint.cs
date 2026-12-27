using Microsoft.AspNetCore.Mvc;
using Vendora.Services.Ordering.Api.Constants;
using Vendora.Services.Ordering.Application.Orders;

namespace Vendora.Services.Ordering.Api.Orders.Place;

public static class PlaceOrderEndpoint
{
    extension(RouteGroupBuilder orders)
    {
        public void MapPlaceOrderEndpoint()
        {
            orders.MapPost(PlaceOrderRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer)
                .Produces<PlaceOrder.OrderDto>(StatusCodes.Status201Created)
                .Produces<PlaceOrder.OrderDto>()
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> Handle(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        PlaceOrderRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(request.ToCommand(idempotencyKey), ct);
        if (result.IsFailure)
            return result.Error.ToHttpResult();

        var (order, created) = result.Value;
        return created
            ? TypedResults.Created($"/api/orders/{order.OrderId}", order)
            : TypedResults.Ok(order);
    }
}
