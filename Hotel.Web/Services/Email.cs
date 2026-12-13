using System.Net;
using System.Threading.Channels;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Hotel.Web.Services;

public class SmtpSettings
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromName { get; set; } = "Gestion Hôtel";
    public string FromEmail { get; set; } = "";
}

public record EmailMessage(string To, string Subject, string HtmlBody);

public interface IEmailQueue
{
    ValueTask EnqueueAsync(EmailMessage message);
}

/// <summary>File d'attente en memoire : le controleur depose l'email et repond tout de suite.</summary>
public class EmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateUnbounded<EmailMessage>();

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public ValueTask EnqueueAsync(EmailMessage message) => _channel.Writer.WriteAsync(message);
}

/// <summary>Service d'arriere-plan : envoie les emails de la file, un par un, sans bloquer les pages.</summary>
public class EmailBackgroundService : BackgroundService
{
    private readonly EmailQueue _queue;
    private readonly SmtpSettings _settings;
    private readonly ILogger<EmailBackgroundService> _log;

    public EmailBackgroundService(EmailQueue queue, IOptions<SmtpSettings> options, ILogger<EmailBackgroundService> log)
    {
        _queue = queue;
        _settings = options.Value;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mail in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(mail, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogError(ex, "Echec d'envoi de l'email a {To}", mail.To);
            }
        }
    }

    private async Task SendAsync(EmailMessage mail, CancellationToken ct)
    {
        if (!_settings.Enabled || string.IsNullOrWhiteSpace(_settings.Host))
        {
            _log.LogInformation("Email (SMTP desactive) a {To} : {Subject}", mail.To, mail.Subject);
            return;
        }

        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(_settings.FromName, _settings.FromEmail));
        msg.To.Add(MailboxAddress.Parse(mail.To));
        msg.Subject = mail.Subject;
        msg.Body = new BodyBuilder { HtmlBody = mail.HtmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(_settings.Host, _settings.Port, SecureSocketOptions.StartTls, ct);
        if (!string.IsNullOrEmpty(_settings.User))
            await client.AuthenticateAsync(_settings.User, _settings.Password, ct);
        await client.SendAsync(msg, ct);
        await client.DisconnectAsync(true, ct);

        _log.LogInformation("Email envoye a {To} : {Subject}", mail.To, mail.Subject);
    }
}

/// <summary>Contenu HTML des emails.</summary>
public static class EmailTemplates
{
    private static string Wrap(string title, string body) => $@"
<div style=""font-family:Segoe UI,Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #e5e7eb;border-radius:10px;overflow:hidden"">
  <div style=""background:#111827;color:#fff;padding:18px 24px;font-size:18px;font-weight:600"">Gestion Hôtel</div>
  <div style=""padding:24px;color:#111827"">
    <h2 style=""margin-top:0"">{title}</h2>
    {body}
    <p style=""color:#6b7280;font-size:12px;margin-top:28px"">Cet email a été envoyé automatiquement, merci de ne pas y répondre.</p>
  </div>
</div>";

    private static string Row(string label, string value) =>
        $"<tr><td style=\"padding:6px 12px 6px 0;color:#6b7280\">{label}</td><td style=\"padding:6px 0;font-weight:600\">{WebUtility.HtmlEncode(value)}</td></tr>";

    public static EmailMessage ReservationRecue(string to, string prenom, string reference, string chambre,
        DateTime arrivee, DateTime depart, int nuits, decimal total)
    {
        var body = $@"
<p>Bonjour {WebUtility.HtmlEncode(prenom)},</p>
<p>Nous avons bien reçu votre demande de réservation. Elle est <b>en attente de validation</b> par notre équipe ; vous recevrez un email dès qu'elle sera confirmée.</p>
<table style=""border-collapse:collapse"">
  {Row("Référence", reference)}
  {Row("Chambre", chambre)}
  {Row("Arrivée", arrivee.ToString("dd/MM/yyyy"))}
  {Row("Départ", depart.ToString("dd/MM/yyyy"))}
  {Row("Durée", nuits + " nuit(s)")}
  {Row("Montant total", total.ToString("N2") + " DH")}
</table>";
        return new EmailMessage(to, $"Demande de réservation {reference}", Wrap("Réservation reçue", body));
    }

    public static EmailMessage PaiementRecu(string to, string prenom, string reference, decimal montant, string last4)
    {
        var body = $@"
<p>Bonjour {WebUtility.HtmlEncode(prenom)},</p>
<p>Nous avons bien reçu votre paiement par carte pour la réservation <b>{WebUtility.HtmlEncode(reference)}</b>.</p>
<table style=""border-collapse:collapse"">
  {Row("Montant payé", montant.ToString("N2") + " DH")}
  {Row("Carte", "•••• " + last4)}
</table>
<p>Votre réservation reste soumise à la validation de notre équipe.</p>";
        return new EmailMessage(to, $"Paiement reçu - {reference}", Wrap("Paiement reçu", body));
    }

    public static EmailMessage ReservationAnnulee(string to, string prenom, string reference)
    {
        var body = $@"
<p>Bonjour {WebUtility.HtmlEncode(prenom)},</p>
<p>Votre réservation <b>{WebUtility.HtmlEncode(reference)}</b> a bien été annulée.</p>";
        return new EmailMessage(to, $"Annulation de la réservation {reference}", Wrap("Réservation annulée", body));
    }
}
