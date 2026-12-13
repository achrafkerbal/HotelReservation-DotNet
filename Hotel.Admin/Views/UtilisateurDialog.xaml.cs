using System.Windows;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class UtilisateurDialog : Window
{
    private readonly int? _id;

    public UtilisateurDialog(Utilisateur? u = null)
    {
        InitializeComponent();

        using (var db = Db.Create())
        {
            RoleBox.ItemsSource = db.Roles.OrderBy(r => r.Nom).ToList();
        }

        if (u != null)
        {
            _id = u.Id;
            Title = "Modifier un utilisateur";
            NomBox.Text = u.Nom;
            PrenomBox.Text = u.Prenom;
            EmailBox.Text = u.Email;
            RoleBox.SelectedValue = u.RoleId;
            ActifCheck.IsChecked = u.Actif;
            PwdLabel.Text = "Nouveau mot de passe (laisser vide pour ne pas changer)";
        }
        else
        {
            Title = "Ajouter un utilisateur";
            if (RoleBox.Items.Count > 0) RoleBox.SelectedIndex = 0;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        var nom = NomBox.Text.Trim();
        var prenom = PrenomBox.Text.Trim();
        var email = EmailBox.Text.Trim();
        var pwd = PwdBox.Password;

        if (nom.Length == 0 || prenom.Length == 0)
        {
            ErrorText.Text = "Le nom et le prénom sont obligatoires.";
            return;
        }
        if (!email.Contains('@') || !email.Contains('.'))
        {
            ErrorText.Text = "Veuillez saisir un email valide.";
            return;
        }
        if (RoleBox.SelectedValue is not int roleId)
        {
            ErrorText.Text = "Choisissez un rôle.";
            return;
        }
        if (_id == null && pwd.Length < 6)
        {
            ErrorText.Text = "Le mot de passe doit contenir au moins 6 caractères.";
            return;
        }
        if (_id != null && pwd.Length > 0 && pwd.Length < 6)
        {
            ErrorText.Text = "Le nouveau mot de passe doit contenir au moins 6 caractères.";
            return;
        }

        using var db = Db.Create();

        var idCourant = _id ?? 0;
        if (db.Utilisateurs.Any(x => x.Email == email && x.Id != idCourant))
        {
            ErrorText.Text = "Un utilisateur avec cet email existe déjà.";
            return;
        }

        Utilisateur entity;
        if (_id == null)
        {
            entity = new Utilisateur();
            db.Utilisateurs.Add(entity);
        }
        else
        {
            entity = db.Utilisateurs.Find(_id.Value)!;
        }

        entity.Nom = nom;
        entity.Prenom = prenom;
        entity.Email = email;
        entity.RoleId = roleId;
        entity.Actif = ActifCheck.IsChecked == true;
        if (pwd.Length > 0)
            entity.MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(pwd);

        db.SaveChanges();
        Log.Information("Utilisateur enregistre : {Email}", entity.Email);
        DialogResult = true;
    }
}
