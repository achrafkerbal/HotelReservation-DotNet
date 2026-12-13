using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public class ClientItem
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
}

public class ChambreItem
{
    public int Id { get; set; }
    public string Libelle { get; set; } = "";
    public decimal Tarif { get; set; }
}

public partial class ReservationDialog : Window
{
    private readonly int? _id;
    private bool _ready;

    public ReservationDialog(int? reservationId = null)
    {
        InitializeComponent();
        _id = reservationId;

        using (var db = Db.Create())
        {
            ClientBox.ItemsSource = db.Clients
                .OrderBy(c => c.Nom).ThenBy(c => c.Prenom)
                .Select(c => new ClientItem { Id = c.Id, Nom = c.Prenom + " " + c.Nom + " (" + c.Email + ")" })
                .ToList();

            StatutBox.ItemsSource = new[] { "EnAttente", "Confirmee", "Annulee", "Terminee" };

            if (_id != null)
            {
                var r = db.Reservations.Find(_id.Value)!;
                Title = "Modifier la réservation " + r.Reference;
                ClientBox.SelectedValue = r.ClientId;
                ArriveePicker.SelectedDate = r.DateArrivee;
                DepartPicker.SelectedDate = r.DateDepart;
                NbBox.Text = r.NbPersonnes.ToString();
                StatutBox.SelectedItem = r.Statut;
            }
            else
            {
                Title = "Nouvelle réservation";
                ArriveePicker.SelectedDate = DateTime.Today;
                DepartPicker.SelectedDate = DateTime.Today.AddDays(1);
                NbBox.Text = "1";
                StatutBox.SelectedIndex = 0;
            }
        }

        _ready = true;
        LoadRooms();

        if (_id != null)
        {
            using var db = Db.Create();
            var r = db.Reservations.Find(_id.Value)!;
            ChambreBox.SelectedValue = r.ChambreId;
            if (ChambreBox.SelectedValue == null)
                ErrorText.Text = "La chambre actuelle n'est plus disponible pour ces critères : choisissez-en une autre.";
        }
    }

    private bool TryReadCriteria(out DateTime arrivee, out DateTime depart, out int nb, bool showError)
    {
        arrivee = default;
        depart = default;
        nb = 0;

        string? error = null;
        if (ArriveePicker.SelectedDate is not DateTime a || DepartPicker.SelectedDate is not DateTime d)
            error = "Choisissez les dates d'arrivée et de départ.";
        else if (d <= a)
            error = "La date de départ doit être après la date d'arrivée.";
        else if (!int.TryParse(NbBox.Text.Trim(), out nb) || nb <= 0)
            error = "Le nombre de personnes doit être un entier supérieur à 0.";
        else
        {
            arrivee = a.Date;
            depart = d.Date;
        }

        if (error != null)
        {
            if (showError) ErrorText.Text = error;
            return false;
        }
        return true;
    }

    // Chambres libres sur la periode : pas en maintenance, capacite suffisante, pas de reservation qui chevauche
    private void LoadRooms()
    {
        if (!_ready) return;
        ErrorText.Text = "";

        if (!TryReadCriteria(out var a, out var d, out var nb, showError: false))
        {
            ChambreBox.ItemsSource = null;
            InfoText.Text = "Renseignez des dates et un nombre de personnes valides.";
            UpdateMontant();
            return;
        }

        var previous = ChambreBox.SelectedValue as int?;
        var idCourant = _id ?? 0;

        using var db = Db.Create();
        var data = db.Chambres
            .Where(c => c.Statut != "Maintenance"
                        && c.TypeChambre!.Capacite >= nb
                        && !db.Reservations.Any(r => r.ChambreId == c.Id && r.Id != idCourant
                                                     && (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                                                     && r.DateArrivee < d && r.DateDepart > a))
            .OrderBy(c => c.Numero)
            .Select(c => new { c.Id, c.Numero, Type = c.TypeChambre!.Libelle, Tarif = c.TypeChambre.TarifNuit })
            .ToList();

        var items = data.Select(x => new ChambreItem
        {
            Id = x.Id,
            Tarif = x.Tarif,
            Libelle = $"{x.Numero} - {x.Type} ({x.Tarif:N2} MAD/nuit)"
        }).ToList();

        ChambreBox.ItemsSource = items;
        if (previous != null && items.Any(i => i.Id == previous))
            ChambreBox.SelectedValue = previous;

        InfoText.Text = items.Count == 0
            ? "Aucune chambre disponible pour ces critères."
            : $"{items.Count} chambre(s) disponible(s).";
        UpdateMontant();
    }

    private decimal _montant;

    private void UpdateMontant()
    {
        _montant = 0;
        if (ChambreBox.SelectedItem is ChambreItem c &&
            TryReadCriteria(out var a, out var d, out _, showError: false))
        {
            int nuits = (d - a).Days;
            _montant = nuits * c.Tarif;
            MontantText.Text = $"{_montant:N2} MAD  ({nuits} nuit(s))";
        }
        else
        {
            MontantText.Text = "-";
        }
    }

    private void Criteria_Changed(object? sender, SelectionChangedEventArgs e) => LoadRooms();
    private void Nb_TextChanged(object sender, TextChangedEventArgs e) => LoadRooms();
    private void Chambre_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) UpdateMontant(); }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        if (ClientBox.SelectedValue is not int clientId)
        {
            ErrorText.Text = "Choisissez un client (créez-le d'abord dans « Clients » si besoin).";
            return;
        }
        if (!TryReadCriteria(out var a, out var d, out var nb, showError: true)) return;

        if (_id == null && a < DateTime.Today)
        {
            ErrorText.Text = "La date d'arrivée ne peut pas être dans le passé.";
            return;
        }
        if (ChambreBox.SelectedItem is not ChambreItem chambre)
        {
            ErrorText.Text = "Choisissez une chambre disponible.";
            return;
        }
        if (StatutBox.SelectedItem is not string statut)
        {
            ErrorText.Text = "Choisissez un statut.";
            return;
        }

        using var db = Db.Create();

        // Re-verification de la disponibilite au moment de l'enregistrement
        var idCourant = _id ?? 0;
        bool bloque = statut is "EnAttente" or "Confirmee";
        if (bloque && db.Reservations.Any(r => r.ChambreId == chambre.Id && r.Id != idCourant
                                               && (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                                               && r.DateArrivee < d && r.DateDepart > a))
        {
            ErrorText.Text = "Cette chambre vient d'être réservée sur cette période.";
            LoadRooms();
            return;
        }

        Reservation entity;
        if (_id == null)
        {
            var prefix = $"RES-{DateTime.Today:yyyyMMdd}-";
            var last = db.Reservations.Where(r => r.Reference.StartsWith(prefix))
                .Select(r => r.Reference).OrderByDescending(x => x).FirstOrDefault();
            int n = last == null ? 1 : int.Parse(last[prefix.Length..]) + 1;

            entity = new Reservation
            {
                Reference = prefix + n.ToString("0000"),
                Source = "BackOffice",
                CreeParUtilisateurId = AuthService.CurrentUser?.Id
            };
            db.Reservations.Add(entity);
        }
        else
        {
            entity = db.Reservations.Find(_id.Value)!;
        }

        entity.ClientId = clientId;
        entity.ChambreId = chambre.Id;
        entity.DateArrivee = a;
        entity.DateDepart = d;
        entity.NbPersonnes = nb;
        entity.MontantTotal = (d - a).Days * chambre.Tarif;
        entity.Statut = statut;

        db.SaveChanges();
        Log.Information("Reservation enregistree : {Ref} ({Montant} MAD)", entity.Reference, entity.MontantTotal);
        DialogResult = true;
    }
}
