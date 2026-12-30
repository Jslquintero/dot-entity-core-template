using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Template.Data;
using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Accounts;
using Template.Services.Interfaces;

namespace Template.Services;

public class RoleServices(ApplicationDbContext context, RoleManager<Role> roles, UserManager<User> users,
    ILogger<RoleServices> logger) : Repository<Role>(context), IRoleServices
{
    public async Task<IReadOnlyList<RoleViewModel>> ListRolesAsync(CancellationToken cancellationToken = default) =>
        await TableNoTracking.OrderBy(role => role.Name)
            .Select(role => new RoleViewModel(role.Id, role.Name!)).ToListAsync(cancellationToken);

    public async Task<RoleViewModel> GetRoleAsync(string id, CancellationToken cancellationToken = default) =>
        Map(await FindRoleAsync(id));

    public async Task<RoleViewModel> CreateRoleAsync(RoleRequest request, CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(request.Name);
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        await AccountLocks.AcquireAsync(Context);
        if (await roles.RoleExistsAsync(name))
            throw new AccountException(AccountError.Conflict, "Ya existe un rol con ese nombre.");
        var role = new Role { Name = name };
        AccountException.EnsureSuccess(await roles.CreateAsync(role));
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Created role {RoleId} with name {RoleName}.", role.Id, role.Name);
        return Map(role);
    }

    public async Task<RoleViewModel> UpdateRoleAsync(string id, RoleRequest request, CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(request.Name);
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        await AccountLocks.AcquireAsync(Context);
        var role = await FindRoleAsync(id);
        if (SystemRoles.IsSystem(role.Name))
            throw new AccountException(AccountError.Conflict, "Los roles base no se pueden renombrar.");
        var existing = await roles.FindByNameAsync(name);
        if (existing is not null && existing.Id != role.Id)
            throw new AccountException(AccountError.Conflict, "Ya existe un rol con ese nombre.");
        var oldName = role.Name;
        role.Name = name;
        AccountException.EnsureSuccess(await roles.UpdateAsync(role));
        if (!string.Equals(oldName, role.Name, StringComparison.Ordinal))
        {
            var memberIds = await Context.UserRoles.Where(membership => membership.RoleId == role.Id)
                .Select(membership => membership.UserId).Distinct().ToListAsync(cancellationToken);
            foreach (var memberId in memberIds)
            {
                var member = await users.FindByIdAsync(memberId);
                if (member is not null)
                    AccountException.EnsureSuccess(await users.UpdateSecurityStampAsync(member));
            }
        }
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Updated role {RoleId} to name {RoleName}.", role.Id, role.Name);
        return Map(role);
    }

    public async Task DeleteRoleAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        await AccountLocks.AcquireAsync(Context);
        var role = await FindRoleAsync(id);
        if (SystemRoles.IsSystem(role.Name))
            throw new AccountException(AccountError.Conflict, "Los roles base no se pueden eliminar.");
        if (await Context.UserRoles.AnyAsync(membership => membership.RoleId == role.Id, cancellationToken))
            throw new AccountException(AccountError.Conflict, "No se puede eliminar un rol con usuarios asignados.");
        AccountException.EnsureSuccess(await roles.DeleteAsync(role));
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Deleted role {RoleId}.", id);
    }

    private async Task<Role> FindRoleAsync(string id) =>
        await roles.FindByIdAsync(id)
        ?? throw new AccountException(AccountError.NotFound, "Rol no encontrado.");

    private static string NormalizeName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 2 or > 64)
            throw new AccountException(AccountError.Validation, "El nombre del rol debe tener entre 2 y 64 caracteres.");
        return trimmed;
    }

    private static RoleViewModel Map(Role role) => new(role.Id, role.Name ?? string.Empty);
}
