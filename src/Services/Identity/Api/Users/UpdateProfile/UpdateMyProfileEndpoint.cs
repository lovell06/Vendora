using Vendora.Services.Identity.Application.Abstractions.Authentication;

namespace Vendora.Services.Identity.Api.Users.UpdateProfile;

public static class UpdateMyProfileEndpoint
{
    extension(RouteGroupBuilder group)
    {
        public void MapUpdateMyProfileEndpoint()
        {
            group.MapPut(UpdateMyProfileRequest.Pattern, Handle)
                .RequireAuthorization();
        }
    }

    private static async Task<IResult> Handle(
        UpdateMyProfileRequest request,
        ICurrentUser user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(user.UserId);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
