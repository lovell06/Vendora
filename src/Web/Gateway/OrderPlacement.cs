using System.Net;

namespace Vendora.Web.Gateway;

/// <summary>
/// Places one order. When an answer gets lost, the order may exist all the same, so the request is sent again with the same key
/// and the server returns the order it already has. A refusal ends that attempt: the next one gets a new key.
/// </summary>
public sealed class OrderPlacement(GatewayClient gateway, TimeProvider clock)
{
    private const int MaxAttempts = 3;

    private string _key = NewKey();

    /// <summary>
    /// The last request got no answer, so nobody knows yet whether the order was placed. The form must not change until the
    /// request is sent again: the server would return the order with the old address.
    /// </summary>
    public bool OutcomeUnknown { get; private set; }

    public async Task<ApiResult<PlacedOrderDto>> PlaceAsync(OrderInput order)
    {
        for (var attempt = 1; ; attempt++)
        {
            var result = await gateway.PlaceOrderAsync(_key, order);
            OutcomeUnknown = IsUnknown(result);
            if (!OutcomeUnknown)
            {
                if (!result.Ok) _key = NewKey();
                return result;
            }
            if (attempt == MaxAttempts) return result;
            await Task.Delay(TimeSpan.FromSeconds(2 * attempt), clock);
        }
    }

    // Only a 4xx, or this code from Ordering itself, says for sure that there is no order or that the order is rejected.
    // A 2xx whose body cannot be read is a lost answer too.
    private static bool IsUnknown(ApiResult result) =>
        !result.Ok
        && result.Status is not (>= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError)
        && result.Code != "placing_order.service_unavailable";

    private static string NewKey() => Guid.NewGuid().ToString("N");
}
