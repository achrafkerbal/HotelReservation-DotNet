using System.Windows;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class ChambreDialog : Window
{
    private readonly int? _id;

    public ChambreDialog(Chambre? c = null)
    {
        InitializeComponent();

        using (var db = Db.Create())
        {
            TypeBox.ItemsSource = db.TypesChambre.OrderBy(t => t.Libelle).ToList();
        }
        StatutBox.ItemsSource = new[] { "Disponible", "Occupee", "Maintenance" };

        if (c != null)
        {
            _id = c.Id;
            Title = "Modifier une chambre";
            NumeroBox.Text = c.Numero;
            EtageBox.Text = c.Etage.ToString();
            TypeBox.SelectedValue = c.TypeChambreId;
            StatutBox.SelectedItem = c.Statut;
        }
        else
        {
            Title = "Ajouter une chambre";
            StatutBox.SelectedIndex = 0;
            if (TypeBox.Items.Count > 0) TypeBox.SelectedIndex = 0;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        var numero = NumeroBox.Text.Trim();
        if (numero.Length == 0)
        {
            ErrorText.Text = "Le numéro est obligatoire.";
            return;
        }
        if (!int.TryParse(EtageBox.Text.Trim(), out var etage))
        {
            ErrorText.Text = "L'étage doit être un nombre entier.";
            return;
        }
        if (TypeBox.SelectedValue is not int typeId)
        {
            ErrorText.Text = "Choisissez un type de chambre (créez-en un d'abord si la liste est vide).";
            return;
        }
        if (StatutBox.SelectedItem is not string statut)
        {
            ErrorText.Text = "Choisissez un statut.";
            return;
        }

        using var db = Db.Create();

        var idCourant = _id ?? 0;
        if (db.Chambres.Any(x => x.Numero == numero && x.Id != idCourant))
        {
            ErrorText.Text = $"Le numéro {numero} existe déjà.";
            return;
        }

        Chambre entity;
        if (_id == null)
        {
            entity = new Chambre();
            db.Chambres.Add(entity);
        }
        else
        {
            entity = db.Chambres.Find(_id.Value)!;
        }

        entity.Numero = numero;
        entity.Etage = etage;
        entity.TypeChambreId = typeId;
        entity.Statut = statut;

        db.SaveChanges();
        Log.Information("Chambre enregistree : {Numero} ({Statut})", entity.Numero, entity.Statut);
        DialogResult = true;
    }
}
