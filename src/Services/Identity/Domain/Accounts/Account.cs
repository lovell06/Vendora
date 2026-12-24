using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Accounts;

public class Account
{
    public Guid Id { get; init; }
    public EmailAddress Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = string.Empty;
    public AccountRole Role { get; private set; }
    public AccountStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public DateTimeOffset? EmailVerifiedAt { get; private set; }
    public bool IsEmailVerified => EmailVerifiedAt is not null;

    private Account()
    {
    }

    public static Account Create(
        EmailAddress email,
        string passwordHash,
        AccountRole role,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new InvalidOperationException("Data invalid. Password Hash is NULL or EMPTY.");

        return new Account
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            PasswordHash = passwordHash,
            Role = role,
            Status = AccountStatus.Active,
            CreatedAt = createdAt,
            UpdatedAt = null,
            // Admins and employees are created internally, so only customers have to verify.
            EmailVerifiedAt = role is AccountRole.Customer ? null : createdAt
        };
    }

    // Call this after the password matched, so that only the owner learns the state of the account.
    public Result EnsureCanSignIn()
    {
        if (Status is AccountStatus.Suspended)
            return Result.Failure(Error.Forbidden(
                code: "login.account_suspended",
                message: "This account is suspended."));

        if (Status is not AccountStatus.Active)
            return Result.Failure(Error.Unauthorized());

        if (!IsEmailVerified)
            return Result.Failure(Error.Forbidden(
                code: "login.email_not_verified",
                message: "Email is not verified."));

        return Result.Success();
    }

    public void ChangePasswordHash(string passwordHash, DateTimeOffset updatedAt)
    {
        PasswordHash = passwordHash;
        UpdatedAt = updatedAt;
    }

    public void VerifyEmail(DateTimeOffset verifiedAt)
    {
        if (EmailVerifiedAt.HasValue)
            return;
        
        EmailVerifiedAt = verifiedAt;
        UpdatedAt = verifiedAt;
    }

    public void Delete(DateTimeOffset updatedAt)
    {
        if (Status is AccountStatus.Deleted)
            return;
        
        Status = AccountStatus.Deleted;
        UpdatedAt = updatedAt;
    }

    public Result Suspend(DateTimeOffset updatedAt)
    {
        switch (Status)
        {
            case AccountStatus.Deleted:
                return Result.Failure(new Error
                {
                    Code = "account_suspend.deleted",
                    Message = "Cannot suspend a deleted account.",
                    Type = ErrorType.Conflict
                });
            
            case AccountStatus.Suspended:
                return Result.Success();
            
            case AccountStatus.Active:
                Status = AccountStatus.Suspended;
                UpdatedAt = updatedAt;
                return Result.Success();
            
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(Status),
                    Status,
                    "Unsupported account status.");
        }
    }

    public Result Restore(DateTimeOffset updatedAt)
    {
        switch (Status)
        {
            case AccountStatus.Suspended:
                return Result.Failure(new Error
                {
                    Code = "account_restore.suspended",
                    Message = "Cannot restore a suspended account.",
                    Type = ErrorType.Conflict
                });
            
            case AccountStatus.Active:
                return Result.Success();
            
            case AccountStatus.Deleted:
                Status = AccountStatus.Active;
                UpdatedAt = updatedAt;
                return Result.Success();
            
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(Status),
                    Status,
                    "Unsupported account status.");
        }
    }

    public Result Reactivate(DateTimeOffset updatedAt)
    {
        switch (Status)
        {
            case AccountStatus.Deleted:
                return Result.Failure(new Error
                {
                    Code = "account_reactivate.deleted",
                    Message = "Cannot reactivate a deleted account.",
                    Type = ErrorType.Conflict
                });
            
            case AccountStatus.Active:
                return Result.Success();
            
            case AccountStatus.Suspended:
                Status = AccountStatus.Active;
                UpdatedAt = updatedAt;
                return Result.Success();
            
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(Status),
                    Status,
                    "Unsupported account status.");
        }
    }
}
