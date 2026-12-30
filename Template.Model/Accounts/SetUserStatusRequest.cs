using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record SetUserStatusRequest([property: Required] bool? IsActive);
