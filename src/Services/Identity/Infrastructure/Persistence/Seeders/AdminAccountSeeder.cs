namespace Vendora.Services.Identity.Infrastructure.Persistence.Seeders;

public static class AdminAccountSeeder
{
    public static void Seed(DbContext context, IServiceProvider provider, IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("AdminSeedingEnable"))
            return;

        var email = GetEmail(configuration);

        var existingAccount = context.Set<Account>()
            .AsNoTracking()
            .SingleOrDefault(account => account.Email == email);

        if (AdminExists(existingAccount, provider))
            return;

        AddAdmin(context, provider, configuration, email);

        context.SaveChanges();
    }

    public static async Task SeedAsync(DbContext context, IServiceProvider provider, IConfiguration configuration, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("AdminSeedingEnable"))
            return;

        var email = GetEmail(configuration);

        var existingAccount = await context.Set<Account>()
            .AsNoTracking()
            .SingleOrDefaultAsync(account => account.Email == email, cancellationToken);

        if (AdminExists(existingAccount, provider))
            return;

        AddAdmin(context, provider, configuration, email);

        await context.SaveChangesAsync(cancellationToken);
    }

    private static EmailAddress GetEmail(IConfiguration configuration)
    {
        var emailResult = EmailAddress.Create(GetRequiredValue(configuration, "Email"));

        return emailResult.IsSuccess
            ? emailResult.Value
            : throw new InvalidOperationException($"AdminAccount:Email is invalid: {emailResult.Error.Code}");
    }

    private static bool AdminExists(Account? existingAccount, IServiceProvider provider)
    {
        if (existingAccount is null)
            return false;

        if (existingAccount.Role is not AccountRole.Admin)
            throw new InvalidOperationException("AdminAccount:Email belongs to a non-admin account.");

        provider.GetRequiredService<ILogger<ApplicationDbContext>>()
            .LogWarning("This admin account existed.");

        return true;
    }

    private static void AddAdmin(DbContext context, IServiceProvider provider, IConfiguration configuration, EmailAddress email)
    {
        var utcNow = provider.GetRequiredService<TimeProvider>().GetUtcNow();
        var password = GetRequiredValue(configuration, "Password");

        var account = Account.Create(
            email: email,
            passwordHash: provider.GetRequiredService<IPasswordHashProvider>().Hash(password),
            role: AccountRole.Admin,
            createdAt: utcNow);

        var createdUserResult = User.Create(
            accountId: account.Id,
            fullName: GetRequiredValue(configuration, "FullName"),
            phoneNumber: GetRequiredValue(configuration, "PhoneNumber"),
            createdAt: utcNow);

        if (createdUserResult.IsFailure)
            throw new InvalidOperationException($"Admin seeding failed: {createdUserResult.Error.Code}");

        context.Set<Account>().Add(account);
        context.Set<User>().Add(createdUserResult.Value);
    }

    private static string GetRequiredValue(IConfiguration configuration, string key)
    {
        return configuration.GetRequiredSection("AdminAccount")[key]
               ?? throw new InvalidOperationException($"Missing AdminAccount:{key}");
    }
}
