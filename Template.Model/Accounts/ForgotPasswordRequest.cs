using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record ForgotPasswordRequest
{
    [Required, EmailAddress, StringLength(256)]
    public required string Email { get; init; }
}
