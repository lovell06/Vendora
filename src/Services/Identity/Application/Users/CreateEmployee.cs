using Vendora.Services.Identity.Application.Authentication;

namespace Vendora.Services.Identity.Application.Users;

public static class CreateEmployee
{
    public sealed record Command(
        string Email,
        string Password,
        string FullName,
        string PhoneNumber) : ICommand;

    public sealed class Handler(
        IAccountRepository accountRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider clock,
        IPasswordHashProvider passwordHashProvider,
        ILogger<Handler> logger) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var emailResult = EmailAddress.Create(cmd.Email);

            if (emailResult.IsFailure)
                return Result.Failure(emailResult.Error);

            var email = emailResult.Value;

            var passwordResult = PasswordPolicy.Validate(cmd.Password);

            if (passwordResult.IsFailure)
                return passwordResult;

            if (await accountRepository.ExistsByEmailAsync(email, cancellationToken))
                return Result.Failure(new Error
                {
                    Code = "email_existed",
                    Message = "Email already exists.",
                    Type = ErrorType.Conflict
                });

            var account = Account.Create(
                email: email,
                passwordHash: passwordHashProvider.Hash(cmd.Password),
                role: AccountRole.Employee,
                createdAt: utcNow);

            var createdUserResult = User.Create(
                accountId: account.Id,
                fullName: cmd.FullName,
                phoneNumber: cmd.PhoneNumber,
                createdAt: utcNow);

            if (createdUserResult.IsFailure)
                return Result.Failure(createdUserResult.Error);

            accountRepository.Add(account);
            userRepository.Add(createdUserResult.Value);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Employee account {AccountId} created.", account.Id);

            return Result.Success();
        }
    }
}
