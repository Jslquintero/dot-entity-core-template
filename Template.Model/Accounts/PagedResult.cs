using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
