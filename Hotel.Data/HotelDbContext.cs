using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Data;

public class HotelDbContext : DbContext
{
    public HotelDbContext(DbContextOptions<HotelDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<TypeChambre> TypesChambre => Set<TypeChambre>();
    public DbSet<ImageTypeChambre> ImagesTypeChambre => Set<ImageTypeChambre>();
    public DbSet<Chambre> Chambres => Set<Chambre>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Paiement> Paiements => Set<Paiement>();
    public DbSet<Alerte> Alertes => Set<Alerte>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Noms de tables identiques a ceux du script HotelDB.sql
        b.Entity<Role>().ToTable("Roles");
        b.Entity<Utilisateur>().ToTable("Utilisateurs");
        b.Entity<Client>().ToTable("Clients");
        b.Entity<TypeChambre>().ToTable("TypesChambre");
        b.Entity<ImageTypeChambre>().ToTable("ImagesTypeChambre");
        b.Entity<Chambre>().ToTable("Chambres");
        b.Entity<Reservation>().ToTable("Reservations");
        b.Entity<Paiement>().ToTable("Paiements");
        b.Entity<Alerte>().ToTable("Alertes");

        b.Entity<Utilisateur>().HasIndex(u => u.Email).IsUnique();
        b.Entity<Client>().HasIndex(c => c.Email).IsUnique();
        b.Entity<Chambre>().HasIndex(c => c.Numero).IsUnique();
        b.Entity<Reservation>().HasIndex(r => r.Reference).IsUnique();

        b.Entity<TypeChambre>().Property(t => t.TarifNuit).HasPrecision(10, 2);
        b.Entity<Reservation>().Property(r => r.MontantTotal).HasPrecision(10, 2);
        b.Entity<Paiement>().Property(p => p.Montant).HasPrecision(10, 2);

        b.Entity<Reservation>().Property(r => r.DateArrivee).HasColumnType("date");
        b.Entity<Reservation>().Property(r => r.DateDepart).HasColumnType("date");

        // Evite les cascades multiples (Utilisateur -> Reservation)
        b.Entity<Reservation>()
            .HasOne(r => r.CreeParUtilisateur).WithMany()
            .HasForeignKey(r => r.CreeParUtilisateurId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
