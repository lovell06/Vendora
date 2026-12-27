using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Users;

// The profile of an account. It shares its id with the account, which owns everything about signing in.
public class User
{
    public const int MaxFullNameLength = 256;
    public const int MaxAddresses = 10;

    public Guid Id { get; init; }
    public string FullName { get; private set; } = string.Empty;
    public PhoneNumber PhoneNumber { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    private readonly List<UserAddress> _addresses = [];
    public IReadOnlyList<UserAddress> Addresses => _addresses;

    private User()
    {
    }

    public static Result<User> Create(
        Guid accountId,
        string fullName,
        string phoneNumber,
        DateTimeOffset createdAt)
    {
        if (accountId == Guid.Empty)
        {
            throw new InvalidOperationException("Data invalid. Account id is EMPTY.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Result<User>.Failure(new Error
            {
                Code = "user_create_customer.full_name_empty",
                Message = "Full name is required.",
                Type = ErrorType.Validation
            });
        }

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return Result<User>.Failure(new Error
            {
                Code = "user_create_customer.phone_number_empty",
                Message = "Phone number is required.",
                Type = ErrorType.Validation
            });
        }

        if (!PhoneNumber.TryCreate(phoneNumber, out var validPhoneNumber))
        {
            return Result<User>.Failure(new Error
            {
                Code = "user_create_customer.phone_number_invalid",
                Message = "Phone number is invalid.",
                Type = ErrorType.Validation
            });
        }

        return Result<User>.Success(new User
        {
            Id = accountId,
            FullName = fullName,
            PhoneNumber = validPhoneNumber,
            CreatedAt = createdAt,
            UpdatedAt = null
        });
    }

    public Result Rename(string? fullName, DateTimeOffset updatedAt)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return Result.Failure(UserErrors.FullNameEmpty);

        fullName = fullName.Trim();

        if (fullName.Length > MaxFullNameLength)
            return Result.Failure(UserErrors.FullNameTooLong);

        FullName = fullName;
        UpdatedAt = updatedAt;

        return Result.Success();
    }

    public Result ChangePhoneNumber(string? phoneNumber, DateTimeOffset updatedAt)
    {
        if (!PhoneNumber.TryCreate(phoneNumber, out var validPhoneNumber))
            return Result.Failure(UserErrors.PhoneNumberInvalid);

        PhoneNumber = validPhoneNumber;
        UpdatedAt = updatedAt;

        return Result.Success();
    }

    // The first address becomes the default one.
    public Result<UserAddress> AddAddress(AddressDetails details, DateTimeOffset createdAt)
    {
        var current = CurrentAddresses().ToList();

        if (current.Count >= MaxAddresses)
            return Result<UserAddress>.Failure(AddressErrors.LimitReached);

        var address = UserAddress.Create(Id, details, isDefault: current.Count == 0, createdAt);

        _addresses.Add(address);

        return Result<UserAddress>.Success(address);
    }

    public Result UpdateAddress(Guid addressId, AddressDetails details, DateTimeOffset updatedAt)
    {
        if (FindAddress(addressId) is not { } address)
            return Result.Failure(AddressErrors.NotFound);

        address.ChangeDetails(details, updatedAt);

        return Result.Success();
    }

    public Result SetDefaultAddress(Guid addressId, DateTimeOffset updatedAt)
    {
        if (FindAddress(addressId) is not { } address)
            return Result.Failure(AddressErrors.NotFound);

        if (address.IsDefault)
            return Result.Success();

        CurrentAddresses().SingleOrDefault(other => other.IsDefault)?.SetDefault(false, updatedAt);
        address.SetDefault(true, updatedAt);

        return Result.Success();
    }

    // When the default address goes, the newest of the others takes its place.
    public Result RemoveAddress(Guid addressId, DateTimeOffset deletedAt)
    {
        if (FindAddress(addressId) is not { } address)
            return Result.Failure(AddressErrors.NotFound);

        var wasDefault = address.IsDefault;
        address.Delete(deletedAt);

        if (wasDefault)
        {
            CurrentAddresses()
                .OrderByDescending(other => other.CreatedAt)
                .ThenByDescending(other => other.Id)
                .FirstOrDefault()
                ?.SetDefault(true, deletedAt);
        }

        return Result.Success();
    }

    private UserAddress? FindAddress(Guid addressId) =>
        CurrentAddresses().SingleOrDefault(address => address.Id == addressId);

    private IEnumerable<UserAddress> CurrentAddresses() => _addresses.Where(address => !address.IsDeleted);
}
