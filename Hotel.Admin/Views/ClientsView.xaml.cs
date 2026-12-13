using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class ClientsView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public ClientsView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<Client> q = db.Clients;

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(c => c.Nom.Contains(s) || c.Prenom.Contains(s) || c.Email.Contains(s)
                             || (c.Telephone != null && c.Telephone.Contains(s)));

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(c => c.Prenom) : q.OrderBy(c => c.Prenom),
            2 => desc ? q.OrderByDescending(c => c.Email) : q.OrderBy(c => c.Email),
            3 => desc ? q.OrderByDescending(c => c.DateCreation) : q.OrderBy(c => c.DateCreation),
            _ => desc ? q.OrderByDescending(c => c.Nom) : q.OrderBy(c => c.Nom),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridClients.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize).ToList();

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
        var dlg = new ClientDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();
    private void DataGridClients_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelected();

    private void EditSelected()
    {
        if (DataGridClients.SelectedItem is not Client c)
        {
            MessageBox.Show("Sélectionnez d'abord un client.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new ClientDialog(c) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataGridClients.SelectedItem is not Client c)
        {
            MessageBox.Show("Sélectionnez d'abord un client.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        using var db = Db.Create();

        if (db.Reservations.Any(r => r.ClientId == c.Id))
        {
            MessageBox.Show("Impossible de supprimer : ce client a des réservations.", "Suppression impossible",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Supprimer le client {c.Prenom} {c.Nom} ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var entity = db.Clients.Find(c.Id);
        if (entity != null)
        {
            db.Clients.Remove(entity);
            db.SaveChanges();
            Log.Information("Client supprime : {Email}", c.Email);
        }
        Reload();
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (DataExchange.ImportClients()) { _page = 1; Reload(); }
    }

    private void Export_Click(object sender, RoutedEventArgs e) => DataExchange.ExportClients();
}
