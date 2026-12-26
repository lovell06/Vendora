using Vendora.Services.Identity.Application.Users;

namespace Vendora.Services.Identity.Infrastructure.Queries;

public sealed class EfCoreGetMyProfileQueryService(ApplicationDbContext context) : GetMyProfile.IQueryService
{
    public async Task<GetMyProfile.Response?> ExecuteAsync(GetMyProfile.Query query, CancellationToken cancellationToken)
    {
        return await context.Users
            .Where(user => user.Id == query.UserId)
            .Join(
                context.Accounts,
                user => user.Id,
                account => account.Id,
                (user, account) => new GetMyProfile.Response(
                    account.Email.Value,
                    account.Role.ToString(),
                    user.FullName,
                    user.PhoneNumber.Value))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
