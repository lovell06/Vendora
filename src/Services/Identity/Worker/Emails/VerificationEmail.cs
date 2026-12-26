using System.Net;
using System.Net.Mime;
using Vendora.Services.Identity.Application.Abstractions.Email;

namespace Vendora.Services.Identity.Worker.Emails;

// Content of the email sent after registration. The HTML uses inline styles and
// tables only, because most mail clients strip <style> blocks and modern CSS.
// The link opens the Web /verify-email page, which calls the verify API only
// when the user presses its button.
public static class VerificationEmail
{
    public const string Subject = "Verify your Vendora account";

    // The logo. Mail clients do not show SVG, so it is a JPEG sent inside the email.
    public static readonly InlineImage Header = new(
        ContentId: "header@vendora",
        ContentType: MediaTypeNames.Image.Jpeg,
        Content: ReadHeader());

    public static string BuildVerifyUrl(string webBaseUrl, Guid userId, string token) =>
        $"{webBaseUrl.TrimEnd('/')}/verify-email?userId={userId}&token={Uri.EscapeDataString(token)}";

    public static string PlainText(string email, string verifyUrl, TimeSpan ttl) =>
        $"""
        Hi there,

        Thanks for signing up for Vendora with {email}.
        Open the link below to verify your email address:

        {verifyUrl}

        This link expires in {FormatTtl(ttl)} and can only be used once.

        If you did not create a Vendora account, you can ignore this email.

        Vendora
        """;

    public static string Html(string email, string verifyUrl, TimeSpan ttl)
    {
        var safeEmail = WebUtility.HtmlEncode(email);
        var safeUrl = WebUtility.HtmlEncode(verifyUrl);
        var safeTtl = WebUtility.HtmlEncode(FormatTtl(ttl));

        return $"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>{Subject}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#eff2ff;">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#eff2ff;padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background-color:#ffffff;border-radius:32px;overflow:hidden;font-family:'Roboto Flex',Roboto,-apple-system,BlinkMacSystemFont,'Segoe UI',Helvetica,Arial,sans-serif;color:#1a1b21;">
                  <tr>
                    <td style="padding:0;font-size:0;line-height:0;">
                      <img src="cid:{Header.ContentId}" width="560" alt="Vendora" style="display:block;width:100%;max-width:560px;height:auto;border:0;border-radius:32px 32px 0 0;">
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:32px 32px 0 32px;">
                      <h1 style="margin:0 0 12px 0;font-size:28px;line-height:1.25;font-weight:700;color:#0f1f4b;">Verify your email</h1>
                      <p style="margin:0 0 8px 0;font-size:16px;line-height:1.6;color:#46464c;">Hi there,</p>
                      <p style="margin:0 0 24px 0;font-size:16px;line-height:1.6;color:#46464c;">
                        Thanks for signing up for Vendora with <strong style="color:#1a1b21;">{safeEmail}</strong>.
                        Press the button below to verify your email address.
                      </p>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:0 32px;">
                      <table role="presentation" align="center" cellpadding="0" cellspacing="0" style="margin:0 auto;">
                        <tr>
                          <td align="center" bgcolor="#2563eb" style="border-radius:28px;">
                            <a href="{safeUrl}" target="_blank" rel="noopener" style="display:inline-block;padding:18px 36px;font-size:17px;font-weight:700;line-height:1.2;color:#ffffff;text-decoration:none;border-radius:28px;">Verify email</a>
                          </td>
                        </tr>
                      </table>
                      <p style="margin:18px 0 0 0;font-size:14px;line-height:1.5;color:#5b5b62;">
                        This link expires in <strong style="color:#1a1b21;">{safeTtl}</strong> and can only be used once.
                      </p>
                      <p style="margin:18px 0 0 0;font-size:13px;line-height:1.5;color:#5b5b62;">If the button doesn't work, copy this link into your browser:</p>
                      <p style="margin:4px 0 0 0;font-size:13px;line-height:1.5;word-break:break-all;"><a href="{safeUrl}" target="_blank" rel="noopener" style="color:#2563eb;text-decoration:underline;">{safeUrl}</a></p>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px 32px 32px 32px;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td style="background-color:#f7f6fb;border-radius:20px;padding:16px 20px;font-size:13px;line-height:1.6;color:#5b5b62;">
                        If you did not create a Vendora account, you can ignore this email.
                      </td></tr></table>
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;
    }

    private static byte[] ReadHeader()
    {
        using var stream = typeof(VerificationEmail).Assembly.GetManifestResourceStream("Emails.header.jpg")
                           ?? throw new InvalidOperationException("The email header image is missing from the assembly.");
        using var content = new MemoryStream();
        stream.CopyTo(content);

        return content.ToArray();
    }

    private static string FormatTtl(TimeSpan ttl)
    {
        var minutes = (int)Math.Round(ttl.TotalMinutes);
        return minutes == 1 ? "1 minute" : $"{minutes} minutes";
    }
}
