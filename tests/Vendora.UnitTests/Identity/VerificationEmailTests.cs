using Vendora.Services.Identity.Worker.Emails;

namespace Vendora.UnitTests.Identity;

public sealed class VerificationEmailTests
{
    [Fact]
    public void The_html_shows_the_logo_that_is_sent_with_the_email()
    {
        var html = VerificationEmail.Html("lan@example.com", "https://shop.test/verify-email", TimeSpan.FromMinutes(5));

        Assert.Contains($"src=\"cid:{VerificationEmail.Header.ContentId}\"", html);

        // A JPEG file starts with FF D8 FF.
        Assert.Equal([0xFF, 0xD8, 0xFF], VerificationEmail.Header.Content.Take(3));
    }
}
