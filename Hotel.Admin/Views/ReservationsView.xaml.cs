using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;
using Hotel.Data.Documents;
using Microsoft.EntityFrameworkCore;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

/// <summary>Ligne affichee dans la liste des reservations (projection SQL).</summary>
public class ReservationRow
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public string Client { get; set; } = "";
    public string Chambre { get; set; } = "";
    public DateTime Arrivee { get; set; }
    public DateTime Depart { get; set; }
    public decimal Montant { get; set; }
    public decimal Paye { get; set; }
    public string Statut { get; set; } = "";
    public string Source { get; set; } = "";
}

public partial class ReservationsView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public ReservationsView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<Reservation> q = db.Reservations;

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(r => r.Reference.Contains(s) || r.Client!.Nom.Contains(s)
                             || r.Client!.Prenom.Contains(s) || r.Chambre!.Numero.Contains(s));

        var statut = (StatutFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (statut == "À valider (web)")
            q = q.Where(r => r.Source == "FrontOffice" && r.Statut == "EnAttente");
        else if (!string.IsNullOrEmpty(statut) && statut != "Tous")
            q = q.Where(r => r.Statut == statut);

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(r => r.DateArrivee) : q.OrderBy(r => r.DateArrivee),
            2 => desc ? q.OrderByDescending(r => r.MontantTotal) : q.OrderBy(r => r.MontantTotal),
            3 => desc ? q.OrderByDescending(r => r.Statut) : q.OrderBy(r => r.Statut),
            4 => desc ? q.OrderByDescending(r => r.Reference) : q.OrderBy(r => r.Reference),
            _ => desc ? q.OrderByDescending(r => r.DateCreation) : q.OrderBy(r => r.DateCreation),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridRes.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize)
            .Select(r => new ReservationRow
            {
                Id = r.Id,
                Reference = r.Reference,
                Client = r.Client!.Prenom + " " + r.Client.Nom,
                Chambre = r.Chambre!.Numero,
                Arrivee = r.DateArrivee,
                Depart = r.DateDepart,
                Montant = r.MontantTotal,
                Paye = r.Paiements.Sum(p => p.Montant),
                Statut = r.Statut,
                Source = r.Source == "FrontOffice" ? "Web" : "Réception"
            })
            .ToList();

        PageText.Text = $"Page {_page} / {_totalPages}";
        CountText.Text = $"{total} résultat(s)";
        PrevBtn.IsEnabled = _page > 1;
        NextBtn.IsEnabled = _page < _totalPages;
    }

    // Appelé par la recherche globale de la barre du haut
    public void Search(string text) => SearchBox.Text = text;

    private void Search_TextChanged(object sender, TextChangedEventArgs e) { _page = 1; Reload(); }
    private void Sort_Changed(object sender, RoutedEventArgs e) { _page = 1; Reload(); }
    private void Prev_Click(object sender, RoutedEventArgs e) { _page--; Reload(); }
    private void Next_Click(object sender, RoutedEventArgs e) { _page++; Reload(); }

    private ReservationRow? Selected()
    {
        if (DataGridRes.SelectedItem is ReservationRow row) return row;
        MessageBox.Show("Sélectionnez d'abord une réservation.", "Information",
            MessageBoxButton.OK, MessageBoxImage.Information);
        return null;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ReservationDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();
    private void DataGridRes_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelected();

    private void EditSelected()
    {
        var row = Selected();
        if (row == null) return;
        var dlg = new ReservationDialog(row.Id) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void ChangeStatut(string nouveau, string[] statutsAutorises, string erreur)
    {
        var row = Selected();
        if (row == null) return;

        if (!statutsAutorises.Contains(row.Statut))
        {
            MessageBox.Show(erreur, "Action impossible", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        using var db = Db.Create();
        var r = db.Reservations.Find(row.Id);
        if (r == null) return;

        r.Statut = nouveau;
        db.SaveChanges();
        Log.Information("Reservation {Ref} : statut -> {Statut}", r.Reference, nouveau);

        // Email au client : confirmation (avec le bon PDF + QR code) ou annulation
        if (nouveau == "Confirmee" || nouveau == "Annulee")
        {
            var envoye = NotifyClient(r.Id, nouveau);
            if (envoye)
            {
                var texte = nouveau == "Confirmee"
                    ? "Réservation confirmée.\nUn email avec le bon de réservation (PDF + QR code) est envoyé au client."
                    : "Réservation annulée.\nUn email d'annulation est envoyé au client.";
                if (!MailService.IsEnabled)
                    texte += "\n\n(Envoi d'emails désactivé : le message est seulement écrit dans les logs. Voir appsettings.json, section Smtp.)";
                MessageBox.Show(texte, "Email", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        Reload();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) =>
        ChangeStatut("Confirmee", new[] { "EnAttente" }, "Seule une réservation « EnAttente » peut être confirmée.");

    private void Finish_Click(object sender, RoutedEventArgs e) =>
        ChangeStatut("Terminee", new[] { "Confirmee" }, "Seule une réservation « Confirmee » peut être terminée.");

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected();
        if (row == null) return;
        if (MessageBox.Show($"Annuler la réservation {row.Reference} ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        ChangeStatut("Annulee", new[] { "EnAttente", "Confirmee" },
            "Seule une réservation « EnAttente » ou « Confirmee » peut être annulée.");
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected();
        if (row == null) return;

        using var db = Db.Create();

        if (db.Paiements.Any(p => p.ReservationId == row.Id))
        {
            MessageBox.Show("Impossible de supprimer : cette réservation a des paiements.\n" +
                            "Utilisez plutôt « Annuler ».",
                "Suppression impossible", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Supprimer définitivement la réservation {row.Reference} ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var entity = db.Reservations.Find(row.Id);
        if (entity != null)
        {
            // les alertes liees n'ont pas de cascade : on les supprime d'abord
            db.Alertes.RemoveRange(db.Alertes.Where(a => a.ReservationId == row.Id));
            db.Reservations.Remove(entity);
            db.SaveChanges();
            Log.Information("Reservation supprimee : {Ref}", row.Reference);
        }
        Reload();
    }

    // ----- Emails, PDF et export -----
    private static Reservation? LoadFull(int id)
    {
        using var db = Db.Create();
        return db.Reservations
            .Include(x => x.Client)
            .Include(x => x.Paiements)
            .Include(x => x.Chambre!).ThenInclude(c => c.TypeChambre)
            .FirstOrDefault(x => x.Id == id);
    }

    private static bool NotifyClient(int id, string statut)
    {
        var r = LoadFull(id);
        if (r?.Client == null || string.IsNullOrWhiteSpace(r.Client.Email)) return false;

        if (statut == "Confirmee")
        {
            var (subject, html) = EmailTemplates.Confirmee(r);
            MailService.Send(r.Client.Email, subject, html, $"Bon-{r.Reference}.pdf", PdfDocuments.Voucher(r));
        }
        else
        {
            var (subject, html) = EmailTemplates.Annulee(r);
            MailService.Send(r.Client.Email, subject, html);
        }
        return true;
    }

    private void Voucher_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected();
        if (row == null) return;
        var r = LoadFull(row.Id);
        if (r == null) return;
        DataExchange.SavePdf($"Bon-{r.Reference}.pdf", PdfDocuments.Voucher(r));
    }

    private void Receipt_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected();
        if (row == null) return;
        var r = LoadFull(row.Id);
        if (r == null) return;
        if (!r.Paiements.Any(p => p.Statut == "Valide"))
        {
            MessageBox.Show("Aucun paiement enregistré pour cette réservation : pas de reçu.", "Reçu",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DataExchange.SavePdf($"Recu-{r.Reference}.pdf", PdfDocuments.Receipt(r));
    }

    private void Export_Click(object sender, RoutedEventArgs e) => DataExchange.ExportReservations();
}
