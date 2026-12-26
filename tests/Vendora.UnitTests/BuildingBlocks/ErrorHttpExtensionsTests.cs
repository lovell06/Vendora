using Vendora.BuildingBlocks.Http;
using Vendora.BuildingBlocks.Results;

namespace Vendora.UnitTests.BuildingBlocks;

public sealed class ErrorHttpExtensionsTests
{
    [Fact]
    public void Unavailable_is_503_and_keeps_its_reason_inside()
    {
        var problem = Error.Unavailable("sample.unavailable", "Connection refused (10.0.0.7:8080)").ToProblemDetails();

        Assert.Equal(503, problem.Status);
        Assert.Equal("sample.unavailable", problem.Extensions["code"]);
        Assert.Equal("The service is temporarily unavailable. Try again later.", problem.Detail);
    }
}
