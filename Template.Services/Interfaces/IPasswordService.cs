using Template.Model.Accounts;

namespace Template.Services.Interfaces;

public interface IPasswordService
{
    Task RequestResetAsync(string email, CancellationToken cancellationToken = default);
    Task ResetAsync(ResetPasswordRequest request);
    Task ChangeAsync(string userId, ChangePasswordRequest request);
}
