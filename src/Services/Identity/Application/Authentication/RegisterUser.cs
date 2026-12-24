namespace Vendora.Services.Identity.Application.Authentication;

public static class RegisterUser
{
    public sealed record Command(
        string Email,
        string Password,
        string FullName,
        string PhoneNumber) : ICommand;

    public class Handler(
        IAccountRepository accountRepository,
        IUserRepository userRepository,
        IIntegrationEventOutbox integrationEventOutbox,
        IUnitOfWork unitOfWork,
        IPasswordHashProvider passwordHashProvider,
        ILogger<Handler> logger,
        TimeProvider clock): ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command command, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var emailResult = EmailAddress.Create(command.Email);

            if (emailResult.IsFailure)
            {
                logger.LogWarning("Registration rejected: {code}.", emailResult.Error.Code);

                return Result.Failure(emailResult.Error);
            }

            var email = emailResult.Value;

            var passwordResult = PasswordPolicy.Validate(command.Password);

            if (passwordResult.IsFailure)
            {
                logger.LogWarning("Registration rejected: {code}.", passwordResult.Error.Code);

                return passwordResult;
            }

            if (string.IsNullOrWhiteSpace(command.FullName))
            {
                logger.LogWarning("Registration rejected because full name empty.");

                return Result.Failure(new Error
                {
                    Code = "full_name_empty",
                    Message = "Full name required.",
                    Type = ErrorType.Validation
                });
            }

            if (string.IsNullOrWhiteSpace(command.PhoneNumber))
            {
                logger.LogWarning("Registration rejected because phone number empty.");

                return Result.Failure(new Error
                {
                    Code = "phone_number_empty",
                    Message = "Phone number required.",
                    Type = ErrorType.Validation
                });
            }

            if (await accountRepository.ExistsByEmailAsync(email, cancellationToken))
            {
                logger.LogWarning("Registration rejected because email already exists.");

                return Result.Failure(new Error
                {
                    Code = "email_existed",
                    Message = "Email already exists.",
                    Type = ErrorType.Conflict
                });
            }

            var passwordHash = passwordHashProvider.Hash(command.Password);

            var account = Account.Create(
                email: email,
                passwordHash: passwordHash,
                role: AccountRole.Customer,
                createdAt: utcNow);

            var createdUserResult = User.Create(
                accountId: account.Id,
                fullName: command.FullName,
                phoneNumber: command.PhoneNumber,
                createdAt: utcNow);

            if (createdUserResult.IsFailure)
            {
                return Result.Failure(createdUserResult.Error);
            }

            // The account, the profile and the event are saved together or not at all.
            accountRepository.Add(account);
            userRepository.Add(createdUserResult.Value);

            integrationEventOutbox.Add(new UserRegisteredEvent(
                Id: Guid.CreateVersion7(),
                OccurredAt: utcNow,
                UserId: account.Id,
                UserEmail: account.Email.Value), utcNow);

            var affectedRows = await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("{affectedRows} rows affected.", affectedRows);

            return Result.Success();
        }
    }
}
