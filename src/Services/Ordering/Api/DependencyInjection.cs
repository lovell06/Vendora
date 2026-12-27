using Microsoft.AspNetCore.OpenApi;
using Vendora.Services.Ordering.Api.Constants;
using Vendora.Services.Ordering.Api.ExceptionHandlers;
using Vendora.Services.Ordering.Infrastructure.Shipping;

namespace Vendora.Services.Ordering.Api;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiLayer(IConfiguration configuration)
        {
            return services
                .AddJwtBearerAuthentication(configuration)
                .AddApplicationAuthorization()
                .RequireShippingFees()
                .AddVendoraProblemDetails()
                .AddAuthorizationLogging()
                .AddOpenApi(options =>
                {
                    options.CreateSchemaReferenceId = info => info.Type.DeclaringType is { } parent
                        ? parent.Name + info.Type.Name
                        : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
                })
                .AddExceptionHandler<ConflictExceptionHandler>()
                .AddExceptionHandler<UnhandledExceptionHandler>();
        }
        
        private IServiceCollection AddJwtBearerAuthentication(IConfiguration configuration)
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
            {
                var issuer = configuration["Jwt:Issuer"]
                             ?? throw new InvalidOperationException("Missing Jwt:Issuer Configuration.");

                var audience = configuration["Jwt:Audience"]
                               ?? throw new InvalidOperationException("Missing Jwt:Audience Configuration.");

                var publicKeyPath = configuration["Jwt:PublicKeyPath"]
                                    ?? throw new InvalidOperationException("Missing Jwt:PublicKeyPath Configuration.");
                RSAParameters parameters;

                using (var rsa = RSA.Create())
                {
                    rsa.ImportFromPem(File.ReadAllText(publicKeyPath));
                    parameters = rsa.ExportParameters(includePrivateParameters: false);
                }

                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,

                    ValidateAudience = true,
                    ValidAudience = audience,

                    ValidateLifetime = true,

                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new RsaSecurityKey(parameters),

                    ValidAlgorithms = [ SecurityAlgorithms.RsaSha256 ],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role"
                };
            });
            return services;
        }

        private IServiceCollection AddApplicationAuthorization()
        {
            services.AddAuthorization(options =>
            {
                options.AddPolicy(AuthorizationPolicies.ManageOrderLifecycle, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireRole(RoleNames.Admin, RoleNames.Employee);
                });

                options.AddPolicy(AuthorizationPolicies.Customer, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireRole(RoleNames.Customer);
                });
            });
            return services;
        }

        // Only here and not for the Worker, which shares the infrastructure but never prices an order.
        private IServiceCollection RequireShippingFees()
        {
            services.AddOptions<ShippingOptions>().ValidateOnStart();

            return services;
        }
    }
}