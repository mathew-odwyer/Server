using System;
using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Winterhaven.API.Core.Application.Behaviours;
using Winterhaven.API.Core.Application.Contexts.Users;
using Winterhaven.API.Core.Application.Requests.Users.LoginUser;
using Winterhaven.API.Core.Application.Requests.Users.RegisterUser;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Core.Application.Services.Security;
using Winterhaven.API.Core.Application.Services.Users;
using Winterhaven.API.Core.Application.Work;
using Winterhaven.API.Core.Application.Work.Players;
using Winterhaven.API.Core.Application.Work.Users;
using Winterhaven.API.Infrastructure.Contexts;
using Winterhaven.API.Infrastructure.Interceptors;
using Winterhaven.API.Infrastructure.Options.Rooms;
using Winterhaven.API.Infrastructure.Options.Security;
using Winterhaven.API.Infrastructure.Services.Rooms;
using Winterhaven.API.Infrastructure.Services.Security;
using Winterhaven.API.Infrastructure.Services.Users;
using Winterhaven.API.Infrastructure.Work;
using Winterhaven.API.Infrastructure.Work.Players;
using Winterhaven.API.Infrastructure.Work.Users;
using Winterhaven.Common.Extensions;

namespace Winterhaven.API.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<AuditableEntitySaveChangesInterceptor>();

        string connectionStringName = configuration["DatabaseOptions:ConnectionStringName"]
            ?? throw new InvalidOperationException("DatabaseOptions:ConnectionStringName is not configured.");

        string connectionString = configuration.GetConnectionString(connectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{connectionStringName}' is not configured.");

        var builder = new SqlConnectionStringBuilder(connectionString);
        
        if (!builder.IntegratedSecurity && !string.IsNullOrWhiteSpace(configuration["MSSQL_SA_PASSWORD"]))
        {
            builder.Password = configuration["MSSQL_SA_PASSWORD"];
        }

        services.AddDbContext<DbContext, DatabaseContext>((provider, options) =>
        {
            options.UseSqlServer(builder.ConnectionString, o => o.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorNumbersToAdd: null));

            options.UseLazyLoadingProxies()
                .AddInterceptors(provider.GetRequiredService<AuditableEntitySaveChangesInterceptor>());
        }, ServiceLifetime.Scoped);

        services
            .AddIdentityCore<IdentityUser<Guid>>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<DatabaseContext>()
            .AddSignInManager<SignInManager<IdentityUser<Guid>>>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<UserAccountIdentityErrorDescriber>();

        services.Configure<IdentityOptions>(x =>
        {
            x.User.RequireUniqueEmail = true;
            x.SignIn.RequireConfirmedEmail = false;
        });

        services.AddSingleton<IFileSystem, FileSystem>();

        services.AddValidatorsFromAssemblyContaining<LoginUserRequestValidator>();

        services
            .AddMediatR(x => x
            .AddBehavior(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehahviour<,>))
            .AddBehavior(typeof(IPipelineBehavior<,>), typeof(PerformanceBehaviour<,>))
            .AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>))
            .RegisterServicesFromAssemblyContaining<RegisterUserRequestHandler>());

        services.AddValidatedOptions<JwtOptions>(configuration);
        services.AddValidatedOptions<RoomStorageOptions>(configuration);

        services.AddScoped<IUnitOfWorkFactory, UnitOfWorkFactory>();

        services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        services.AddScoped<IUserSessionTokenRepository, UserSessionTokenRepository>();
        services.AddScoped<IActorRepository, ActorRepository>();
        services.AddScoped<IPlayerRepository, PlayerRepository>();

        services.AddScoped<IUserRegistrar, UserRegistrar>();
        services.AddScoped<IUserAuthenticator, UserAuthenticator>();
        services.AddScoped<IActorContext, ActorContext>();

        services.AddScoped<ISecureTokenFactory, SecureTokenFactory>();
        services.AddScoped<ISecureTokenHasher, SecureTokenHasher>();

        services.AddSingleton<IRoomRegistry, RoomRegistry>();
        services.AddSingleton<IRoomMapReader, RoomMapReader>();

        // Startup services.
        // These services are required to ensure that all resources are loaded and available before the application starts accepting requests.
        services.AddHostedService<RoomRegistryStartupService>();

        return services;
    }
}
