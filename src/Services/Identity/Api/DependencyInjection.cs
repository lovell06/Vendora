using Microsoft.AspNetCore.OpenApi;
using Microsoft.IdentityModel.JsonWebTokens;
using Vendora.Services.Identity.Api.Constants;
using Vendora.Services.Identity.Api.ExceptionHandlers;

namespace Vendora.Services.Identity.Api;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiLayer(IConfiguration configuration)
        {
            services.AddJwtBearerAuthentication(configuration);
            services.AddApplicationAuthorization();

            services.AddVendoraProblemDetails();
            services.AddExceptionHandler<ConflictExceptionHandler>();
            services.AddExceptionHandler<UnhandledExceptionHandler>();

            services.AddOpenApi(options =>
            {
                options.CreateSchemaReferenceId = info => info.Type.DeclaringType is { } parent
                    ? parent.Name + info.Type.Name
                    : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
            });

            services.AddHealthChecks()
                .AddDbContextCheck<ApplicationDbContext>();

            return services;
        }

        internal IServiceCollection AddJwtBearerAuthentication(IConfiguration configuration)
        {
            services.Configure<RouteOptions>(options =>
            {
                options.LowercaseUrls = true;
            });

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
            {
                var jwtOptions = configuration
                    .GetSection(JwtOptions.SectionName)
                    .Get<JwtOptions>() ?? throw new InvalidOperationException("Jwt is not configured.");

                RSAParameters parameters;
                using (var rsa = RSA.Create())
                {
                    rsa.ImportFromPem(File.ReadAllText(jwtOptions.PrivateKeyPath));
                    parameters = rsa.ExportParameters(includePrivateParameters: false);
                }

                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,

                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,

                    ValidateLifetime = true,

                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new RsaSecurityKey(parameters),

                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],

                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role"
                };

                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = context =>
                    {
                        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<JwtBearerHandler>>();
                        logger.LogWarning(context.Exception, "JWT validation failed.");
                        return Task.CompletedTask;
                    }
                };
            });

            return services;
        }

        internal IServiceCollection AddApplicationAuthorization()
        {
            services.AddAuthorization(options =>
            {
                options.AddPolicy(AuthorizationPolicies.ManageAccounts, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireRole(RoleNames.Admin);
                });
            });
            return services;
        }
    }
}