using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Users;

// The profile of an account. It shares its id with the account, which owns everything about signing in.
public class User
{
    public Guid Id { get; init; }
    public string FullName { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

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

        return Result<User>.Success(new User
        {
            Id = accountId,
            FullName = fullName,
            PhoneNumber = phoneNumber,
            CreatedAt = createdAt,
            UpdatedAt = null
        });
    }

    public void Rename(string fullName, DateTimeOffset updatedAt)
    {
        FullName = fullName;
        UpdatedAt = updatedAt;
    }

    public void ChangePhoneNumber(string phoneNumber, DateTimeOffset updatedAt)
    {
        PhoneNumber = phoneNumber;
        UpdatedAt = updatedAt;
    }
}
