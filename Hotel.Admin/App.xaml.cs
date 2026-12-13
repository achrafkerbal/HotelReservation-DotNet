using System.IO;
using System.Windows;
using Hotel.Admin.Services;
using Hotel.Admin.Views;
using Serilog;

namespace Hotel.Admin;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Fichiers logs : dossier "logs" a cote de l'exe, un fichier par jour
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File("logs/hotel-admin-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();
        Log.Information("Demarrage de l'application Hotel.Admin");

        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Error(ex.Exception, "Erreur non geree");
            MessageBox.Show(ex.Exception.Message, "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        try
        {
            AuthService.EnsureAdminExists();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Connexion a la base impossible");
            MessageBox.Show("Impossible de se connecter a la base de donnees.\n\n" + ex.Message,
                "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        new LoginWindow().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Arret de l'application");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
