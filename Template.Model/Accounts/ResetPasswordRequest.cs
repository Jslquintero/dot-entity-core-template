using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record ResetPasswordRequest
{
    [Required, EmailAddress, StringLength(256)]
    public required string Email { get; init; }
    [Required, StringLength(4096)]
    public required string Token { get; init; }
    [Required, StringLength(128, MinimumLength = 12)]
    public required string NewPassword { get; init; }
    [Required, Compare(nameof(NewPassword))]
    public required string ConfirmPassword { get; init; }
}
