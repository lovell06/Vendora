namespace Vendora.Services.Ordering.Application.Abstractions.Authentication;

public interface ICurrentUser
{
    Guid UserId { get; }
    string Email { get; }

    Task<string> GetAccessTokenAsync();
}
