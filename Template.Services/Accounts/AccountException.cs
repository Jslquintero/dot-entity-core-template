using Microsoft.AspNetCore.Identity;

namespace Template.Services.Accounts;

public enum AccountError { Validation, NotFound, Conflict }

public sealed class AccountException(AccountError error, string message) : Exception(message)
{
    public AccountError Error { get; } = error;

    public static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new AccountException(AccountError.Validation,
                string.Join("; ", result.Errors.Select(error => error.Description)));
    }
}
