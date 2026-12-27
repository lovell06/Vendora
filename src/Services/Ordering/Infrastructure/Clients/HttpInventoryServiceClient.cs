using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpInventoryServiceClient(HttpClient client) : IInventoryServiceClient
{
    public async Task<Result> ReserveAsync(long orderId, IReadOnlyList<OrderItem> orderItems, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/internal/reservations");
        message.Content = JsonContent.Create(new
        {
            OrderId = orderId,
            Items = orderItems.Select(i => new { ProductVariantId = i.VariantId, i.Quantity })
        });

        var result = await client.SendToServiceAsync(message, "Inventory", ct);
        if (result.IsFailure)
            return Result.Failure(result.Error);

        using var response = result.Value;
        if (response.IsSuccessStatusCode)
            return Result.Success();

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var error = await response.ReadErrorAsync(ct);
            if (error.Code == "inventory_item.insufficient_available_stock")
                return Result.Failure(error);
        }

        return Result.Failure(ServiceHttp.Unavailable($"Inventory answered {(int)response.StatusCode}."));
    }
}
