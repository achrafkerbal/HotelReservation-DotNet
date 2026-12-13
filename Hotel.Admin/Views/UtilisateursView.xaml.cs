using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Admin.Views;

public partial class UtilisateursView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public UtilisateursView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<Utilisateur> q = db.Utilisateurs.Include(u => u.Role);

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(u => u.Nom.Contains(s) || u.Prenom.Contains(s) || u.Email.Contains(s));

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(u => u.Prenom) : q.OrderBy(u => u.Prenom),
            2 => desc ? q.OrderByDescending(u => u.Email) : q.OrderBy(u => u.Email),
            3 => desc ? q.OrderByDescending(u => u.Role!.Nom) : q.OrderBy(u => u.Role!.Nom),
            _ => desc ? q.OrderByDescending(u => u.Nom) : q.OrderBy(u => u.Nom),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridUsers.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize).ToList();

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
        var dlg = new UtilisateurDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();
    private void DataGridUsers_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelected();

    private void EditSelected()
    {
        if (DataGridUsers.SelectedItem is not Utilisateur u)
        {
            MessageBox.Show("Sélectionnez d'abord un utilisateur.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new UtilisateurDialog(u) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataGridUsers.SelectedItem is not Utilisateur u)
        {
            MessageBox.Show("Sélectionnez d'abord un utilisateur.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (u.Id == AuthService.CurrentUser?.Id)
        {
            MessageBox.Show("Vous ne pouvez pas supprimer votre propre compte.", "Suppression impossible",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        using var db = Db.Create();

        if (db.Reservations.Any(r => r.CreeParUtilisateurId == u.Id))
        {
            MessageBox.Show("Impossible de supprimer : cet utilisateur a créé des réservations.\n" +
                            "Vous pouvez le désactiver (case « Actif ») à la place.",
                "Suppression impossible", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Supprimer l'utilisateur {u.Email} ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var entity = db.Utilisateurs.Find(u.Id);
        if (entity != null)
        {
            db.Utilisateurs.Remove(entity);
            db.SaveChanges();
            Log.Information("Utilisateur supprime : {Email}", u.Email);
        }
        Reload();
    }
}
