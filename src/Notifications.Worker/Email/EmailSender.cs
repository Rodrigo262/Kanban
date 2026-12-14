using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Notifications.Worker.Email;

public sealed record EmailMessage(string ToName, string ToAddress, string Subject, string TextBody, string HtmlBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage email, CancellationToken ct);
}

/// <summary>Sends through SMTP with MailKit (MIT licensed).</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage email, CancellationToken ct)
    {
        var settings = options.Value;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(new MailboxAddress(email.ToName, email.ToAddress));
        message.Subject = email.Subject;
        message.Body = new BodyBuilder { TextBody = email.TextBody, HtmlBody = email.HtmlBody }.ToMessageBody();

        using var smtp = new SmtpClient();
        // Mailpit speaks plain SMTP; a real provider would use SecureSocketOptions.StartTls and credentials.
        await smtp.ConnectAsync(settings.SmtpHost, settings.SmtpPort, SecureSocketOptions.None, ct);
        await smtp.SendAsync(new SendRequest(message), ct);
        await smtp.DisconnectAsync(quit: true, ct);
    }
}
