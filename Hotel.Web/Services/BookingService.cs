using System.Data;
using Hotel.Data;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Services;

/// <summary>Un type de chambre propose pour une recherche (avec le nombre de chambres libres et le prix total).</summary>
public class AvailableType
{
    public TypeChambre Type { get; set; } = null!;
    public int Disponibles { get; set; }
    public int Nuits { get; set; }
    public decimal Total { get; set; }
}

public class BookingService
{
    public const int MaxNuits = 30;
    public const int MaxPersonnes = 10;

    private readonly HotelDbContext _db;
    private readonly ILogger<BookingService> _log;

    public BookingService(HotelDbContext db, ILogger<BookingService> log)
    {
        _db = db;
        _log = log;
    }

    /// <summary>Retourne un message d'erreur si les criteres sont invalides, sinon null.</summary>
    public static string? Validate(DateTime arrivee, DateTime depart, int personnes)
    {
        if (arrivee.Date < DateTime.Today) return "La date d'arrivée ne peut pas être dans le passé.";
        if (depart.Date <= arrivee.Date) return "La date de départ doit être après la date d'arrivée.";
        if ((depart.Date - arrivee.Date).Days > MaxNuits) return $"La durée maximale est de {MaxNuits} nuits.";
        if (personnes < 1 || personnes > MaxPersonnes) return $"Le nombre de personnes doit être compris entre 1 et {MaxPersonnes}.";
        return null;
    }

    // Chambres libres sur la periode : pas en maintenance et aucune reservation active qui chevauche
    private IQueryable<Chambre> FreeRooms(DateTime arrivee, DateTime depart)
    {
        var a = arrivee.Date;
        var d = depart.Date;
        return _db.Chambres.Where(c => c.Statut != "Maintenance"
            && !_db.Reservations.Any(r => r.ChambreId == c.Id
                && (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                && r.DateArrivee < d && r.DateDepart > a));
    }

    public async Task<List<AvailableType>> SearchAsync(DateTime arrivee, DateTime depart, int personnes)
    {
        var nuits = (depart.Date - arrivee.Date).Days;

        var counts = await FreeRooms(arrivee, depart)
            .Where(c => c.TypeChambre!.Capacite >= personnes)
            .GroupBy(c => c.TypeChambreId)
            .Select(g => new { TypeId = g.Key, Count = g.Count() })
            .ToListAsync();

        var ids = counts.Select(c => c.TypeId).ToList();
        var types = await _db.TypesChambre
            .Include(t => t.Images)
            .Where(t => ids.Contains(t.Id))
            .OrderBy(t => t.TarifNuit)
            .ToListAsync();

        return types.Select(t => new AvailableType
        {
            Type = t,
            Disponibles = counts.First(c => c.TypeId == t.Id).Count,
            Nuits = nuits,
            Total = nuits * t.TarifNuit
        }).ToList();
    }

    /// <summary>
    /// Cree une reservation (statut EnAttente : elle doit etre validee par l'administrateur).
    /// La chambre est choisie automatiquement parmi celles du type demande, dans une transaction serialisable
    /// pour eviter qu'une meme chambre soit reservee deux fois.
    /// </summary>
    public async Task<(Reservation? Reservation, string? Error)> CreateAsync(
        int clientId, int typeId, DateTime arrivee, DateTime depart, int personnes)
    {
        var error = Validate(arrivee, depart, personnes);
        if (error != null) return (null, error);

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var type = await _db.TypesChambre.FindAsync(typeId);
        if (type == null || type.Capacite < personnes)
            return (null, "Ce type de chambre ne convient pas pour ce nombre de personnes.");

        var chambre = await FreeRooms(arrivee, depart)
            .Where(c => c.TypeChambreId == typeId)
            .OrderBy(c => c.Numero)
            .FirstOrDefaultAsync();
        if (chambre == null)
            return (null, "Désolé, ce type de chambre n'est plus disponible pour ces dates.");

        var prefix = $"RES-{DateTime.Today:yyyyMMdd}-";
        var last = await _db.Reservations
            .Where(r => r.Reference.StartsWith(prefix))
            .Select(r => r.Reference)
            .OrderByDescending(x => x)
            .FirstOrDefaultAsync();
        var n = last == null ? 1 : int.Parse(last[prefix.Length..]) + 1;

        var nuits = (depart.Date - arrivee.Date).Days;
        var reservation = new Reservation
        {
            Reference = prefix + n.ToString("0000"),
            ClientId = clientId,
            ChambreId = chambre.Id,
            DateArrivee = arrivee.Date,
            DateDepart = depart.Date,
            NbPersonnes = personnes,
            MontantTotal = nuits * type.TarifNuit,
            Statut = "EnAttente",
            Source = "FrontOffice"
        };
        _db.Reservations.Add(reservation);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        reservation.Chambre = chambre;
        chambre.TypeChambre = type;

        _log.LogInformation("Reservation web creee : {Ref} (client {ClientId}, chambre {Chambre})",
            reservation.Reference, clientId, chambre.Numero);
        return (reservation, null);
    }
}
