using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Admin.Views;

public partial class ChambresView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public ChambresView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<Chambre> q = db.Chambres.Include(c => c.TypeChambre);

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(c => c.Numero.Contains(s) || c.TypeChambre!.Libelle.Contains(s));

        var statut = (StatutFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (!string.IsNullOrEmpty(statut) && statut != "Tous")
            q = q.Where(c => c.Statut == statut);

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(c => c.Etage) : q.OrderBy(c => c.Etage),
            2 => desc ? q.OrderByDescending(c => c.TypeChambre!.Libelle) : q.OrderBy(c => c.TypeChambre!.Libelle),
            3 => desc ? q.OrderByDescending(c => c.Statut) : q.OrderBy(c => c.Statut),
            _ => desc ? q.OrderByDescending(c => c.Numero) : q.OrderBy(c => c.Numero),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridChambres.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize).ToList();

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
        var dlg = new ChambreDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();
    private void DataGridChambres_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelected();

    private void EditSelected()
    {
        if (DataGridChambres.SelectedItem is not Chambre c)
        {
            MessageBox.Show("Sélectionnez d'abord une chambre.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new ChambreDialog(c) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataGridChambres.SelectedItem is not Chambre c)
        {
            MessageBox.Show("Sélectionnez d'abord une chambre.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        using var db = Db.Create();

        if (db.Reservations.Any(r => r.ChambreId == c.Id))
        {
            MessageBox.Show("Impossible de supprimer : cette chambre a des réservations.\n" +
                            "Vous pouvez la passer en statut « Maintenance » à la place.",
                "Suppression impossible", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Supprimer la chambre {c.Numero} ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var entity = db.Chambres.Find(c.Id);
        if (entity != null)
        {
            db.Chambres.Remove(entity);
            db.SaveChanges();
            Log.Information("Chambre supprimee : {Numero}", c.Numero);
        }
        Reload();
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (DataExchange.ImportChambres()) { _page = 1; Reload(); }
    }

    private void Export_Click(object sender, RoutedEventArgs e) => DataExchange.ExportChambres();
}
