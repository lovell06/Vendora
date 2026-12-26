using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Users;

namespace Vendora.Services.Identity.Api.Users.GetProfile;

public static class GetMyProfileEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapGetMyProfileEndpoint()
        {
            group.MapGet(GetMyProfileRequest.Pattern, Handle)
                .RequireAuthorization();
        }
    }

    private static async Task<IResult> Handle(
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new GetMyProfile.Query(user.UserId);

        var result = await sender.Send(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}
