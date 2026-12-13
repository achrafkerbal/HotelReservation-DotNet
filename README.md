# Gestion de réservations d'hôtel (.NET)

Application de gestion des réservations d'un hôtel, composée de deux parties qui partagent la même base SQL Server.

| Projet | Rôle | Technologie |
|---|---|---|
| `Hotel.Data` | Modèles et accès aux données (DbContext) | .NET 10, Entity Framework Core, SQL Server |
| `Hotel.Admin` | **Back-office** pour l'administration et le personnel | WPF (.NET 10) |
| `Hotel.Web` | **Front-office** pour les clients | ASP.NET Core MVC (.NET 10), QuestPDF + QRCoder (PDF, QR code) |
| `Database/HotelDB.sql` | Script de création de la base et données de départ | SQL Server |

## Fonctionnalités

**Back-office (WPF)** : authentification (mots de passe hachés avec BCrypt), gestion des utilisateurs, clients, types de chambres, chambres, réservations (disponibilité et montant calculés automatiquement) et paiements, alertes, tableau de bord, recherche / filtre / tri / pagination, fichiers logs (Serilog). Les réservations faites sur le site arrivent avec le statut *En attente* : l'administrateur les **vérifie et les confirme**.

**Front-office (web)** : création de compte, connexion, recherche de chambres par dates, réservation, paiement par carte (simulation, aucun numéro de carte conservé), **reçu de paiement en PDF** (téléchargé automatiquement après le paiement), suivi et annulation des réservations, envoi d'emails asynchrone (file d'attente + service d'arrière-plan), fichiers logs.

**Ajouts** : bon de réservation PDF avec QR code (site et back-office), emails du back-office à la confirmation / annulation (bon PDF en pièce jointe), import et export Excel / CSV (clients, chambres, réservations, paiements), photo de chaque type de chambre choisie depuis le back-office (copiée dans `Hotel.Web/wwwroot/img/rooms`). Fichiers d'exemple d'import : `Database/exemples/`.

Paquets NuGet ajoutés (restaurés automatiquement à la compilation) : QuestPDF, QRCoder, ClosedXML, MailKit, BCrypt.Net-Next, Serilog.

## Installation

1. **Prérequis** : Visual Studio 2026 (charges de travail *Développement .NET desktop* et *ASP.NET*), SQL Server (Express).
2. **Base de données** : ouvrir `Database/HotelDB.sql` dans SQL Server Management Studio et l'exécuter.
3. **Chaîne de connexion** : par défaut `Server=localhost\SQLEXPRESS;Database=HotelReservationDB;...`.
   - Back-office : `Hotel.Admin/Services/Db.cs`
   - Site web : `Hotel.Web/appsettings.json`
4. Ouvrir `HotelReservation.slnx` dans Visual Studio.
5. Clic droit sur la solution, **Configurer les projets de démarrage**, **Plusieurs projets de démarrage** : `Hotel.Admin` et `Hotel.Web` sur *Démarrer*. Puis **F5**.

## Comptes

- Back-office : `admin@hotel.com` / `Admin123!` (créé au premier lancement si la table est vide). **À changer.**
- Site web : chaque client crée son compte depuis la page *Créer un compte*.

## Emails

Par défaut `Smtp.Enabled = false` dans `Hotel.Web/appsettings.json` et `Hotel.Admin/appsettings.json` : les emails sont écrits dans les logs au lieu d'être envoyés. Pour les envoyer, renseigner `Host`, `Port`, `User`, `Password`, `FromEmail` puis passer `Enabled` à `true`.

## Logs

Les fichiers logs sont créés dans un dossier `logs` à côté de l'exécutable de chaque projet (un fichier par jour).

## GitHub

```
git init
git add .
git commit -m "Projet hotel reservation"
git branch -M main
git remote add origin https://github.com/<utilisateur>/<depot>.git
git push -u origin main
```
