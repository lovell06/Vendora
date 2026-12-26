using Vendora.Services.Identity.Application.Users;

namespace Vendora.Services.Identity.Api.Users.UpdateProfile;

public sealed class UpdateMyProfileRequest
{
    public const string Pattern = "/me";

    // Not required, so that a missing field gets the error code of that field.
    public string? FullName { get; init; }
    public string? PhoneNumber { get; init; }

    public UpdateMyProfile.Command ToCommand(Guid userId)
    {
        return new UpdateMyProfile.Command(userId, FullName, PhoneNumber);
    }
}
