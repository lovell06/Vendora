using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Vendora.Services.Catalog.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddKeyPerFile("/run/secrets", optional: true);

builder.Logging.AddSimpleConsole(options =>
{
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "[yyyy-MM-dd HH:mm:ss] ";
});

builder.Services
    .AddApplicationLayer()
    .AddInfrastructureLayer(builder.Configuration)
    .AddApiLayer(builder.Configuration);

var app = builder.Build();

app.UseVendoraProblemDetails();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    await using var scope = app.Services.CreateAsyncScope();

    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    await db.Database.MigrateAsync();
}

using (var scope = app.Services.CreateScope())
{
    var container = scope.ServiceProvider.GetRequiredService<BlobContainerClient>();

    await container.CreateIfNotExistsAsync();
    await container.SetAccessPolicyAsync(PublicAccessType.Blob);
}

app.UseAuthentication();

app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

app.UseHttpsRedirection();

app.MapEndpoints();

app.Run();