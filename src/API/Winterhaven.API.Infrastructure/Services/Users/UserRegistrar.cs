using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Core.Application.Services.Users;
using Winterhaven.API.Core.Domain.Entities.Players;
using Winterhaven.API.Core.Domain.Entities.Users;
using Winterhaven.Common.Exceptions;

namespace Winterhaven.API.Infrastructure.Services.Users;

internal sealed class UserRegistrar : IUserRegistrar
{
    private readonly ILogger<UserRegistrar> logger;

    private readonly UserManager<IdentityUser<Guid>> userManager;

    private readonly IRoomRegistry roomRegistry;

    public UserRegistrar(
        ILogger<UserRegistrar> logger,
        UserManager<IdentityUser<Guid>> userManager,
        IRoomRegistry roomRegistry)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        this.userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        this.roomRegistry = roomRegistry ?? throw new ArgumentNullException(nameof(roomRegistry));
    }

    public async Task<UserAccount> RegisterUserAsync(string emailAddress, string username, string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(emailAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        this.logger.LogInformation("Attempting to register user with username: '{Username}'", username);

        var identityUser = new IdentityUser<Guid>
        {
            UserName = username,
            Email = emailAddress,
        };

        var result = await this.userManager.CreateAsync(identityUser, password).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(x => x.Code)
                .ToDictionary(
                    x => x.Key,
                    x => x.Where(e => !string.IsNullOrWhiteSpace(e.Description))
                          .Select(e => e.Description)
                          .ToArray()
                );

            string message = string.Join("; ", errors.Select(kvp => $"{kvp.Key}: {string.Join(", ", kvp.Value)}"));
            this.logger.LogInformation("Failed to register user with username: '{Username}'. Errors: {Error}", username, message ?? "Unknown error");

            throw new ValidationException(errors);
        }

        var userAccount = new UserAccount()
        {
            Id = identityUser.Id,
            Username = identityUser.NormalizedUserName!,
            EmailAddress = identityUser.NormalizedEmail!.ToUpperInvariant(),

            // TODO: We should look into creating a IPlayerFactory to handle the creation of Player entities, as this is not the responsibility of the UserRegistrar.
            //       This would make the code more maintainable and testable, as well as adhere to SRP. Once the user account has been created,
            //       we can use the player factory outside of this class to create the player entity and associate it with the user account.
            //       This seems like a better approach than having the UserRegistrar be responsible for creating the player entity.
            Player = new Player()
            {
                Id = identityUser.Id,
                Name = identityUser.UserName!,
                RoomId = this.roomRegistry.DefaultRoomDefinition.Id
            },
        };

        this.logger.LogInformation("Successfully registered user with username: '{Username}'", username);

        return userAccount;
    }
}
