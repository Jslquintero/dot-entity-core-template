using Template.Model.Accounts;

namespace Template.Services.Interfaces;

public interface IUserAccountService
{
    Task<PagedResult<UserViewModel>> ListAsync(UserQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserSelectViewModel>> ListSelectAsync(CancellationToken cancellationToken = default);
    Task<UserViewModel> GetAsync(string id);
    Task<UserViewModel> CreateAsync(CreateUserRequest request);
    Task<UserViewModel> UpdateProfileAsync(string id, UpdateProfileRequest request);
    Task SetRolesAsync(string id, string[] roles);
    Task SetActiveAsync(string id, bool isActive);
    Task DeleteAsync(string id);
    Task UnlockAsync(string id);
}
