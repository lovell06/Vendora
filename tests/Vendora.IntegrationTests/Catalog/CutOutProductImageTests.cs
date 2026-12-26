using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Vendora.BuildingBlocks.Http;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Api;
using Vendora.Services.Catalog.Api.Extensions;
using Vendora.Services.Catalog.Application;
using Vendora.Services.Catalog.Application.Abstractions.Clients.Imaging;
using Vendora.Services.Catalog.Application.Products;

namespace Vendora.IntegrationTests.Catalog;

// The real API with its token checks and policies. Only Imaging is replaced.
public sealed class CutOutProductImageTests : IAsyncLifetime
{
    private readonly RSA _key = RSA.Create(2048);
    private readonly string _publicKeyPath = Path.GetTempFileName();
    private readonly FakeBackgroundRemover _imaging = new();
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(_publicKeyPath, _key.ExportSubjectPublicKeyInfoPem(), Ct);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:PublicKeyPath"] = _publicKeyPath
        });

        builder.Services.AddApplicationLayer().AddApiLayer(builder.Configuration);
        builder.Services.AddSingleton<IImageBackgroundRemover>(_imaging);

        _app = builder.Build();
        _app.UseVendoraProblemDetails();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapEndpoints();

        await _app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_publicKeyPath);
    }

    [Fact]
    public async Task Admin_gets_the_cutout()
    {
        _imaging.Answer = Result<byte[]?>.Success([7, 8]);

        var response = await PostAsync("Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal([7, 8], await response.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task Transparent_image_has_no_cutout()
    {
        _imaging.Answer = Result<byte[]?>.Success(null);

        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("Admin")).StatusCode);
    }

    [Fact]
    public async Task Imaging_that_is_off_is_503()
    {
        _imaging.Answer = Result<byte[]?>.Failure(
            Error.Unavailable("product_image.cutout_unavailable", "Connection refused (imaging-api:8080)"));

        var response = await PostAsync("Admin");

        await AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable, "product_image.cutout_unavailable");
        Assert.DoesNotContain("imaging-api", await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData("Employee", HttpStatusCode.Forbidden)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_admin_may_ask(string? role, HttpStatusCode expected)
    {
        Assert.Equal(expected, (await PostAsync(role)).StatusCode);
        Assert.Equal(0, _imaging.Calls);
    }

    [Theory]
    [InlineData("image/gif", 10, "product_creation.image_type_not_allowed")]
    [InlineData("image/jpeg", 0, "product_creation.image_empty")]
    [InlineData("image/jpeg", ProductImageFiles.MaxSizeBytes + 1, "product_creation.image_too_large")]
    public async Task Bad_file_is_refused_before_it_is_sent_to_imaging(string contentType, long size, string code)
    {
        await AssertProblemAsync(await PostAsync("Admin", contentType, size), HttpStatusCode.BadRequest, code);
        Assert.Equal(0, _imaging.Calls);
    }

    [Fact]
    public async Task Request_without_a_file_is_refused()
    {
        await AssertProblemAsync(await PostAsync("Admin", field: "other"), HttpStatusCode.BadRequest, "request.invalid");
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    private async Task<HttpResponseMessage> PostAsync(
        string? role, string contentType = "image/jpeg", long size = 10, string field = "image")
    {
        using var file = new ByteArrayContent(new byte[size]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using var form = new MultipartFormDataContent();
        form.Add(file, field, "photo");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/products/images/cutout") { Content = form };
        if (role is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(role));

        return await _app.GetTestClient().SendAsync(request, Ct);
    }

    private string CreateToken(string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        Claims = new Dictionary<string, object> { ["sub"] = "1", ["role"] = role },
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256)
    });

    private sealed class FakeBackgroundRemover : IImageBackgroundRemover
    {
        public Result<byte[]?> Answer { get; set; } = Result<byte[]?>.Success(null);

        public int Calls { get; private set; }

        public Task<Result<byte[]?>> RemoveAsync(ProductImageUpload image, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Answer);
        }
    }
}
