using Microsoft.EntityFrameworkCore.Storage;
using Vendora.Services.Inventory.Application.Abstractions.Persistence.Exceptions;

namespace Vendora.Services.Inventory.Infrastructure.Persistence;

public sealed class EfCoreUnitOfWork(ApplicationDbContext context) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        // The inbox owns its transaction and commits the message and stock together.
        var ownedTransaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        return new EfCoreUnitOfWorkTransaction(context, ownedTransaction);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException("Inventory item was modified concurrently.", e);
        }
    }
}

internal sealed class EfCoreUnitOfWorkTransaction(
    ApplicationDbContext context, IDbContextTransaction? ownedTransaction) : IUnitOfWorkTransaction
{
    private bool _committed;

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (ownedTransaction is null)
            return;

        await ownedTransaction.CommitAsync(cancellationToken);
        _committed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (ownedTransaction is null)
            return;

        await ownedTransaction.DisposeAsync();
        if (!_committed)
            context.ChangeTracker.Clear();
    }
}
