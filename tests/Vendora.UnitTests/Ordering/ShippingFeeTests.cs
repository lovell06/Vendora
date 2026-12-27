using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure;

namespace Vendora.UnitTests.Ordering;

public sealed class ShippingFeeTests
{
    [Theory]
    [InlineData(499_999, 30_000)]
    [InlineData(500_000, 0)]
    [InlineData(500_001, 0)]
    public void Fee_is_waived_from_the_threshold_up(decimal subtotal, decimal expectedFee)
    {
        var item = OrderItem.Create(1, 2, "SKU", "Phone", "Black", quantity: 1, unitPrice: subtotal).Value;

        var pricing = OrderPricing.Calculate([item], new ShippingFeePolicy(30_000, 500_000)).Value;

        Assert.Equal((subtotal, expectedFee, subtotal + expectedFee), (pricing.Subtotal, pricing.ShippingFee, pricing.Total));
    }

    [Fact]
    public void Nothing_to_price_is_an_error()
    {
        Assert.Equal("order.empty_items", OrderPricing.Calculate([], new ShippingFeePolicy(0, 0)).Error.Code);
    }

    [Theory]
    [InlineData("25000.5", "0", true)]
    [InlineData("0", "0", true)]
    [InlineData(null, "500000", false)]
    [InlineData("30000", null, false)]
    [InlineData("", "500000", false)]
    [InlineData("-1", "500000", false)]
    [InlineData("30000", "-1", false)]
    public void Both_amounts_must_be_configured_to_zero_or_more(string? flatFee, string? freeThreshold, bool valid)
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:Postgres"] = "Host=localhost",
            ["Shipping:FlatFee"] = flatFee,
            ["Shipping:FreeThreshold"] = freeThreshold
        };
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddInfrastructureLayer(configuration)
            .BuildServiceProvider();

        if (valid)
        {
            Assert.Equal(decimal.Parse(flatFee!, System.Globalization.CultureInfo.InvariantCulture),
                services.GetRequiredService<ShippingFeePolicy>().FlatFee);
            return;
        }

        var exception = Assert.Throws<OptionsValidationException>(services.GetRequiredService<ShippingFeePolicy>);
        Assert.Contains("Shipping:FlatFee", exception.Message);
    }
}
