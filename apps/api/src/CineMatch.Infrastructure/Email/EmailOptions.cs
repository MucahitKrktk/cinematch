namespace CineMatch.Infrastructure.Email;

/// <summary>"Email" configuration section. Without <see cref="Host"/>, mail is written to the console (Development) or not sent at all (elsewhere).</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;

    /// <summary>STARTTLS (port 587) or implicit TLS (port 465), negotiated by the client; plain SMTP is never used when this is true.</summary>
    public bool UseTls { get; set; } = true;

    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "CineMatch";
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
