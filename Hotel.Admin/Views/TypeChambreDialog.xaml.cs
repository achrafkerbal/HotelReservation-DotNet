using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Microsoft.EntityFrameworkCore;
using Hotel.Admin.Services;
using Hotel.Data.Models;
using Serilog;

namespace Hotel.Admin.Views;

public partial class TypeChambreDialog : Window
{
    private readonly int? _id;
    private string? _pendingPhoto;   // fichier choisi, copie dans le site a l'enregistrement

    public TypeChambreDialog(TypeChambre? t = null)
    {
        InitializeComponent();

        if (t != null)
        {
            _id = t.Id;
            Title = "Modifier un type de chambre";
            LibelleBox.Text = t.Libelle;
            DescBox.Text = t.Description;
            CapaciteBox.Text = t.Capacite.ToString();
            TarifBox.Text = t.TarifNuit.ToString("0.00", CultureInfo.InvariantCulture);
            LoadCurrentPhoto(t.Id);
        }
        else
        {
            Title = "Ajouter un type de chambre";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        if (string.IsNullOrWhiteSpace(LibelleBox.Text))
        {
            ErrorText.Text = "Le libellé est obligatoire.";
            return;
        }
        if (!int.TryParse(CapaciteBox.Text.Trim(), out var capacite) || capacite <= 0)
        {
            ErrorText.Text = "La capacité doit être un entier supérieur à 0.";
            return;
        }
        // accepte 450.50 ou 450,50
        var tarifText = TarifBox.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(tarifText, NumberStyles.Number, CultureInfo.InvariantCulture, out var tarif) || tarif < 0)
        {
            ErrorText.Text = "Le tarif doit être un nombre positif.";
            return;
        }

        using var db = Db.Create();
        TypeChambre entity;
        if (_id == null)
        {
            entity = new TypeChambre();
            db.TypesChambre.Add(entity);
        }
        else
        {
            entity = db.TypesChambre.Find(_id.Value)!;
        }

        entity.Libelle = LibelleBox.Text.Trim();
        entity.Description = string.IsNullOrWhiteSpace(DescBox.Text) ? null : DescBox.Text.Trim();
        entity.Capacite = capacite;
        entity.TarifNuit = tarif;

        db.SaveChanges();

        // Photo : copiee dans Hotel.Web/wwwroot/img/rooms puis enregistree dans ImagesTypeChambre
        if (_pendingPhoto != null)
        {
            string? webPath = null;
            try
            {
                webPath = ImageService.SaveRoomImage(_pendingPhoto, entity.Libelle);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Echec de la copie de la photo");
            }

            if (webPath == null)
            {
                MessageBox.Show("Le type est enregistré, mais la photo n'a pas pu être copiée : le dossier du site web (Hotel.Web\\wwwroot) est introuvable.\n\n" +
                                "Indiquez son chemin dans appsettings.json (section Paths, clé WebRoot) puis réessayez.",
                    "Photo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                foreach (var old in db.ImagesTypeChambre.Where(i => i.TypeChambreId == entity.Id))
                    old.EstPrincipale = false;
                db.ImagesTypeChambre.Add(new ImageTypeChambre { TypeChambreId = entity.Id, Chemin = webPath, EstPrincipale = true });
                db.SaveChanges();
                Log.Information("Photo ajoutee au type {Libelle} : {Chemin}", entity.Libelle, webPath);
            }
        }

        Log.Information("Type de chambre enregistre : {Libelle} ({Tarif} MAD)", entity.Libelle, entity.TarifNuit);
        DialogResult = true;
    }

    private void LoadCurrentPhoto(int typeId)
    {
        try
        {
            using var db = Db.Create();
            var img = db.ImagesTypeChambre.Where(i => i.TypeChambreId == typeId)
                .OrderByDescending(i => i.EstPrincipale).ThenByDescending(i => i.Id).FirstOrDefault();
            if (img == null) return;
            var disk = ImageService.ResolveDiskPath(img.Chemin);
            if (disk != null)
            {
                ShowPreview(disk);
                PhotoName.Text = Path.GetFileName(disk);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Apercu de la photo impossible");
        }
    }

    private void ShowPreview(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;   // ne garde pas le fichier verrouille
        bmp.UriSource = new Uri(path);
        bmp.EndInit();
        bmp.Freeze();
        PhotoPreview.Source = bmp;
        PhotoHint.Visibility = Visibility.Collapsed;
    }

    private void ChoosePhoto_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choisir une photo",
            Filter = "Images (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp"
        };
        if (dlg.ShowDialog() != true) return;

        var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
        if (!ImageService.AllowedExtensions.Contains(ext))
        {
            ErrorText.Text = "Format non pris en charge (jpg, png ou webp).";
            return;
        }
        if (new FileInfo(dlg.FileName).Length > 5 * 1024 * 1024)
        {
            ErrorText.Text = "La photo dépasse 5 Mo : choisissez une image plus légère.";
            return;
        }

        try
        {
            ShowPreview(dlg.FileName);
        }
        catch
        {
            ErrorText.Text = "Impossible d'afficher cette image.";
            return;
        }
        ErrorText.Text = "";
        _pendingPhoto = dlg.FileName;
        PhotoName.Text = Path.GetFileName(dlg.FileName);
    }
}
