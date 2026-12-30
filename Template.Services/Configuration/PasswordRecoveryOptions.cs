using System.ComponentModel.DataAnnotations;

namespace Template.Services.Configuration;

public sealed class PasswordRecoveryOptions
{
    public bool Enabled { get; set; }
    public string ResetUrl { get; set; } = string.Empty;
    [Range(5, 120)]
    public int TokenLifetimeMinutes { get; set; } = 30;
}
