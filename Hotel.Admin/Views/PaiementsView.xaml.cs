using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public class PaiementRow
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Reference { get; set; } = "";
    public string Client { get; set; } = "";
    public decimal Montant { get; set; }
    public string Mode { get; set; } = "";
    public string Statut { get; set; } = "";
}

public partial class PaiementsView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public PaiementsView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<Paiement> q = db.Paiements;

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(p => p.Reservation!.Reference.Contains(s)
                             || p.Reservation!.Client!.Nom.Contains(s)
                             || p.Reservation!.Client!.Prenom.Contains(s));

        var mode = (ModeFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (!string.IsNullOrEmpty(mode) && mode != "Tous")
            q = q.Where(p => p.Mode == mode);

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(p => p.Montant) : q.OrderBy(p => p.Montant),
            2 => desc ? q.OrderByDescending(p => p.Mode) : q.OrderBy(p => p.Mode),
            3 => desc ? q.OrderByDescending(p => p.Reservation!.Reference) : q.OrderBy(p => p.Reservation!.Reference),
            _ => desc ? q.OrderByDescending(p => p.DatePaiement) : q.OrderBy(p => p.DatePaiement),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridPay.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize)
            .Select(p => new PaiementRow
            {
                Id = p.Id,
                Date = p.DatePaiement,
                Reference = p.Reservation!.Reference,
                Client = p.Reservation.Client!.Prenom + " " + p.Reservation.Client.Nom,
                Montant = p.Montant,
                Mode = p.Mode,
                Statut = p.Statut
            })
            .ToList();

        PageText.Text = $"Page {_page} / {_totalPages}";
        CountText.Text = $"{total} résultat(s)";
        PrevBtn.IsEnabled = _page > 1;
        NextBtn.IsEnabled = _page < _totalPages;
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e) { _page = 1; Reload(); }
    private void Sort_Changed(object sender, RoutedEventArgs e) { _page = 1; Reload(); }
    private void Prev_Click(object sender, RoutedEventArgs e) { _page--; Reload(); }
    private void Next_Click(object sender, RoutedEventArgs e) { _page++; Reload(); }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PaiementDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataGridPay.SelectedItem is not PaiementRow row)
        {
            MessageBox.Show("Sélectionnez d'abord un paiement.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show($"Supprimer le paiement de {row.Montant:N2} MAD ({row.Reference}) ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        using var db = Db.Create();
        var entity = db.Paiements.Find(row.Id);
        if (entity != null)
        {
            db.Paiements.Remove(entity);
            db.SaveChanges();
            Log.Information("Paiement supprime : {Id} ({Montant} MAD)", row.Id, row.Montant);
        }
        Reload();
    }

    private void Export_Click(object sender, RoutedEventArgs e) => DataExchange.ExportPaiements();
}
