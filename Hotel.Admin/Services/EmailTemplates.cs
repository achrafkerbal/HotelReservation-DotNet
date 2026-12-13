using System.Net;
using Hotel.Data.Models;

namespace Hotel.Admin.Services;

/// <summary>Contenu des emails envoyes depuis le back-office.</summary>
public static class EmailTemplates
{
    private static string Wrap(string title, string body) =>
        "<div style=\"font-family:Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #e5e7eb;border-radius:12px;overflow:hidden\">" +
        "<div style=\"background:#0B1730;color:#ffffff;padding:18px 22px\"><b style=\"font-size:18px\">Gestion Hôtel</b></div>" +
        "<div style=\"padding:22px;color:#111827\"><h2 style=\"margin-top:0\">" + title + "</h2>" + body + "</div></div>";

    private static string Row(string label, string value) =>
        "<tr><td style=\"padding:4px 14px 4px 0;color:#6b7280\">" + label + "</td><td style=\"padding:4px 0\"><b>" +
        WebUtility.HtmlEncode(value) + "</b></td></tr>";

    private static string Stay(Reservation r) =>
        "<table style=\"border-collapse:collapse\">" +
        Row("Référence", r.Reference) +
        Row("Chambre", $"{r.Chambre?.TypeChambre?.Libelle} (n° {r.Chambre?.Numero})") +
        Row("Arrivée", r.DateArrivee.ToString("dd/MM/yyyy")) +
        Row("Départ", r.DateDepart.ToString("dd/MM/yyyy")) +
        Row("Montant", r.MontantTotal.ToString("N2") + " DH") +
        "</table>";

    public static (string Subject, string Html) Confirmee(Reservation r)
    {
        var body = "<p>Bonjour " + WebUtility.HtmlEncode(r.Client?.Prenom ?? "") + ",</p>" +
                   "<p>Bonne nouvelle : votre réservation a été <b>confirmée</b> par notre équipe.</p>" +
                   Stay(r) +
                   "<p>Vous trouverez votre <b>bon de réservation (PDF avec QR code)</b> en pièce jointe. " +
                   "Présentez-le à la réception à votre arrivée.</p>" +
                   "<p>À très bientôt !</p>";
        return ($"Réservation confirmée - {r.Reference}", Wrap("Réservation confirmée", body));
    }

    public static (string Subject, string Html) Annulee(Reservation r)
    {
        var body = "<p>Bonjour " + WebUtility.HtmlEncode(r.Client?.Prenom ?? "") + ",</p>" +
                   "<p>Votre réservation a été <b>annulée</b>.</p>" +
                   Stay(r) +
                   "<p>Pour toute question, contactez l'hôtel en indiquant votre référence.</p>";
        return ($"Réservation annulée - {r.Reference}", Wrap("Réservation annulée", body));
    }
}
