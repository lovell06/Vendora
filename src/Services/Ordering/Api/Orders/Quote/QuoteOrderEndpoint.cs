using Vendora.Services.Ordering.Api.Constants;

namespace Vendora.Services.Ordering.Api.Orders.Quote;

public static class QuoteOrderEndpoint
{
    extension(RouteGroupBuilder orders)
    {
        public void MapQuoteOrderEndpoint()
        {
            orders.MapPost(QuoteOrderRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> Handle(
        QuoteOrderRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(request.ToQuery(), ct);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}
