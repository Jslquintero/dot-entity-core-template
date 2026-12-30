namespace Template.Services.Configuration;

public sealed class SeedOptions
{
    public bool Enabled { get; set; }
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
    public string AdminName { get; set; } = "System";
    public string AdminLastName { get; set; } = "Administrator";
}
