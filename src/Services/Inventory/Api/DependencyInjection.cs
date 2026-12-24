using Microsoft.AspNetCore.OpenApi;
using Vendora.Services.Inventory.Api.ExceptionHandlers;

namespace Vendora.Services.Inventory.Api;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiLayer(IConfiguration configuration)
        {
            services
                .AddHealthChecks()
                .AddDbContextCheck<ApplicationDbContext>();
            
            return services
                .AddJwtBearerAuthentication(configuration)
                .AddApplicationAuthorization()
                .AddOpenApi(options =>
                {
                    options.CreateSchemaReferenceId = info => info.Type.DeclaringType is { } parent
                        ? parent.Name + info.Type.Name
                        : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
                })
                .AddVendoraProblemDetails()
                .AddAuthorizationLogging()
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
                var issuer = configuration.GetValue<string>("Jwt:Issuer")
                             ?? throw new InvalidOperationException("Missing Jwt:Issuer Configuration.");

                var audience = configuration.GetValue<string>("Jwt:Audience")
                               ?? throw new InvalidOperationException("Missing Jwt:Audience Configuration.");

                var publicKeyPath = configuration.GetValue<string>("Jwt:PublicKeyPath")
                                    ?? throw new InvalidOperationException("Missing Jwt:PublicKeyPath Configuration.");

                RSAParameters parameters;
                using (var rsa = RSA.Create())
                {
                    rsa.ImportFromPem(File.ReadAllText(publicKeyPath));
                    parameters = rsa.ExportParameters(includePrivateParameters: false);
                }

                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters()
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
                    RoleClaimType = "role",
                };
            });
        
            return services;
        }

        private IServiceCollection AddApplicationAuthorization()
        {
            services.AddAuthorization(options =>
            {
                options.AddPolicy(AuthorizationPolicies.ManageStock, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireRole(RoleNames.Admin);
                });
            });

            return services;
        }
    }
}