using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Template.Data;
using Template.Model.Entities;
using Template.Services.Configuration;
using Template.Services.Interfaces;

namespace Template.Services.Accounts;

public sealed class IdentitySeeder(ApplicationDbContext context, UserManager<User> users,
    RoleManager<Role> roles, IOptions<SeedOptions> options, ILogger<IdentitySeeder> logger) : IIdentitySeeder
{
    public async Task SeedAsync()
    {
        var settings = options.Value;
        if (!settings.Enabled)
            return;
        if (!new EmailAddressAttribute().IsValid(settings.AdminEmail) || string.IsNullOrWhiteSpace(settings.AdminPassword))
            throw new InvalidOperationException("Seed requires a valid AdminEmail and AdminPassword.");
        await using var transaction = await context.Database.BeginTransactionAsync();
        // Serializes concurrent startup seeds and administrative changes across API instances.
        await AccountLocks.AcquireAsync(context);
        foreach (var name in SystemRoles.All)
            if (!await roles.RoleExistsAsync(name))
                AccountException.EnsureSuccess(await roles.CreateAsync(new Role { Name = name }));
        if (await users.FindByEmailAsync(settings.AdminEmail) is null)
        {
            var user = new User
            {
                UserName = settings.AdminEmail,
                Email = settings.AdminEmail,
                Name = settings.AdminName,
                LastName = settings.AdminLastName,
                EmailConfirmed = true
            };
            AccountException.EnsureSuccess(await users.CreateAsync(user, settings.AdminPassword));
            AccountException.EnsureSuccess(await users.AddToRoleAsync(user, SystemRoles.SysAdmin));
            logger.LogInformation("Initial administrator created.");
        }
        await transaction.CommitAsync();
    }
}
