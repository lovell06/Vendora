using Vendora.Services.Identity.Api.Users.CreateEmployeeUser;
using Vendora.Services.Identity.Api.Users.GetProfile;
using Vendora.Services.Identity.Api.Users.UpdateProfile;

namespace Vendora.Services.Identity.Api.Users;

public static class GroupMapper
{
    extension(RouteGroupBuilder api)
    {
        public void MapUserEndpoints()
        {
            var users = api.MapGroup("/users").WithTags("Users");

            users.MapCreateEmployeeUserEndpoint();
            users.MapGetMyProfileEndpoint();
            users.MapUpdateMyProfileEndpoint();
        }
    }
}