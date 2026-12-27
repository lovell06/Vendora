namespace Vendora.Services.Identity.Application.Addresses;

public static class ListAddresses
{
    public sealed record Query(Guid UserId) : IQuery<Response>;

    // The default address comes first, then the newest. There are no pages, because the address book is small.
    public sealed record Response(IReadOnlyList<AddressDto> Addresses);

    public interface IQueryService
    {
        Task<Response> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            return Result<Response>.Success(await queryService.ExecuteAsync(query, cancellationToken));
        }
    }
}
