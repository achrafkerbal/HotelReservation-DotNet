using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class TypesChambreView : UserControl
{
    private const int PageSize = 8;
    private int _page = 1;
    private int _totalPages = 1;
    private bool _ready;

    public TypesChambreView()
    {
        InitializeComponent();
        _ready = true;
        Reload();
    }

    // Recherche, tri et pagination sont executes cote SQL Server
    private void Reload()
    {
        if (!_ready) return;

        using var db = Db.Create();
        IQueryable<TypeChambre> q = db.TypesChambre;

        var s = SearchBox.Text.Trim();
        if (s.Length > 0)
            q = q.Where(t => t.Libelle.Contains(s) || (t.Description != null && t.Description.Contains(s)));

        bool desc = DescCheck.IsChecked == true;
        q = SortBox.SelectedIndex switch
        {
            1 => desc ? q.OrderByDescending(t => t.Capacite) : q.OrderBy(t => t.Capacite),
            2 => desc ? q.OrderByDescending(t => t.TarifNuit) : q.OrderBy(t => t.TarifNuit),
            _ => desc ? q.OrderByDescending(t => t.Libelle) : q.OrderBy(t => t.Libelle),
        };

        int total = q.Count();
        _totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > _totalPages) _page = _totalPages;
        if (_page < 1) _page = 1;

        DataGridTypes.ItemsSource = q.Skip((_page - 1) * PageSize).Take(PageSize).ToList();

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
        var dlg = new TypeChambreDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();
    private void DataGridTypes_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelected();

    private void EditSelected()
    {
        if (DataGridTypes.SelectedItem is not TypeChambre t)
        {
            MessageBox.Show("Sélectionnez d'abord un type de chambre.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new TypeChambreDialog(t) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataGridTypes.SelectedItem is not TypeChambre t)
        {
            MessageBox.Show("Sélectionnez d'abord un type de chambre.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        using var db = Db.Create();

        if (db.Chambres.Any(c => c.TypeChambreId == t.Id))
        {
            MessageBox.Show("Impossible de supprimer : des chambres utilisent ce type.", "Suppression impossible",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Supprimer le type « {t.Libelle} » ?", "Confirmation",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var entity = db.TypesChambre.Find(t.Id);
        if (entity != null)
        {
            db.TypesChambre.Remove(entity);
            db.SaveChanges();
            Log.Information("Type de chambre supprime : {Libelle}", t.Libelle);
        }
        Reload();
    }
}
