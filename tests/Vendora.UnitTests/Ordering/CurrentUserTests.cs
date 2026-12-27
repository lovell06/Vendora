using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Vendora.Services.Ordering.Infrastructure.Authentication;

namespace Vendora.UnitTests.Ordering;

public sealed class CurrentUserTests
{
    [Fact]
    public void Email_comes_from_the_email_claim()
    {
        var user = CreateUser(new Claim("email", "lan@example.test"));

        Assert.Equal("lan@example.test", user.Email);
    }

    [Fact]
    public void Missing_or_blank_email_is_an_invalid_identity()
    {
        Assert.Throws<InvalidOperationException>(() => CreateUser().Email);
        Assert.Throws<InvalidOperationException>(() => CreateUser(new Claim("email", " ")).Email);
    }

    private static CurrentUser CreateUser(params Claim[] claims)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims)) });
        return new CurrentUser(accessor);
    }
}
