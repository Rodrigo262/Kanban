namespace Notifications.Worker.Email;

/// <summary>Where emails go (section <c>Email</c>). Locally that is Mailpit, which catches them all.</summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 1025;
    public string FromName { get; set; } = "Kanban";
    public string FromAddress { get; set; } = "no-reply@kanban.local";

    /// <summary>The web app, for links in the emails.</summary>
    public string AppBaseUrl { get; set; } = "http://localhost:5173";
}
