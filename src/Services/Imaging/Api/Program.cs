using Vendora.BuildingBlocks.Http;
using Vendora.Services.Imaging.Api;
using Vendora.Services.Imaging.Api.Cutouts;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddSimpleConsole(options =>
{
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "[yyyy-MM-dd HH:mm:ss] ";
});

builder.Services.AddApiLayer();

// Loading takes a second or two. It happens before the first request, so a missing model stops the start.
var modelPath = Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["Imaging:ModelPath"] ?? throw new InvalidOperationException("Missing Imaging:ModelPath."));

using var model = new IsNetSubjectModel(modelPath);
builder.Services.AddSingleton<ISubjectModel>(model);

var app = builder.Build();

app.UseVendoraProblemDetails();

app.UseRateLimiter();

app.MapHealthChecks("/health");

app.MapEndpoints();

app.Run();
