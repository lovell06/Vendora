using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Application.Abstractions.Authentication;

namespace Vendora.Services.Identity.Api.Addresses.Update;

public static class UpdateAddressEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapUpdateAddressEndpoint()
        {
            group.MapPut(UpdateAddressRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer);
        }
    }

    private static async Task<IResult> Handle(
        Guid id,
        UpdateAddressRequest request,
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(user.UserId, id);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
