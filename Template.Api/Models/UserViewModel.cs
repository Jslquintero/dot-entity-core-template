using Template.Model.Accounts;

namespace Template.Api.Models;

public sealed record LoginResponse(string Token, DateTime TokenExpirationDate, UserViewModel User);
