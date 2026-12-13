-- =====================================================
-- Base de données : HotelReservationDB (SQL Server)
-- Projet : Application de réservation d'hôtel (.NET)
-- =====================================================
IF DB_ID('HotelReservationDB') IS NULL
    CREATE DATABASE HotelReservationDB;
GO
USE HotelReservationDB;
GO

-- ---------- Rôles et utilisateurs (employés / admins) ----------
CREATE TABLE Roles (
    Id INT IDENTITY PRIMARY KEY,
    Nom NVARCHAR(50) NOT NULL UNIQUE          -- Admin, Receptionniste, Comptable
);

CREATE TABLE Utilisateurs (
    Id INT IDENTITY PRIMARY KEY,
    Nom NVARCHAR(100) NOT NULL,
    Prenom NVARCHAR(100) NOT NULL,
    Email NVARCHAR(150) NOT NULL UNIQUE,
    MotDePasseHash NVARCHAR(256) NOT NULL,
    RoleId INT NOT NULL REFERENCES Roles(Id),
    Actif BIT NOT NULL DEFAULT 1,
    DateCreation DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

-- ---------- Clients (comptes front-office) ----------
CREATE TABLE Clients (
    Id INT IDENTITY PRIMARY KEY,
    Nom NVARCHAR(100) NOT NULL,
    Prenom NVARCHAR(100) NOT NULL,
    Email NVARCHAR(150) NOT NULL UNIQUE,
    Telephone NVARCHAR(30) NULL,
    CIN_Passeport NVARCHAR(30) NULL,
    Adresse NVARCHAR(250) NULL,
    MotDePasseHash NVARCHAR(256) NULL,         -- null si client créé par le back-office
    DateCreation DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

-- ---------- Types de chambres, images, chambres ----------
CREATE TABLE TypesChambre (
    Id INT IDENTITY PRIMARY KEY,
    Libelle NVARCHAR(100) NOT NULL,            -- Simple, Double, Suite...
    Description NVARCHAR(500) NULL,
    Capacite INT NOT NULL CHECK (Capacite > 0),
    TarifNuit DECIMAL(10,2) NOT NULL CHECK (TarifNuit >= 0)
);

CREATE TABLE ImagesTypeChambre (
    Id INT IDENTITY PRIMARY KEY,
    TypeChambreId INT NOT NULL REFERENCES TypesChambre(Id) ON DELETE CASCADE,
    Chemin NVARCHAR(300) NOT NULL,
    EstPrincipale BIT NOT NULL DEFAULT 0
);

CREATE TABLE Chambres (
    Id INT IDENTITY PRIMARY KEY,
    Numero NVARCHAR(10) NOT NULL UNIQUE,
    Etage INT NOT NULL,
    TypeChambreId INT NOT NULL REFERENCES TypesChambre(Id),
    Statut NVARCHAR(20) NOT NULL DEFAULT 'Disponible'
        CHECK (Statut IN ('Disponible','Occupee','Maintenance'))
);

-- ---------- Réservations ----------
CREATE TABLE Reservations (
    Id INT IDENTITY PRIMARY KEY,
    Reference NVARCHAR(30) NOT NULL UNIQUE,    -- ex : RES-20261201-0001 (encodée dans le QR Code)
    ClientId INT NOT NULL REFERENCES Clients(Id),
    ChambreId INT NOT NULL REFERENCES Chambres(Id),
    DateArrivee DATE NOT NULL,
    DateDepart DATE NOT NULL,
    NbPersonnes INT NOT NULL CHECK (NbPersonnes > 0),
    MontantTotal DECIMAL(10,2) NOT NULL,
    Statut NVARCHAR(20) NOT NULL DEFAULT 'EnAttente'
        CHECK (Statut IN ('EnAttente','Confirmee','Annulee','Terminee')),
    Source NVARCHAR(20) NOT NULL DEFAULT 'BackOffice'
        CHECK (Source IN ('BackOffice','FrontOffice')),
    CreeParUtilisateurId INT NULL REFERENCES Utilisateurs(Id),
    DateCreation DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Dates CHECK (DateDepart > DateArrivee)
);

-- ---------- Paiements ----------
CREATE TABLE Paiements (
    Id INT IDENTITY PRIMARY KEY,
    ReservationId INT NOT NULL REFERENCES Reservations(Id) ON DELETE CASCADE,
    Montant DECIMAL(10,2) NOT NULL CHECK (Montant > 0),
    Mode NVARCHAR(20) NOT NULL CHECK (Mode IN ('Especes','Carte','Virement')),
    DatePaiement DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Statut NVARCHAR(20) NOT NULL DEFAULT 'Valide'
);

-- ---------- Alertes et logs métier ----------
CREATE TABLE Alertes (
    Id INT IDENTITY PRIMARY KEY,
    Type NVARCHAR(50) NOT NULL,                -- ArriveeDemain, PaiementManquant, ...
    Message NVARCHAR(400) NOT NULL,
    ReservationId INT NULL REFERENCES Reservations(Id),
    Lue BIT NOT NULL DEFAULT 0,
    DateCreation DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

-- ---------- Index utiles (recherche et disponibilité) ----------
CREATE INDEX IX_Reservations_Chambre_Dates ON Reservations (ChambreId, DateArrivee, DateDepart);
CREATE INDEX IX_Reservations_Client ON Reservations (ClientId);
CREATE INDEX IX_Paiements_Reservation ON Paiements (ReservationId);
GO

-- ---------- Données initiales ----------
INSERT INTO Roles (Nom) VALUES ('Admin'), ('Receptionniste'), ('Comptable');

INSERT INTO TypesChambre (Libelle, Description, Capacite, TarifNuit) VALUES
 ('Simple', 'Chambre simple avec un lit', 1, 450),
 ('Double', 'Chambre double confortable', 2, 750),
 ('Suite',  'Suite avec salon', 4, 1500);

INSERT INTO Chambres (Numero, Etage, TypeChambreId) VALUES
 ('101',1,1),('102',1,1),('201',2,2),('202',2,2),('301',3,3);
GO

-- ---------- Requête de disponibilité (utilisée par l'application) ----------
-- Chambres libres entre @Arrivee et @Depart :
-- SELECT c.* FROM Chambres c
-- WHERE c.Statut <> 'Maintenance'
--   AND NOT EXISTS (
--     SELECT 1 FROM Reservations r
--     WHERE r.ChambreId = c.Id
--       AND r.Statut IN ('EnAttente','Confirmee')
--       AND r.DateArrivee < @Depart AND r.DateDepart > @Arrivee);
