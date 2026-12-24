namespace Vendora.Services.Identity.Domain.Users;

public interface IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    public void Add(User user);
}
