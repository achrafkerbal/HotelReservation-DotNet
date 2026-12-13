namespace Hotel.Data.Models;

public class Role
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public List<Utilisateur> Utilisateurs { get; set; } = new();
}

public class Utilisateur
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string MotDePasseHash { get; set; } = "";
    public int RoleId { get; set; }
    public Role? Role { get; set; }
    public bool Actif { get; set; } = true;
    public DateTime DateCreation { get; set; } = DateTime.Now;
}

public class Client
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Telephone { get; set; }
    public string? CIN_Passeport { get; set; }
    public string? Adresse { get; set; }
    public string? MotDePasseHash { get; set; }
    public DateTime DateCreation { get; set; } = DateTime.Now;
    public List<Reservation> Reservations { get; set; } = new();
}

public class TypeChambre
{
    public int Id { get; set; }
    public string Libelle { get; set; } = "";
    public string? Description { get; set; }
    public int Capacite { get; set; }
    public decimal TarifNuit { get; set; }
    public List<ImageTypeChambre> Images { get; set; } = new();
    public List<Chambre> Chambres { get; set; } = new();
}

public class ImageTypeChambre
{
    public int Id { get; set; }
    public int TypeChambreId { get; set; }
    public TypeChambre? TypeChambre { get; set; }
    public string Chemin { get; set; } = "";
    public bool EstPrincipale { get; set; }
}

public class Chambre
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public int Etage { get; set; }
    public int TypeChambreId { get; set; }
    public TypeChambre? TypeChambre { get; set; }
    public string Statut { get; set; } = "Disponible";   // Disponible, Occupee, Maintenance
    public List<Reservation> Reservations { get; set; } = new();
}

public class Reservation
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public int ClientId { get; set; }
    public Client? Client { get; set; }
    public int ChambreId { get; set; }
    public Chambre? Chambre { get; set; }
    public DateTime DateArrivee { get; set; }
    public DateTime DateDepart { get; set; }
    public int NbPersonnes { get; set; }
    public decimal MontantTotal { get; set; }
    public string Statut { get; set; } = "EnAttente";    // EnAttente, Confirmee, Annulee, Terminee
    public string Source { get; set; } = "BackOffice";   // BackOffice, FrontOffice
    public int? CreeParUtilisateurId { get; set; }
    public Utilisateur? CreeParUtilisateur { get; set; }
    public DateTime DateCreation { get; set; } = DateTime.Now;
    public List<Paiement> Paiements { get; set; } = new();
}

public class Paiement
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public decimal Montant { get; set; }
    public string Mode { get; set; } = "Especes";        // Especes, Carte, Virement
    public DateTime DatePaiement { get; set; } = DateTime.Now;
    public string Statut { get; set; } = "Valide";
}

public class Alerte
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public string Message { get; set; } = "";
    public int? ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public bool Lue { get; set; }
    public DateTime DateCreation { get; set; } = DateTime.Now;
}
