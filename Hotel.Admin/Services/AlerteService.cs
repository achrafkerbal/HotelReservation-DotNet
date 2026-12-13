using Hotel.Data;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Admin.Services;

/// <summary>
/// Genere les alertes metier (table Alertes) a partir des reservations en cours.
/// Une alerte n'est creee qu'une seule fois par type et par reservation.
/// </summary>
public static class AlerteService
{
    public static void Generate()
    {
        using var db = Db.Create();
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        var reservations = db.Reservations
            .Include(r => r.Client)
            .Include(r => r.Chambre)
            .Include(r => r.Paiements)
            .Where(r => r.Statut == "EnAttente" || r.Statut == "Confirmee")
            .ToList();

        foreach (var r in reservations)
        {
            var client = $"{r.Client?.Prenom} {r.Client?.Nom}";
            var chambre = r.Chambre?.Numero;

            if (r.Source == "FrontOffice" && r.Statut == "EnAttente")
                Add(db, "ReservationWeb",
                    $"Nouvelle réservation web à valider : {r.Reference} - {client} (chambre {chambre})", r.Id);

            if (r.DateArrivee.Date == tomorrow)
                Add(db, "ArriveeDemain", $"Arrivée demain : {r.Reference} - {client} (chambre {chambre})", r.Id);

            if (r.DateDepart.Date == today)
                Add(db, "DepartAujourdhui", $"Départ aujourd'hui : {r.Reference} - {client} (chambre {chambre})", r.Id);

            var paye = r.Paiements.Sum(p => p.Montant);
            if (paye < r.MontantTotal && r.DateArrivee.Date >= today && r.DateArrivee.Date <= today.AddDays(2))
                Add(db, "PaiementManquant",
                    $"Solde impayé de {r.MontantTotal - paye:N2} MAD : {r.Reference} - {client}", r.Id);
        }

        var n = db.SaveChanges();
        if (n > 0) Log.Information("{Count} alerte(s) generee(s)", n);
    }

    private static void Add(HotelDbContext db, string type, string message, int reservationId)
    {
        bool exists = db.Alertes.Any(a => a.Type == type && a.ReservationId == reservationId)
                      || db.Alertes.Local.Any(a => a.Type == type && a.ReservationId == reservationId);
        if (exists) return;

        db.Alertes.Add(new Alerte { Type = type, Message = message, ReservationId = reservationId });
    }

    public static void MarkAllRead()
    {
        using var db = Db.Create();
        foreach (var a in db.Alertes.Where(a => !a.Lue)) a.Lue = true;
        db.SaveChanges();
    }
}
