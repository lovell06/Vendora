namespace Vendora.Services.Identity.Application.Abstractions.Authentication;

public interface IAccessTokenProvider
{
    string Issue(Account account);
    Task RevokeAsync(Guid tokenId, CancellationToken ct);
}