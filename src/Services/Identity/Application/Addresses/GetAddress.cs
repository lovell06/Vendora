namespace Vendora.Services.Identity.Application.Addresses;

public static class GetAddress
{
    public sealed record Query(Guid UserId, Guid AddressId) : IQuery<AddressDto>;

    public interface IQueryService
    {
        Task<AddressDto?> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, AddressDto>
    {
        public async Task<Result<AddressDto>> Handle(Query query, CancellationToken cancellationToken)
        {
            var address = await queryService.ExecuteAsync(query, cancellationToken);

            return address is null
                ? Result<AddressDto>.Failure(AddressErrors.NotFound)
                : Result<AddressDto>.Success(address);
        }
    }
}
