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
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider clock,
        IPasswordHashProvider passwordHashProvider) : ICommandHandler<Command>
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

            if (await userRepository.ExistsByEmailAsync(email.Value, cancellationToken))
                return Result.Failure(new Error
                {
                    Code = "email_existed",
                    Message = "Email already exists.",
                    Type = ErrorType.Conflict
                });

            var createEmployeeResult = User.CreateEmployee(
                email: email.Value,
                passwordHash: passwordHashProvider.Hash(cmd.Password),
                fullName: cmd.FullName,
                phoneNumber: cmd.PhoneNumber,
                createdAt: utcNow);

            if (createEmployeeResult.IsFailure)
                return Result.Failure(createEmployeeResult.Error);

            userRepository.Add(createEmployeeResult.Value);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
