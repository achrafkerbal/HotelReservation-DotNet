using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public class ReservationItem
{
    public int Id { get; set; }
    public string Libelle { get; set; } = "";
    public decimal Reste { get; set; }
}

public partial class PaiementDialog : Window
{
    public PaiementDialog()
    {
        InitializeComponent();

        ModeBox.ItemsSource = new[] { "Especes", "Carte", "Virement" };
        ModeBox.SelectedIndex = 0;

        using var db = Db.Create();
        var data = db.Reservations
            .Where(r => r.Statut != "Annulee")
            .Select(r => new
            {
                r.Id,
                r.Reference,
                Client = r.Client!.Prenom + " " + r.Client.Nom,
                r.MontantTotal,
                Paye = r.Paiements.Sum(p => p.Montant)
            })
            .ToList();

        var items = data
            .Where(x => x.MontantTotal - x.Paye > 0)
            .OrderBy(x => x.Reference)
            .Select(x => new ReservationItem
            {
                Id = x.Id,
                Reste = x.MontantTotal - x.Paye,
                Libelle = $"{x.Reference} - {x.Client} (reste {x.MontantTotal - x.Paye:N2} MAD)"
            })
            .ToList();

        ReservationBox.ItemsSource = items;
        InfoText.Text = items.Count == 0
            ? "Aucune réservation avec un solde à payer."
            : $"{items.Count} réservation(s) avec solde à payer.";
    }

    private void Reservation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ReservationBox.SelectedItem is ReservationItem item)
            MontantBox.Text = item.Reste.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        if (ReservationBox.SelectedItem is not ReservationItem item)
        {
            ErrorText.Text = "Choisissez une réservation.";
            return;
        }

        var text = MontantBox.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var montant) || montant <= 0)
        {
            ErrorText.Text = "Le montant doit être un nombre supérieur à 0.";
            return;
        }
        if (montant > item.Reste)
        {
            ErrorText.Text = $"Le montant dépasse le solde restant ({item.Reste:N2} MAD).";
            return;
        }
        if (ModeBox.SelectedItem is not string mode)
        {
            ErrorText.Text = "Choisissez un mode de paiement.";
            return;
        }

        using var db = Db.Create();
        db.Paiements.Add(new Paiement
        {
            ReservationId = item.Id,
            Montant = montant,
            Mode = mode,
            DatePaiement = DateTime.Now,
            Statut = "Valide"
        });
        db.SaveChanges();

        // Reservation entierement payee et encore en attente -> confirmee automatiquement
        var res = db.Reservations.Find(item.Id);
        if (res != null && res.Statut == "EnAttente")
        {
            var paye = db.Paiements.Where(p => p.ReservationId == item.Id).Sum(p => p.Montant);
            if (paye >= res.MontantTotal)
            {
                res.Statut = "Confirmee";
                db.SaveChanges();
                Log.Information("Reservation {Ref} confirmee automatiquement (payee en totalite)", res.Reference);
            }
        }

        Log.Information("Paiement enregistre : {Montant} MAD ({Mode}) pour la reservation {Id}", montant, mode, item.Id);
        DialogResult = true;
    }
}
