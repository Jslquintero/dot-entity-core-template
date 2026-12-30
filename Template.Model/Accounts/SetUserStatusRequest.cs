using System.ComponentModel.DataAnnotations;

namespace Template.Model.Accounts;

public sealed record SetUserStatusRequest([Required] bool? IsActive);
