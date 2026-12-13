using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Serilog;

namespace Hotel.Admin.Services;

/// <summary>
/// Envoi d'emails depuis le back-office (asynchrone : l'interface n'attend pas l'envoi).
/// Reglages dans appsettings.json (section Smtp). Si Enabled = false, l'email est seulement ecrit dans les logs.
/// </summary>
public static class MailService
{
    public static bool IsEnabled => AppSettings.GetBool("Smtp", "Enabled", false);

    public static void Send(string to, string subject, string html, string? attachmentName = null, byte[]? attachment = null)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await SendCoreAsync(to, subject, html, attachmentName, attachment);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Echec de l'envoi de l'email a {To} ({Subject})", to, subject);
            }
        });
    }

    private static async Task SendCoreAsync(string to, string subject, string html, string? attachmentName, byte[]? attachment)
    {
        if (!IsEnabled)
        {
            Log.Information("[EMAIL non envoye : Smtp.Enabled = false] A: {To} | Sujet: {Subject} | Piece jointe: {Attachment}",
                to, subject, attachmentName ?? "aucune");
            return;
        }

        var host = AppSettings.Get("Smtp", "Host");
        var port = AppSettings.GetInt("Smtp", "Port", 587);
        var user = AppSettings.Get("Smtp", "User");
        var password = AppSettings.Get("Smtp", "Password");
        var fromEmail = AppSettings.Get("Smtp", "FromEmail");
        var fromName = AppSettings.Get("Smtp", "FromName", "Gestion Hôtel");
        if (string.IsNullOrWhiteSpace(fromEmail)) fromEmail = user;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, fromEmail));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;

        var body = new BodyBuilder { HtmlBody = html };
        if (attachment != null && attachmentName != null)
            body.Attachments.Add(attachmentName, attachment, ContentType.Parse("application/pdf"));
        message.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, SecureSocketOptions.StartTls);
        if (!string.IsNullOrWhiteSpace(user))
            await client.AuthenticateAsync(user, password);
        await client.SendAsync(message);
        await client.DisconnectAsync(true);

        Log.Information("Email envoye a {To} ({Subject})", to, subject);
    }
}
