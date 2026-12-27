namespace Vendora.Services.Identity.Infrastructure.Repositories;

public class EfCoreUserRepository(ApplicationDbContext context) : IUserRepository
{
    public void Add(User user)
    {
        context.Users.Add(user);
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
    }

    public async Task<User?> GetWithAddressesForUpdateAsync(Guid id, CancellationToken ct)
    {
        var user = await context.Users
            .FromSql($"SELECT * FROM users WHERE id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

        if (user is null)
            return null;

        // A separate query on purpose. A join would still show the addresses as they were before waiting for the lock.
        await context.Entry(user)
            .Collection(u => u.Addresses)
            .Query()
            .Where(address => address.DeletedAt == null)
            .LoadAsync(ct);

        return user;
    }
}
