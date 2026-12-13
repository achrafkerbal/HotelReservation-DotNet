using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Admin.Services;

public static class AuthService
{
    public static Utilisateur? CurrentUser { get; private set; }

    /// <summary>
    /// Cree un compte administrateur par defaut si la table Utilisateurs est vide.
    /// Email : admin@hotel.com   Mot de passe : Admin123!
    /// </summary>
    public static void EnsureAdminExists()
    {
        using var db = Db.Create();
        if (db.Utilisateurs.Any()) return;

        var role = db.Roles.FirstOrDefault(r => r.Nom == "Admin") ?? new Role { Nom = "Admin" };

        db.Utilisateurs.Add(new Utilisateur
        {
            Nom = "Admin",
            Prenom = "Super",
            Email = "admin@hotel.com",
            MotDePasseHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            Role = role,
            Actif = true
        });
        db.SaveChanges();
        Log.Information("Compte administrateur par defaut cree");
    }

    public static bool Login(string email, string password)
    {
        using var db = Db.Create();
        var user = db.Utilisateurs
            .Include(u => u.Role)
            .FirstOrDefault(u => u.Email == email && u.Actif);

        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.MotDePasseHash))
        {
            Log.Warning("Echec de connexion pour {Email}", email);
            return false;
        }

        CurrentUser = user;
        Log.Information("Connexion reussie : {Email} ({Role})", user.Email, user.Role?.Nom);
        return true;
    }

    public static void Logout()
    {
        Log.Information("Deconnexion : {Email}", CurrentUser?.Email);
        CurrentUser = null;
    }
}
