using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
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

// The real API with its token checks, on a real database.
public sealed class MyProfileTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly RSA _key = RSA.Create(2048);
    private readonly string _privateKeyPath = Path.GetTempFileName();
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(_privateKeyPath, _key.ExportPkcs8PrivateKeyPem(), Ct);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = await postgres.CreateDatabaseAsync(Ct),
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

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_privateKeyPath);
    }

    [Theory]
    [InlineData(AccountRole.Admin)]
    [InlineData(AccountRole.Employee)]
    [InlineData(AccountRole.Customer)]
    public async Task Every_role_reads_and_changes_only_its_own_profile(AccountRole role)
    {
        var me = await AddUserAsync("me@mail.com", role);
        var other = await AddUserAsync("other@mail.com", role);

        Assert.Equal(("me@mail.com", role.ToString(), "Lan", "0901234567"), await ReadAsync(me));

        var response = await SendAsync(me, HttpMethod.Put, new { fullName = " Lan Anh ", phoneNumber = " +84907654321 " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(("me@mail.com", role.ToString(), "Lan Anh", "+84907654321"), await ReadAsync(me));
        Assert.Equal(("other@mail.com", role.ToString(), "Lan", "0901234567"), await ReadAsync(other));
    }

    [Fact]
    public async Task Email_role_and_id_in_the_body_change_nothing()
    {
        var me = await AddUserAsync("me@mail.com", AccountRole.Customer);
        var other = await AddUserAsync("other@mail.com", AccountRole.Customer);

        var response = await SendAsync(me, HttpMethod.Put, new
        {
            id = other.Id, userId = other.Id, email = "new@mail.com", role = "Admin",
            fullName = "Lan Anh", phoneNumber = "0907654321"
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(("me@mail.com", "Customer", "Lan Anh", "0907654321"), await ReadAsync(me));
        Assert.Equal(("other@mail.com", "Customer", "Lan", "0901234567"), await ReadAsync(other));
    }

    [Theory]
    [InlineData("""{ "fullName": " ", "phoneNumber": "0907654321" }""", "user.full_name_empty", "fullName")]
    [InlineData("""{ "phoneNumber": "0907654321" }""", "user.full_name_empty", "fullName")]
    [InlineData("""{ "fullName": "Lan Anh", "phoneNumber": "12345678" }""", "user.phone_number_invalid", "phoneNumber")]
    [InlineData("""{ "fullName": "Lan Anh", "phoneNumber": null }""", "user.phone_number_invalid", "phoneNumber")]
    public async Task Bad_field_is_named_and_nothing_is_saved(string body, string code, string field)
    {
        var me = await AddUserAsync("me@mail.com", AccountRole.Customer);

        var response = await SendAsync(me, HttpMethod.Put, JsonSerializer.Deserialize<JsonElement>(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
        Assert.Equal(("me@mail.com", "Customer", "Lan", "0901234567"), await ReadAsync(me));
    }

    [Fact]
    public async Task Phone_number_saved_before_the_format_was_checked_can_be_read_but_not_saved_again()
    {
        var me = await AddUserAsync("me@mail.com", AccountRole.Customer);
        await WithDatabaseAsync(context => context.Database.ExecuteSqlAsync($"UPDATE users SET phone_number = '09 01'", Ct));

        Assert.Equal("09 01", (await ReadAsync(me)).PhoneNumber);

        var response = await SendAsync(me, HttpMethod.Put, new { fullName = "Lan Anh", phoneNumber = "09 01" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Request_without_a_token_is_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(null, HttpMethod.Get)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(null, HttpMethod.Put, new { fullName = "Lan", phoneNumber = "0907654321" })).StatusCode);
    }

    private async Task<Account> AddUserAsync(string email, AccountRole role)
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

    private async Task<(string Email, string Role, string FullName, string PhoneNumber)> ReadAsync(Account account)
    {
        var response = await SendAsync(account, HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

        return (Text("email"), Text("role"), Text("fullName"), Text("phoneNumber"));

        string Text(string name) => profile.GetProperty(name).GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(Account? account, HttpMethod method, object? body = null)
    {
        using var request = new HttpRequestMessage(method, "/api/users/me");
        request.Content = body is null ? null : JsonContent.Create(body);

        if (account is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(account));

        return await _app.GetTestClient().SendAsync(request, Ct);
    }

    private string Token(Account account) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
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

    private async Task WithDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
