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
}
