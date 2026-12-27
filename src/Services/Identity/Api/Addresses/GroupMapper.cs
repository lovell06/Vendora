using Vendora.Services.Identity.Api.Addresses.Add;
using Vendora.Services.Identity.Api.Addresses.Get;
using Vendora.Services.Identity.Api.Addresses.List;
using Vendora.Services.Identity.Api.Addresses.Remove;
using Vendora.Services.Identity.Api.Addresses.SetDefault;
using Vendora.Services.Identity.Api.Addresses.Update;

namespace Vendora.Services.Identity.Api.Addresses;

public static class GroupMapper
{
    extension(RouteGroupBuilder api)
    {
        public void MapAddressEndpoints()
        {
            var addresses = api.MapGroup("/users/me/addresses").WithTags("Addresses");

            addresses.MapListAddressesEndpoint();
            addresses.MapGetAddressEndpoint();
            addresses.MapAddAddressEndpoint();
            addresses.MapUpdateAddressEndpoint();
            addresses.MapRemoveAddressEndpoint();
            addresses.MapSetDefaultAddressEndpoint();
        }
    }
}
