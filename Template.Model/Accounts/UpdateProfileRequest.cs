using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record UpdateProfileRequest
{
    [Required, StringLength(250)]
    public required string Name { get; init; }
    [Required, StringLength(250)]
    public required string LastName { get; init; }
}
