using System.ComponentModel.DataAnnotations;

namespace Template.Services.Configuration;

public sealed class EmailOptions
{
    [Required, EmailAddress]
    public string FromAddress { get; set; } = "no-reply@example.test";
    public string FromName { get; set; } = "Template";
    [Required]
    public string Host { get; set; } = "localhost";
    [Range(1, 65535)]
    public int Port { get; set; } = 587;
    // StartTls and SslOnConnect require TLS; None is accepted only for development.
    public string Security { get; set; } = "StartTls";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
