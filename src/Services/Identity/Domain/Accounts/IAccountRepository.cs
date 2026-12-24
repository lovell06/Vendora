namespace Vendora.Services.Identity.Domain.Accounts;

public interface IAccountRepository
{
    public Task<Account?> GetByIdAsync(Guid id, CancellationToken ct);
    public Task<Account?> GetByEmailAsync(EmailAddress email, CancellationToken ct);
    public Task<bool> ExistsByEmailAsync(EmailAddress email, CancellationToken ct);
    public void Add(Account account);
}
