using System.ComponentModel.DataAnnotations;
using Hotel.Data.Models;
using Hotel.Web.Services;

namespace Hotel.Web.Models;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Nom")]
    public string Nom { get; set; } = "";

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Prénom")]
    public string Prenom { get; set; } = "";

    [Required(ErrorMessage = "L'email est obligatoire.")]
    [EmailAddress(ErrorMessage = "Email invalide.")]
    [StringLength(150)]
    [Display(Name = "Email")]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Numéro de téléphone invalide.")]
    [StringLength(30)]
    [Display(Name = "Téléphone")]
    public string? Telephone { get; set; }

    [StringLength(30)]
    [Display(Name = "CIN / Passeport")]
    public string? CIN_Passeport { get; set; }

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [MinLength(6, ErrorMessage = "Le mot de passe doit contenir au moins 6 caractères.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Veuillez confirmer le mot de passe.")]
    [Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmer le mot de passe")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required(ErrorMessage = "L'email est obligatoire.")]
    [EmailAddress(ErrorMessage = "Email invalide.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    [Display(Name = "Se souvenir de moi")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class SearchViewModel
{
    public DateTime Arrivee { get; set; }
    public DateTime Depart { get; set; }
    public int Personnes { get; set; } = 1;
    public int? TypeId { get; set; }
    public bool Searched { get; set; }
    public List<AvailableType> Resultats { get; set; } = new();
}

public class PayViewModel
{
    public int Id { get; set; }
    // Nullable : ces deux valeurs ne sont pas postees par le formulaire (sinon MVC les jugerait obligatoires)
    public string? Reference { get; set; }
    public decimal Reste { get; set; }

    [Required(ErrorMessage = "Le nom du titulaire est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Titulaire de la carte")]
    public string Titulaire { get; set; } = "";

    // Ces trois champs ne sont jamais renvoyés à la page ni enregistrés
    public string? Numero { get; set; }
    public string? Expiration { get; set; }
    public string? Cvv { get; set; }
}

public class ReviewViewModel
{
    public AvailableType Offre { get; set; } = null!;
    public DateTime Arrivee { get; set; }
    public DateTime Depart { get; set; }
    public int Personnes { get; set; }
}

public class MineViewModel
{
    public List<Reservation> Items { get; set; } = new();
    public string? Statut { get; set; }
    public string? Tri { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
}

public static class UiHelpers
{
    public static (string Label, string Css) Statut(string statut) => statut switch
    {
        "EnAttente" => ("En attente de validation", "warning text-dark"),
        "Confirmee" => ("Confirmée", "success"),
        "Annulee" => ("Annulée", "secondary"),
        "Terminee" => ("Terminée", "primary"),
        _ => (statut, "light text-dark")
    };

    public static string Message(string statut) => statut switch
    {
        "EnAttente" => "Votre demande a bien été reçue. Notre équipe la vérifie et la confirmera prochainement.",
        "Confirmee" => "Votre réservation est confirmée. Nous avons hâte de vous accueillir !",
        "Annulee" => "Cette réservation a été annulée.",
        "Terminee" => "Séjour terminé. Merci de votre confiance.",
        _ => ""
    };
}
