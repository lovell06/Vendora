namespace Vendora.Services.Identity.Domain.Users;

// An entry in the address book of a user. Only User changes it, because the default and the limit concern the whole book.
public class UserAddress
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public AddressDetails Details { get; private set; } = null!;
    public bool IsDefault { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public bool IsDeleted => DeletedAt is not null;

    private UserAddress()
    {
    }

    internal static UserAddress Create(Guid userId, AddressDetails details, bool isDefault, DateTimeOffset createdAt)
    {
        return new UserAddress
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Details = details,
            IsDefault = isDefault,
            CreatedAt = createdAt
        };
    }

    internal void ChangeDetails(AddressDetails details, DateTimeOffset updatedAt)
    {
        Details = details;
        UpdatedAt = updatedAt;
    }

    internal void SetDefault(bool isDefault, DateTimeOffset updatedAt)
    {
        IsDefault = isDefault;
        UpdatedAt = updatedAt;
    }

    internal void Delete(DateTimeOffset deletedAt)
    {
        IsDefault = false;
        DeletedAt = deletedAt;
        UpdatedAt = deletedAt;
    }
}
