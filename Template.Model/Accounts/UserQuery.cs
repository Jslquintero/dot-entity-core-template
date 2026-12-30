using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record UserQuery
{
    [Range(1, 1000000)]
    public int Page { get; init; } = 1;
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
    [StringLength(250)]
    public string? Search { get; init; }
}
