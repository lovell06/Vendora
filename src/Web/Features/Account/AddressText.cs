using Vendora.Web.Gateway;

namespace Vendora.Web.Features.Account;

public static class AddressText
{
    public static string For(AddressDto address) => Join(address.Street, address.Ward, address.District, address.Province);

    public static string For(OrderAddressDto address) => Join(address.Street, address.Ward, address.District, address.Province);

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
}
