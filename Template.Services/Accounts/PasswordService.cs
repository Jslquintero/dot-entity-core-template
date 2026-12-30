using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Template.Data;
using Template.Model.Accounts;
using Template.Model.Entities;
using Template.Services.Configuration;
using Template.Services.Interfaces;

namespace Template.Services.Accounts;

public sealed class PasswordService(ApplicationDbContext context, UserManager<User> users,
    IDataProtectionProvider protection, IOptions<PasswordRecoveryOptions> options,
    ILogger<PasswordService> logger) : IPasswordService
{
    public const string DeliveryProtectionPurpose = "Template.PasswordResetDelivery.v1";

    public async Task RequestResetAsync(string email, CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled)
            throw new AccountException(AccountError.Conflict, "La recuperación de contraseña no está configurada.");
        // Enqueue even for unknown accounts: no account lookup or SMTP call in the public request.
        context.PasswordResetDeliveries.Add(new PasswordResetDelivery
        {
            ProtectedEmail = protection.CreateProtector(DeliveryProtectionPurpose).Protect(email)
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetAsync(ResetPasswordRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive || !options.Value.Enabled)
            throw InvalidToken();
        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token)); }
        catch (FormatException) { throw InvalidToken(); }
        // All token/account/password failures use the same public response.
        var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
            throw InvalidToken();
        logger.LogInformation("Password reset and sessions revoked for user {UserId}.", user.Id);
    }

    public async Task ChangeAsync(string userId, ChangePasswordRequest request)
    {
        var user = await users.FindByIdAsync(userId)
            ?? throw new AccountException(AccountError.NotFound, "Usuario no encontrado.");
        // Count incorrect current passwords as failed attempts as well.
        if (await users.IsLockedOutAsync(user))
            throw new AccountException(AccountError.Validation, "No se pudo cambiar la contraseña.");
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == "PasswordMismatch"))
                AccountException.EnsureSuccess(await users.AccessFailedAsync(user));
            throw new AccountException(AccountError.Validation, "No se pudo cambiar la contraseña. Comprueba la contraseña actual y los requisitos de la nueva.");
        }
        logger.LogInformation("Password changed and sessions revoked for user {UserId}.", userId);
    }

    private static AccountException InvalidToken() => new(AccountError.Validation,
        "No se pudo restablecer la contraseña. Comprueba el enlace y los requisitos de la contraseña.");
}
