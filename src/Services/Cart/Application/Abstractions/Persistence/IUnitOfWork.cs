namespace Vendora.Services.Cart.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct);

    // Returns false when another request changed the same data first. Nothing is saved then, and
    // everything loaded so far is forgotten: load it again before the next try.
    Task<bool> TrySaveChangesAsync(CancellationToken ct);
}