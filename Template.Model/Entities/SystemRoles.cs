namespace Template.Model.Entities;

public static class SystemRoles
{
    public const string SysAdmin = "SysAdmin";
    public const string Admin = "Admin";
    public const string User = "User";

    public static IReadOnlyList<string> All { get; } = [SysAdmin, Admin, User];

    public static bool IsSystem(string? name) =>
        name is not null && All.Contains(name, StringComparer.OrdinalIgnoreCase);
}
