using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Infrastructure.Queries;

public sealed class EfCoreListAddressesQueryService(ApplicationDbContext context) : ListAddresses.IQueryService
{
    public async Task<ListAddresses.Response> ExecuteAsync(ListAddresses.Query query, CancellationToken cancellationToken)
    {
        var addresses = await context.UserAddresses
            .Where(address => address.UserId == query.UserId && address.DeletedAt == null)
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.CreatedAt)
            .ThenByDescending(address => address.Id)
            .Select(AddressProjection.ToDto)
            .ToListAsync(cancellationToken);

        return new ListAddresses.Response(addresses);
    }
}
