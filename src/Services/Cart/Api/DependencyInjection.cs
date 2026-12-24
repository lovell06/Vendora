using Microsoft.AspNetCore.OpenApi;
using Vendora.Services.Cart.Api.ExceptionHandlers;

namespace Vendora.Services.Cart.Api;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiLayer(IConfiguration configuration)
        {
            services.AddJwtBearerAuthentication(configuration)
                .AddApplicationAuthorization();
            
            services.AddVendoraProblemDetails();
            services.AddAuthorizationLogging();
            services.AddExceptionHandler<ConflictExceptionHandler>();
            services.AddExceptionHandler<UnhandledExceptionHandler>();
            services.AddHealthChecks()
                .AddDbContextCheck<ApplicationDbContext>();

            services.AddOpenApi(options =>
            {
                options.CreateSchemaReferenceId = info => info.Type.DeclaringType is { } parent
                    ? parent.Name + info.Type.Name
                    : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
            });

            return services;
        }

        internal IServiceCollection AddJwtBearerAuthentication(IConfiguration configuration)
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                })
                .AddJwtBearer(options =>
                {
                    var issuer = configuration["Jwt:Issuer"]
                                 ?? throw new InvalidOperationException("Missing Jwt:Issuer configuration.");

                    var audience = configuration["Jwt:Audience"]
                                   ?? throw new InvalidOperationException("Missing Jwt:Audience configuration.");

                    var publicKeyPath = configuration["Jwt:PublicKeyPath"]
                                        ?? throw new InvalidOperationException("Missing Jwt:PublicKeyPath configuration.");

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

        internal IServiceCollection AddApplicationAuthorization()
        {
            return services.AddAuthorization(options =>
            {
                options.AddPolicy(AuthorizationPolicies.Customer, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireRole(RoleNames.Customer);
                });
            });
        }
    }
}