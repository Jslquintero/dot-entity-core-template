using Microsoft.EntityFrameworkCore;
using Template.Data;
using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Interfaces;

namespace Template.Services;

public class RoleServices(ApplicationDbContext context) : Repository<Role>(context), IRoleServices
{
    public async Task<IReadOnlyList<RoleViewModel>> ListRolesAsync(CancellationToken cancellationToken = default) =>
        await TableNoTracking.OrderBy(role => role.Name)
            .Select(role => new RoleViewModel(role.Id, role.Name!)).ToListAsync(cancellationToken);
}
