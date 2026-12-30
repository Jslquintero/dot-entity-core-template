using Template.Data.Repository;
using Template.Model.Accounts;
using Template.Model.Entities;

namespace Template.Services.Interfaces;

public interface IRoleServices : IRepository<Role>
{
    Task<IReadOnlyList<RoleViewModel>> ListRolesAsync(CancellationToken cancellationToken = default);
    Task<RoleViewModel> GetRoleAsync(string id, CancellationToken cancellationToken = default);
    Task<RoleViewModel> CreateRoleAsync(RoleRequest request, CancellationToken cancellationToken = default);
    Task<RoleViewModel> UpdateRoleAsync(string id, RoleRequest request, CancellationToken cancellationToken = default);
    Task DeleteRoleAsync(string id, CancellationToken cancellationToken = default);
}
