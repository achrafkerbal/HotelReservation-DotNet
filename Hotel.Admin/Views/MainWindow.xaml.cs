using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Services;

namespace Hotel.Admin.Views;

public partial class MainWindow : Window
{
    private RadioButton? _active;

    public MainWindow()
    {
        InitializeComponent();
        var u = AuthService.CurrentUser;
        UserText.Text = u == null ? "" : $"{u.Prenom} {u.Nom}\n{u.Role?.Nom}";
        TopName.Text = u == null ? "" : $"{u.Prenom} {u.Nom}";
        var initials = u == null ? "?" : $"{FirstLetter(u.Prenom)}{FirstLetter(u.Nom)}";
        SideInitials.Text = initials;
        TopInitials.Text = initials;

        _active = NavDashboard;
        ContentHost.Content = new DashboardView();
        RefreshBell();
    }

    private static string FirstLetter(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "" : s.Trim()[0].ToString().ToUpper();

    // Petit point rouge sur la cloche s'il existe des alertes non lues
    public void RefreshBell()
    {
        try
        {
            using var db = Db.Create();
            BellDot.Visibility = db.Alertes.Any(a => !a.Lue) ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            BellDot.Visibility = Visibility.Collapsed;
        }
    }

    // Ouvre un module par son nom (utilisé par les "Actions rapides" du tableau de bord)
    public void GoTo(string tag)
    {
        foreach (var child in NavPanel.Children)
        {
            if (child is RadioButton rb && rb.Tag?.ToString() == tag)
            {
                rb.IsChecked = true;
                Nav_Click(rb, new RoutedEventArgs());
                return;
            }
        }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;
        var tag = rb.Tag?.ToString() ?? "";

        UIElement view;
        switch (tag)
        {
            case "Tableau de bord": view = new DashboardView(); break;
            case "Réservations": view = new ReservationsView(); break;
            case "Clients": view = new ClientsView(); break;
            case "Chambres": view = new ChambresView(); break;
            case "Types de chambres": view = new TypesChambreView(); break;
            case "Paiements": view = new PaiementsView(); break;
            case "Utilisateurs":
                if (AuthService.CurrentUser?.Role?.Nom != "Admin")
                {
                    MessageBox.Show("Cette section est réservée aux administrateurs.", "Accès refusé",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    // on remet la sélection sur la page précédente
                    if (_active != null) _active.IsChecked = true;
                    return;
                }
                view = new UtilisateursView();
                break;
            default: return;
        }

        _active = rb;
        ContentHost.Content = view;
        RefreshBell();
    }

    private void GlobalSearch_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        var text = GlobalSearch.Text.Trim();
        GoTo("Réservations");
        if (ContentHost.Content is ReservationsView rv) rv.Search(text);
    }

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        AuthService.Logout();
        new LoginWindow().Show();
        Close();
    }
}
