using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Application.Abstractions.Authentication;

namespace Vendora.Services.Identity.Api.Addresses.Add;

public static class AddAddressEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapAddAddressEndpoint()
        {
            group.MapPost(AddAddressRequest.Pattern, Handle)
                .RequireAuthorization(AuthorizationPolicies.Customer);
        }
    }

    private static async Task<IResult> Handle(
        AddAddressRequest request,
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(user.UserId);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        var addressId = result.Value.AddressId;

        return TypedResults.Created($"/api/users/me/addresses/{addressId}", new { id = addressId });
    }
}
