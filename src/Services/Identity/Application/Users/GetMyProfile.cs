namespace Vendora.Services.Identity.Application.Users;

public static class GetMyProfile
{
    public sealed record Query(Guid UserId) : IQuery<Response>;

    public sealed record Response(string Email, string Role, string FullName, string PhoneNumber);

    public interface IQueryService
    {
        Task<Response?> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            var response = await queryService.ExecuteAsync(query, cancellationToken);

            return response is null
                ? Result<Response>.Failure(UserErrors.NotFound)
                : Result<Response>.Success(response);
        }
    }
}
