using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record ChangePasswordRequest
{
    [Required, StringLength(128)]
    public required string CurrentPassword { get; init; }
    [Required, StringLength(128, MinimumLength = 12)]
    public required string NewPassword { get; init; }
    [Required, Compare(nameof(NewPassword))]
    public required string ConfirmPassword { get; init; }
}
