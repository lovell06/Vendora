using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Api.Addresses.Get;

public static class GetAddressEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapGetAddressEndpoint()
        {
            group.MapGet(GetAddressRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer);
        }
    }

    private static async Task<IResult> Handle(
        Guid id,
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new GetAddress.Query(user.UserId, id);

        var result = await sender.Send(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}
