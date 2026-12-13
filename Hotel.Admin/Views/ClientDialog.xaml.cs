using System.Windows;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class ClientDialog : Window
{
    private readonly int? _id;

    public ClientDialog(Client? c = null)
    {
        InitializeComponent();

        if (c != null)
        {
            _id = c.Id;
            Title = "Modifier un client";
            NomBox.Text = c.Nom;
            PrenomBox.Text = c.Prenom;
            EmailBox.Text = c.Email;
            TelBox.Text = c.Telephone;
            CinBox.Text = c.CIN_Passeport;
            AdresseBox.Text = c.Adresse;
        }
        else
        {
            Title = "Ajouter un client";
        }
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        var nom = NomBox.Text.Trim();
        var prenom = PrenomBox.Text.Trim();
        var email = EmailBox.Text.Trim();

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

        using var db = Db.Create();

        var idCourant = _id ?? 0;
        if (db.Clients.Any(x => x.Email == email && x.Id != idCourant))
        {
            ErrorText.Text = "Un client avec cet email existe déjà.";
            return;
        }

        Client entity;
        if (_id == null)
        {
            entity = new Client();
            db.Clients.Add(entity);
        }
        else
        {
            entity = db.Clients.Find(_id.Value)!;
        }

        entity.Nom = nom;
        entity.Prenom = prenom;
        entity.Email = email;
        entity.Telephone = NullIfEmpty(TelBox.Text);
        entity.CIN_Passeport = NullIfEmpty(CinBox.Text);
        entity.Adresse = NullIfEmpty(AdresseBox.Text);

        db.SaveChanges();
        Log.Information("Client enregistre : {Email}", entity.Email);
        DialogResult = true;
    }
}
