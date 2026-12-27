using System.Text.Json;
using System.Text.Json.Serialization;
using Vendora.Services.Ordering.Application.Orders;

namespace Vendora.Services.Ordering.Api.Orders.Place;

public sealed class PlaceOrderRequest
{
    public const string Pattern = "/place";

    public IReadOnlyList<long>? ProductVariantIds { get; init; }
    public Guid ShippingAddressId { get; init; }

    [JsonConverter(typeof(PaymentMethodConverter))]
    public string? PaymentMethod { get; init; }

    public decimal ExpectedTotal { get; init; }
    public string? Note { get; init; }

    public PlaceOrder.Command ToCommand(string? idempotencyKey) =>
        new(idempotencyKey, ProductVariantIds ?? [], ShippingAddressId, PaymentMethod, ExpectedTotal, Note);

    // Let the handler check for a replay before rejecting a non-string payment method.
    private sealed class PaymentMethodConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
                return reader.GetString();

            if (!reader.TrySkip())
                throw new JsonException();

            return null;
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value);
    }
}
