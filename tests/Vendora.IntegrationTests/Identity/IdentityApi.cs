using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Vendora.BuildingBlocks.Http;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Identity.Api;
using Vendora.Services.Identity.Api.Extensions;
using Vendora.Services.Identity.Application;
using Vendora.Services.Identity.Domain.Accounts;
using Vendora.Services.Identity.Domain.Users;
using Vendora.Services.Identity.Infrastructure;
using Vendora.Services.Identity.Infrastructure.Persistence;

namespace Vendora.IntegrationTests.Identity;

// The real API with its token checks, on its own real database.
public sealed class IdentityApi : IAsyncDisposable
{
    private readonly RSA _key = RSA.Create(2048);
    private readonly string _privateKeyPath = Path.GetTempFileName();
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<IdentityApi> StartAsync(PostgresServer postgres)
    {
        var api = new IdentityApi();
        await api.StartAsync(await postgres.CreateDatabaseAsync(Ct));
        return api;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_privateKeyPath);
    }

    public async Task<Account> AddUserAsync(string email, AccountRole role = AccountRole.Customer)
    {
        var account = Account.Create(EmailAddress.Create(email).Value, "hash", role, DateTimeOffset.UnixEpoch);

        await WithDatabaseAsync(context =>
        {
            context.Add(account);
            context.Add(User.Create(account.Id, "Lan", "0901234567", DateTimeOffset.UnixEpoch).Value);
            return context.SaveChangesAsync(Ct);
        });

        return account;
    }

    public async Task<HttpResponseMessage> SendAsync(Account? account, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body);

        if (account is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(account));

        return await _app.GetTestClient().SendAsync(request, Ct);
    }

    public async Task WithDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task StartAsync(string connectionString)
    {
        await File.WriteAllTextAsync(_privateKeyPath, _key.ExportPkcs8PrivateKeyPem(), Ct);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = connectionString,
            ["AdminSeedingEnable"] = "false",
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:PrivateKeyPath"] = _privateKeyPath,
            ["Web:BaseUrl"] = "http://localhost"
        });

        builder.Services
            .AddApplicationLayer()
            .AddInfrastructureLayer(builder.Configuration)
            .AddApiLayer(builder.Configuration);

        _app = builder.Build();
        _app.UseVendoraProblemDetails();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapApiEndpoints();

        await WithDatabaseAsync(context => context.Database.MigrateAsync(Ct));
        await _app.StartAsync(Ct);
    }

    private string CreateToken(Account account) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        Expires = DateTime.UtcNow.AddMinutes(5),
        Subject = new ClaimsIdentity([
            new(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new("role", account.Role.ToString())
        ]),
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256)
    });
}
