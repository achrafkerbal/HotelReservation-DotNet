using System.Security.Claims;
using Hotel.Data;
using Hotel.Data.Documents;
using Hotel.Data.Models;
using Hotel.Web.Models;
using Hotel.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

public class ReservationController : Controller
{
    private const int PageSize = 5;

    private readonly HotelDbContext _db;
    private readonly BookingService _booking;
    private readonly IEmailQueue _mail;
    private readonly ILogger<ReservationController> _log;

    public ReservationController(HotelDbContext db, BookingService booking, IEmailQueue mail, ILogger<ReservationController> log)
    {
        _db = db;
        _booking = booking;
        _mail = mail;
        _log = log;
    }

    private int CurrentClientId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ---------- Recherche de disponibilite (publique) ----------
    [HttpGet]
    public async Task<IActionResult> Search(DateTime? arrivee, DateTime? depart, int personnes = 1, int? typeId = null)
    {
        var vm = new SearchViewModel
        {
            Arrivee = arrivee ?? DateTime.Today.AddDays(1),
            Depart = depart ?? DateTime.Today.AddDays(2),
            Personnes = personnes,
            TypeId = typeId
        };

        if (arrivee != null && depart != null)
        {
            var error = BookingService.Validate(vm.Arrivee, vm.Depart, vm.Personnes);
            if (error != null)
            {
                ModelState.AddModelError("", error);
            }
            else
            {
                vm.Searched = true;
                vm.Resultats = await _booking.SearchAsync(vm.Arrivee, vm.Depart, vm.Personnes);
                if (typeId.HasValue)
                    vm.Resultats = vm.Resultats.Where(o => o.Type.Id == typeId.Value).ToList();
            }
        }
        return View(vm);
    }

    // ---------- Recapitulatif avant confirmation ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Review(int typeId, DateTime arrivee, DateTime depart, int personnes)
    {
        var error = BookingService.Validate(arrivee, depart, personnes);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Search));
        }

        var offres = await _booking.SearchAsync(arrivee, depart, personnes);
        var offre = offres.FirstOrDefault(o => o.Type.Id == typeId);
        if (offre == null)
        {
            TempData["Error"] = "Ce type de chambre n'est plus disponible pour ces dates.";
            return RedirectToAction(nameof(Search), new { arrivee, depart, personnes });
        }

        return View(new ReviewViewModel { Offre = offre, Arrivee = arrivee, Depart = depart, Personnes = personnes });
    }

    // ---------- Creation de la reservation ----------
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int typeId, DateTime arrivee, DateTime depart, int personnes)
    {
        var (reservation, error) = await _booking.CreateAsync(CurrentClientId, typeId, arrivee, depart, personnes);
        if (reservation == null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Search), new { arrivee, depart, personnes });
        }

        // Email de confirmation de reception : depose dans la file, envoye en arriere-plan
        var client = await _db.Clients.FindAsync(reservation.ClientId);
        if (client != null)
        {
            var nuits = (reservation.DateDepart - reservation.DateArrivee).Days;
            await _mail.EnqueueAsync(EmailTemplates.ReservationRecue(
                client.Email, client.Prenom, reservation.Reference,
                $"{reservation.Chambre?.TypeChambre?.Libelle} - chambre {reservation.Chambre?.Numero}",
                reservation.DateArrivee, reservation.DateDepart, nuits, reservation.MontantTotal));
        }

        TempData["Success"] = "Votre demande de réservation a bien été enregistrée. Un email de confirmation de réception vous a été envoyé.";
        return RedirectToAction(nameof(Details), new { id = reservation.Id });
    }


    // ---------- Paiement par carte (SIMULATION : aucune banque n'est contactee) ----------
    private static decimal Reste(Reservation r) =>
        r.MontantTotal - r.Paiements.Where(p => p.Statut == "Valide").Sum(p => p.Montant);

    private static bool CanPay(Reservation r) =>
        (r.Statut == "EnAttente" || r.Statut == "Confirmee") && Reste(r) > 0;

    [Authorize, HttpGet]
    public async Task<IActionResult> Pay(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();
        if (!CanPay(r))
        {
            TempData["Error"] = "Cette réservation ne peut pas être payée en ligne.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(new PayViewModel
        {
            Id = r.Id,
            Reference = r.Reference,
            Reste = Reste(r),
            Titulaire = $"{r.Client?.Prenom} {r.Client?.Nom}".Trim()
        });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(PayViewModel vm)
    {
        var r = await LoadOwnReservationAsync(vm.Id);
        if (r == null) return NotFound();
        if (!CanPay(r))
        {
            TempData["Error"] = "Cette réservation ne peut pas être payée en ligne.";
            return RedirectToAction(nameof(Details), new { id = vm.Id });
        }

        var reste = Reste(r);
        vm.Reference = r.Reference;
        vm.Reste = reste;

        var digits = CardHelper.DigitsOnly(vm.Numero);
        if (!CardHelper.IsValidNumber(digits))
            ModelState.AddModelError(nameof(vm.Numero), "Numéro de carte invalide.");
        if (!CardHelper.IsValidExpiry(vm.Expiration))
            ModelState.AddModelError(nameof(vm.Expiration), "Date d'expiration invalide ou dépassée (format MM/AA).");
        if (!CardHelper.IsValidCvv(vm.Cvv))
            ModelState.AddModelError(nameof(vm.Cvv), "Code CVV invalide (3 ou 4 chiffres).");

        if (!ModelState.IsValid)
            return View(vm);

        // Seul le montant et le mode sont enregistres : le numero de carte et le CVV ne sont jamais conserves
        _db.Paiements.Add(new Paiement
        {
            ReservationId = r.Id,
            Montant = reste,
            Mode = "Carte",
            Statut = "Valide",
            DatePaiement = DateTime.Now
        });
        await _db.SaveChangesAsync();

        var last4 = digits[^4..];
        _log.LogInformation("Paiement par carte (simulation) de {Montant} pour {Ref}, carte se terminant par {Last4}",
            reste, r.Reference, last4);

        if (r.Client != null)
            await _mail.EnqueueAsync(EmailTemplates.PaiementRecu(r.Client.Email, r.Client.Prenom, r.Reference, reste, last4));

        TempData["Success"] = "Paiement reçu, merci ! Votre reçu PDF se télécharge automatiquement. Votre réservation reste soumise à la validation de notre équipe.";
        TempData["Receipt"] = r.Id.ToString();   // la page Details declenche le telechargement du recu
        return RedirectToAction(nameof(Details), new { id = r.Id });
    }

    // ---------- Recu de paiement (PDF) ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Receipt(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();
        if (!r.Paiements.Any(p => p.Statut == "Valide"))
        {
            TempData["Error"] = "Aucun paiement enregistré pour cette réservation : pas de reçu disponible.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var pdf = PdfDocuments.Receipt(r);
        return File(pdf, "application/pdf", $"Recu-{r.Reference}.pdf");
    }

    // ---------- Bon de reservation (voucher PDF avec QR code) : seulement apres validation par l'hotel ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Voucher(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();
        if (r.Statut != "Confirmee" && r.Statut != "Terminee")
        {
            TempData["Error"] = "Le bon de réservation est disponible une fois la réservation confirmée par l'hôtel.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return File(PdfDocuments.Voucher(r), "application/pdf", $"Bon-{r.Reference}.pdf");
    }

    // ---------- QR code (image PNG affichee sur la page de detail) ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Qr(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();
        if (r.Statut != "Confirmee" && r.Statut != "Terminee") return NotFound();
        return File(PdfDocuments.QrPng(PdfDocuments.QrContent(r)), "image/png");
    }

    // ---------- Mes reservations : filtre, tri, pagination ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Mine(string? statut, string? tri, int page = 1)
    {
        var clientId = CurrentClientId;
        IQueryable<Reservation> q = _db.Reservations
            .Include(r => r.Chambre!).ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements)
            .Where(r => r.ClientId == clientId);

        if (!string.IsNullOrEmpty(statut))
            q = q.Where(r => r.Statut == statut);

        q = tri switch
        {
            "arrivee" => q.OrderBy(r => r.DateArrivee),
            "montant" => q.OrderByDescending(r => r.MontantTotal),
            _ => q.OrderByDescending(r => r.DateCreation)
        };

        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await q.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        return View(new MineViewModel
        {
            Items = items,
            Statut = statut,
            Tri = tri,
            Page = page,
            TotalPages = totalPages,
            Total = total
        });
    }

    // ---------- Detail d'une reservation ----------
    [Authorize, HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();
        return View(r);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var r = await LoadOwnReservationAsync(id);
        if (r == null) return NotFound();

        if ((r.Statut != "EnAttente" && r.Statut != "Confirmee") || r.DateArrivee.Date <= DateTime.Today)
        {
            TempData["Error"] = "Cette réservation ne peut plus être annulée en ligne. Contactez l'hôtel.";
            return RedirectToAction(nameof(Details), new { id });
        }

        r.Statut = "Annulee";
        await _db.SaveChangesAsync();
        _log.LogInformation("Reservation {Ref} annulee par le client", r.Reference);

        if (r.Client != null)
            await _mail.EnqueueAsync(EmailTemplates.ReservationAnnulee(r.Client.Email, r.Client.Prenom, r.Reference));

        TempData["Success"] = "Votre réservation a été annulée.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private Task<Reservation?> LoadOwnReservationAsync(int id)
    {
        var clientId = CurrentClientId;
        return _db.Reservations
            .Include(r => r.Client)
            .Include(r => r.Paiements)
            .Include(r => r.Chambre!).ThenInclude(c => c.TypeChambre)
            .FirstOrDefaultAsync(r => r.Id == id && r.ClientId == clientId);
    }
}
