using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record SetUserRolesRequest
{
    [Required, MinLength(1), MaxLength(20)]
    public required string[] Roles { get; init; }
}
