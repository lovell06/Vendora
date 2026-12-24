namespace Vendora.Services.Identity.Infrastructure.Repositories;

public class EfCoreAccountRepository(ApplicationDbContext context) : IAccountRepository
{
    public void Add(Account account)
    {
        context.Accounts.Add(account);
    }

    public async Task<bool> ExistsByEmailAsync(EmailAddress email, CancellationToken ct)
    {
        return await context.Accounts.AnyAsync(a => a.Email == email, ct);
    }

    public async Task<Account?> GetByEmailAsync(EmailAddress email, CancellationToken ct)
    {
        return await context.Accounts.SingleOrDefaultAsync(a => a.Email == email, ct);
    }

    public async Task<Account?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct);
    }
}
