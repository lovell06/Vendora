namespace Vendora.Services.Identity.Application.Abstractions.Email;

// An image sent inside the email. The HTML body shows it with <img src="cid:{ContentId}">.
public sealed record InlineImage(string ContentId, string ContentType, byte[] Content);
