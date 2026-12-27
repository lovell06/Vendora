using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Identity.Domain.Accounts;

namespace Vendora.IntegrationTests.Identity;

public sealed class MyProfileTests(PostgresServer postgres) : IAsyncLifetime
{
    private IdentityApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await IdentityApi.StartAsync(postgres);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData(AccountRole.Admin)]
    [InlineData(AccountRole.Employee)]
    [InlineData(AccountRole.Customer)]
    public async Task Every_role_reads_and_changes_only_its_own_profile(AccountRole role)
    {
        var me = await _api.AddUserAsync("me@mail.com", role);
        var other = await _api.AddUserAsync("other@mail.com", role);

        Assert.Equal(("me@mail.com", role.ToString(), "Lan", "0901234567"), await ReadAsync(me));

        var response = await SendAsync(me, HttpMethod.Put, new { fullName = " Lan Anh ", phoneNumber = " +84907654321 " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(("me@mail.com", role.ToString(), "Lan Anh", "+84907654321"), await ReadAsync(me));
        Assert.Equal(("other@mail.com", role.ToString(), "Lan", "0901234567"), await ReadAsync(other));
    }

    [Fact]
    public async Task Email_role_and_id_in_the_body_change_nothing()
    {
        var me = await _api.AddUserAsync("me@mail.com");
        var other = await _api.AddUserAsync("other@mail.com");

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
        var me = await _api.AddUserAsync("me@mail.com");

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
        var me = await _api.AddUserAsync("me@mail.com");
        await _api.WithDatabaseAsync(context => context.Database.ExecuteSqlAsync($"UPDATE users SET phone_number = '09 01'", Ct));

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

    private async Task<(string Email, string Role, string FullName, string PhoneNumber)> ReadAsync(Account account)
    {
        var response = await SendAsync(account, HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

        return (Text("email"), Text("role"), Text("fullName"), Text("phoneNumber"));

        string Text(string name) => profile.GetProperty(name).GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(Account? account, HttpMethod method, object? body = null) =>
        _api.SendAsync(account, method, "/api/users/me", body);
}
