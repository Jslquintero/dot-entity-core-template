using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record RoleRequest
{
    [Required, StringLength(64, MinimumLength = 2)]
    public required string Name { get; init; }
}
