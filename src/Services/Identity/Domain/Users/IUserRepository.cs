namespace Vendora.Services.Identity.Domain.Users;

public interface IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct);

    // Loads the addresses that are not deleted. Until the transaction ends, nobody else can load the same user this way,
    // so requests that change one address book run one after another.
    public Task<User?> GetWithAddressesForUpdateAsync(Guid id, CancellationToken ct);

    public void Add(User user);
}
