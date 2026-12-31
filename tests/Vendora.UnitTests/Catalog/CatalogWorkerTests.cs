using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Worker;

namespace Vendora.UnitTests.Catalog;

public sealed class CatalogWorkerTests
{
    [Fact]
    public void Starts_with_only_a_database_and_a_broker_configured()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=postgres;Database=catalog",
            ["RabbitMq:Host"] = "rabbitmq"
        });
        builder.Services.AddLogging();
        builder.Services.AddWorkerLayer(builder.Configuration);

        // The same checks that the host runs at startup in Development.
        builder.ConfigureContainer(new DefaultServiceProviderFactory(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));

        using var host = builder.Build();

        Assert.Equal(
            [typeof(OutboxMessagePublisher<ApplicationDbContext>), typeof(OutboxMessageCleaner<ApplicationDbContext>)],
            host.Services.GetServices<IHostedService>().Select(service => service.GetType()));
    }
}
