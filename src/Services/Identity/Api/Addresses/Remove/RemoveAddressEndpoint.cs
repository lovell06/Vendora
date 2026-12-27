using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Api.Addresses.Remove;

public static class RemoveAddressEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapRemoveAddressEndpoint()
        {
            group.MapDelete(RemoveAddressRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer);
        }
    }

    private static async Task<IResult> Handle(
        Guid id,
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = new RemoveAddress.Command(user.UserId, id);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
