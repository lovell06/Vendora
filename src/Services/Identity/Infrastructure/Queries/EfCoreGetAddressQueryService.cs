using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Infrastructure.Queries;

public sealed class EfCoreGetAddressQueryService(ApplicationDbContext context) : GetAddress.IQueryService
{
    public async Task<AddressDto?> ExecuteAsync(GetAddress.Query query, CancellationToken cancellationToken)
    {
        return await context.UserAddresses
            .Where(address =>
                address.Id == query.AddressId
                && address.UserId == query.UserId
                && address.DeletedAt == null)
            .Select(AddressProjection.ToDto)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
