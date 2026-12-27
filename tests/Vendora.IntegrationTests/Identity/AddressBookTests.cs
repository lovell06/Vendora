using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Identity.Domain.Accounts;

namespace Vendora.IntegrationTests.Identity;

public sealed class AddressBookTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Url = "/api/users/me/addresses";

    private IdentityApi _api = null!;
    private Account _me = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await IdentityApi.StartAsync(postgres);
        _me = await _api.AddUserAsync("me@mail.com");
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Address_is_added_read_changed_and_removed()
    {
        var added = await _api.SendAsync(_me, HttpMethod.Post, Url, new
        {
            recipientName = " Lan ", phoneNumber = "0901234567", province = "Hà Nội", district = "Hoàn Kiếm",
            ward = "Phường Cửa Nam", street = "1 Tràng Thi", note = "Gọi trước", isDefault = false
        });

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var url = added.Headers.Location!.ToString();
        Assert.Equal($"{Url}/{(await ReadAsync(added)).GetProperty("id").GetGuid()}", url);
        Assert.Equal(
            ("Lan", "0901234567", "Hà Nội", "Hoàn Kiếm", "Phường Cửa Nam", "1 Tràng Thi", "Gọi trước", true),
            await GetAsync(url));

        var changed = await _api.SendAsync(_me, HttpMethod.Put, url, NewAddress("Minh"));

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(
            ("Minh", "0907654321", "Đà Nẵng", null, "Phường Hải Châu", "2 Bạch Đằng", null, true),
            await GetAsync(url));

        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(_me, HttpMethod.Delete, url)).StatusCode);
        await AssertProblemAsync(await _api.SendAsync(_me, HttpMethod.Get, url), HttpStatusCode.NotFound, "address.not_found");
        Assert.Empty(await ListAsync());

        // Removing is a soft delete.
        await _api.WithDatabaseAsync(async context => Assert.NotNull((await context.UserAddresses.SingleAsync(Ct)).DeletedAt));
    }

    [Fact]
    public async Task Default_address_comes_first_and_then_the_newest()
    {
        var a = await AddAsync("A");
        var b = await AddAsync("B");
        await AddAsync("C");
        Assert.Equal(["A*", "C", "B"], await ListAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await SetDefaultAsync(b)).StatusCode);
        Assert.Equal(["B*", "C", "A"], await ListAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await SetDefaultAsync(a)).StatusCode);
        Assert.Equal(["A*", "C", "B"], await ListAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(_me, HttpMethod.Delete, a)).StatusCode);
        Assert.Equal(["C*", "B"], await ListAsync());
    }

    [Fact]
    public async Task Only_two_of_five_requests_at_once_fit_next_to_eight_addresses()
    {
        for (var i = 0; i < 8; i++)
            await AddAsync($"{i}");

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(i => _api.SendAsync(_me, HttpMethod.Post, Url, NewAddress($"new {i}"))));

        Assert.Equal(2, responses.Count(response => response.StatusCode is HttpStatusCode.Created));
        foreach (var response in responses.Where(response => response.StatusCode is not HttpStatusCode.Created))
            await AssertProblemAsync(response, HttpStatusCode.Conflict, "address.limit_reached");
        await AssertBookIsValidAsync(expectedCount: 10);
    }

    [Fact]
    public async Task First_addresses_added_at_once_get_one_default()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(i => _api.SendAsync(_me, HttpMethod.Post, Url, NewAddress($"new {i}"))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        await AssertBookIsValidAsync(expectedCount: 5);
    }

    [Fact]
    public async Task Changing_and_removing_the_default_at_once_leaves_one_default()
    {
        var urls = new List<string>();
        for (var i = 0; i < 6; i++)
            urls.Add(await AddAsync($"{i}"));

        var responses = await Task.WhenAll(
        [
            .. urls[1..5].Select(SetDefaultAsync),
            _api.SendAsync(_me, HttpMethod.Delete, urls[0]),
            _api.SendAsync(_me, HttpMethod.Delete, urls[5])
        ]);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        await AssertBookIsValidAsync(expectedCount: 4);
    }

    [Fact]
    public async Task Address_of_another_customer_is_not_found()
    {
        var mine = await AddAsync("Mine");
        var other = await _api.AddUserAsync("other@mail.com");

        foreach (var response in new[]
                 {
                     await _api.SendAsync(other, HttpMethod.Get, mine),
                     await _api.SendAsync(other, HttpMethod.Put, mine, NewAddress("Stolen")),
                     await _api.SendAsync(other, HttpMethod.Put, $"{mine}/default"),
                     await _api.SendAsync(other, HttpMethod.Delete, mine)
                 })
        {
            await AssertProblemAsync(response, HttpStatusCode.NotFound, "address.not_found");
        }

        Assert.Empty((await ReadAsync(await _api.SendAsync(other, HttpMethod.Get, Url))).GetProperty("addresses").EnumerateArray());
        Assert.Equal(["Mine*"], await ListAsync());
    }

    [Fact]
    public async Task Bad_fields_are_named_and_nothing_is_saved()
    {
        var url = await AddAsync("Lan");

        foreach (var response in new[]
                 {
                     await _api.SendAsync(_me, HttpMethod.Post, Url, new { recipientName = "Minh", phoneNumber = "0901234567" }),
                     await _api.SendAsync(_me, HttpMethod.Put, url, new { recipientName = "Minh", phoneNumber = "0901234567" })
                 })
        {
            var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "address.required_field_missing");
            Assert.Equal(
                ["province", "ward", "street"],
                problem.GetProperty("errors").EnumerateObject().Select(field => field.Name));
        }

        Assert.Equal(["Lan*"], await ListAsync());
    }

    [Theory]
    [InlineData(AccountRole.Admin, HttpStatusCode.Forbidden)]
    [InlineData(AccountRole.Employee, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_customers_have_an_address_book(AccountRole? role, HttpStatusCode expected)
    {
        var account = role is null ? null : await _api.AddUserAsync("staff@mail.com", role.Value);
        var id = Guid.NewGuid();

        foreach (var response in new[]
                 {
                     await _api.SendAsync(account, HttpMethod.Get, Url),
                     await _api.SendAsync(account, HttpMethod.Post, Url, NewAddress("Staff")),
                     await _api.SendAsync(account, HttpMethod.Get, $"{Url}/{id}"),
                     await _api.SendAsync(account, HttpMethod.Put, $"{Url}/{id}", NewAddress("Staff")),
                     await _api.SendAsync(account, HttpMethod.Delete, $"{Url}/{id}"),
                     await _api.SendAsync(account, HttpMethod.Put, $"{Url}/{id}/default")
                 })
        {
            Assert.Equal(expected, response.StatusCode);
        }
    }

    private static object NewAddress(string recipientName) => new
    {
        recipientName, phoneNumber = "0907654321", province = "Đà Nẵng", ward = "Phường Hải Châu", street = "2 Bạch Đằng"
    };

    private async Task<string> AddAsync(string recipientName)
    {
        var response = await _api.SendAsync(_me, HttpMethod.Post, Url, NewAddress(recipientName));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return response.Headers.Location!.ToString();
    }

    private Task<HttpResponseMessage> SetDefaultAsync(string url) => _api.SendAsync(_me, HttpMethod.Put, $"{url}/default");

    // Recipient names in the order of the list. The default address is marked with a star.
    private async Task<List<string>> ListAsync()
    {
        var list = await ReadAsync(await _api.SendAsync(_me, HttpMethod.Get, Url));

        return list.GetProperty("addresses").EnumerateArray()
            .Select(address => address.GetProperty("recipientName").GetString()
                               + (address.GetProperty("isDefault").GetBoolean() ? "*" : ""))
            .ToList();
    }

    private async Task<(string?, string?, string?, string?, string?, string?, string?, bool)> GetAsync(string url)
    {
        var address = await ReadAsync(await _api.SendAsync(_me, HttpMethod.Get, url));

        return (Text("recipientName"), Text("phoneNumber"), Text("province"), Text("district"), Text("ward"), Text("street"),
            Text("note"), address.GetProperty("isDefault").GetBoolean());

        string? Text(string name) => address.GetProperty(name).GetString();
    }

    private async Task AssertBookIsValidAsync(int expectedCount)
    {
        var names = await ListAsync();

        Assert.Equal(expectedCount, names.Count);
        Assert.Single(names, name => name.EndsWith('*'));
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);

        var problem = await ReadAsync(response);
        Assert.Equal(code, problem.GetProperty("code").GetString());

        return problem;
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}
