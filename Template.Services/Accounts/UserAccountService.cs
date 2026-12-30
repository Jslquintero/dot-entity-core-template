using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Template.Data;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Interfaces;

namespace Template.Services.Accounts;

public sealed class UserAccountService(ApplicationDbContext context, UserManager<User> users,
    RoleManager<Role> roles, ILogger<UserAccountService> logger) : IUserAccountService
{
    public async Task<PagedResult<UserViewModel>> ListAsync(UserQuery query, CancellationToken cancellationToken = default)
    {
        var source = context.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToUpperInvariant();
            source = source.Where(user => (user.NormalizedEmail != null && user.NormalizedEmail.Contains(search)) ||
                user.Name.ToUpper().Contains(search) || user.LastName.ToUpper().Contains(search));
        }
        var total = await source.CountAsync(cancellationToken);
        var page = await source.OrderBy(user => user.Id).Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize).ToListAsync(cancellationToken);
        var ids = page.Select(user => user.Id).ToArray();
        var memberships = await (from membership in context.UserRoles.AsNoTracking()
                                 join role in context.Roles.AsNoTracking() on membership.RoleId equals role.Id
                                 where ids.Contains(membership.UserId)
                                 select new { membership.UserId, role.Name }).ToListAsync(cancellationToken);
        var result = page.Select(user => new UserViewModel(user.Id, user.Email ?? "", user.Name, user.LastName,
            memberships.Where(role => role.UserId == user.Id).Select(role => role.Name!).Order().ToList(),
            user.IsActive, user.EmailConfirmed)).ToList();
        return new(result, total, query.Page, query.PageSize);
    }

    public async Task<IReadOnlyList<UserSelectViewModel>> ListSelectAsync(CancellationToken cancellationToken = default) =>
        await context.Users.AsNoTracking().OrderBy(user => user.Name).ThenBy(user => user.LastName)
            .Select(user => new UserSelectViewModel(user.Id, user.Email ?? "", user.Name, user.LastName))
            .ToListAsync(cancellationToken);

    public async Task<UserViewModel> GetAsync(string id) => await MapAsync(await FindAsync(id));

    public async Task<UserViewModel> CreateAsync(CreateUserRequest request)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await AccountLocks.AcquireAsync(context);
        var newRoles = request.Roles is { Length: > 0 }
            ? await ResolveRolesAsync(request.Roles)
            : [SystemRoles.User];
        var user = new User { UserName = request.Email, Email = request.Email, Name = request.Name, LastName = request.LastName };
        AccountException.EnsureSuccess(await users.CreateAsync(user, request.Password));
        AccountException.EnsureSuccess(await users.AddToRolesAsync(user, newRoles));
        await transaction.CommitAsync();
        logger.LogInformation("Created user {UserId}.", user.Id);
        return await MapAsync(user);
    }

    public async Task<UserViewModel> UpdateProfileAsync(string id, UpdateProfileRequest request)
    {
        var user = await FindAsync(id);
        user.Name = request.Name;
        user.LastName = request.LastName;
        AccountException.EnsureSuccess(await users.UpdateAsync(user));
        return await MapAsync(user);
    }

    public async Task SetRolesAsync(string id, string[] requestedRoles)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await AccountLocks.AcquireAsync(context);
        var user = await FindAsync(id);
        var newRoles = await ResolveRolesAsync(requestedRoles);
        var oldRoles = await users.GetRolesAsync(user);
        if (!newRoles.Contains(SystemRoles.SysAdmin))
            await EnsureAdministratorRemainsAsync(user);
        AccountException.EnsureSuccess(await users.RemoveFromRolesAsync(user, oldRoles.Except(newRoles)));
        AccountException.EnsureSuccess(await users.AddToRolesAsync(user, newRoles.Except(oldRoles)));
        AccountException.EnsureSuccess(await users.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync();
        logger.LogInformation("Changed roles and revoked sessions for user {UserId}.", id);
    }

    public async Task SetActiveAsync(string id, bool isActive)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await AccountLocks.AcquireAsync(context);
        var user = await FindAsync(id);
        if (!isActive)
            await EnsureAdministratorRemainsAsync(user);
        user.IsActive = isActive;
        AccountException.EnsureSuccess(await users.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync();
        logger.LogInformation("Set active status to {IsActive} and revoked sessions for user {UserId}.", isActive, id);
    }

    public async Task DeleteAsync(string id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await AccountLocks.AcquireAsync(context);
        var user = await FindAsync(id);
        await EnsureAdministratorRemainsAsync(user);
        try
        {
            AccountException.EnsureSuccess(await users.DeleteAsync(user));
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            throw new AccountException(AccountError.Conflict,
                "No se puede eliminar el usuario porque tiene registros relacionados.");
        }
        logger.LogInformation("Deleted user {UserId}.", id);
    }

    public async Task UnlockAsync(string id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var user = await FindAsync(id);
        AccountException.EnsureSuccess(await users.SetLockoutEndDateAsync(user, null));
        AccountException.EnsureSuccess(await users.ResetAccessFailedCountAsync(user));
        await transaction.CommitAsync();
        logger.LogInformation("Cleared password lockout for user {UserId}.", id);
    }

    private async Task EnsureAdministratorRemainsAsync(User user)
    {
        if (!user.IsActive || !await users.IsInRoleAsync(user, SystemRoles.SysAdmin))
            return;
        var otherExists = await (from membership in context.UserRoles
                                 join role in context.Roles on membership.RoleId equals role.Id
                                 join other in context.Users on membership.UserId equals other.Id
                                 where role.Name == SystemRoles.SysAdmin && other.IsActive && other.Id != user.Id
                                 select other.Id).AnyAsync();
        if (!otherExists)
            throw new AccountException(AccountError.Conflict, "No se puede eliminar, desactivar o quitar el rol al último SysAdmin activo.");
    }

    private async Task<List<string>> ResolveRolesAsync(IEnumerable<string> requestedRoles)
    {
        var newRoles = new List<string>();
        foreach (var name in requestedRoles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var role = string.IsNullOrWhiteSpace(name) ? null : await roles.FindByNameAsync(name.Trim());
            if (role?.Name is null)
                throw new AccountException(AccountError.Validation, "Uno de los roles solicitados no existe.");
            newRoles.Add(role.Name);
        }
        return newRoles;
    }

    private async Task<User> FindAsync(string id) => await users.FindByIdAsync(id)
        ?? throw new AccountException(AccountError.NotFound, "Usuario no encontrado.");

    private async Task<UserViewModel> MapAsync(User user) => new(user.Id, user.Email ?? "", user.Name,
        user.LastName, await users.GetRolesAsync(user), user.IsActive, user.EmailConfirmed);
}
