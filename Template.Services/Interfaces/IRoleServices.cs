using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;

namespace Template.Services.Interfaces;

public interface IRoleServices : IRepository<Role>
{
    Task<IReadOnlyList<RoleViewModel>> ListRolesAsync(CancellationToken cancellationToken = default);
}
