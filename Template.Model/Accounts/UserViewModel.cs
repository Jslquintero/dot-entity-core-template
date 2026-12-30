namespace Template.Model.Accounts;

public sealed record UserViewModel(string Id, string Email, string Name, string LastName,
    IList<string> Roles, bool IsActive = true, bool EmailConfirmed = false);
