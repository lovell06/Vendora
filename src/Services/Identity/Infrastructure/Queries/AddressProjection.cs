using System.Linq.Expressions;
using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Infrastructure.Queries;

internal static class AddressProjection
{
    public static readonly Expression<Func<UserAddress, AddressDto>> ToDto = address => new AddressDto(
        address.Id,
        address.Details.RecipientName,
        address.Details.PhoneNumber.Value,
        address.Details.Province,
        address.Details.District,
        address.Details.Ward,
        address.Details.Street,
        address.Details.Note,
        address.IsDefault);
}
