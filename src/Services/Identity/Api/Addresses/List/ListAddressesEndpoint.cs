using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Api.Addresses.List;

public static class ListAddressesEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapListAddressesEndpoint()
        {
            group.MapGet(ListAddressesRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer);
        }
    }

    private static async Task<IResult> Handle(
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new ListAddresses.Query(user.UserId);

        var result = await sender.Send(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}
