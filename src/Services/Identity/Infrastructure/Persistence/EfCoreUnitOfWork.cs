using Microsoft.EntityFrameworkCore.Storage;

namespace Vendora.Services.Identity.Infrastructure.Persistence;

public class EfCoreUnitOfWork(ApplicationDbContext context) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        await ClearOldDefaultAddressesAsync(cancellationToken);

        return await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        return new EfCoreUnitOfWorkTransaction(transaction);
    }

    // EF Core may write the new default address before the old one, and ux_user_addresses_default
    // refuses two of them even for a moment. So the old one is cleared first, in the same transaction.
    private async Task ClearOldDefaultAddressesAsync(CancellationToken cancellationToken)
    {
        var oldDefaultIds = context.ChangeTracker
            .Entries<UserAddress>()
            .Where(entry =>
                entry.State is EntityState.Modified
                && entry.Property(address => address.IsDefault) is { OriginalValue: true, CurrentValue: false })
            .Select(entry => entry.Entity.Id)
            .ToList();

        if (oldDefaultIds.Count == 0)
            return;

        await context.UserAddresses
            .Where(address => oldDefaultIds.Contains(address.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(address => address.IsDefault, false),
                cancellationToken);
    }
}

public sealed class EfCoreUnitOfWorkTransaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
{
    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await transaction.CommitAsync(cancellationToken);
    }
}
