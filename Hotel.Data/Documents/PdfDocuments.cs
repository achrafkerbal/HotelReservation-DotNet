using System.Globalization;
using Hotel.Data.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Hotel.Data.Documents;

/// <summary>
/// Documents PDF partages par le back-office et le site web :
///  - Voucher : bon de reservation avec QR code
///  - Receipt : recu de paiement
/// Bibliotheques : QuestPDF (licence Community, gratuite pour un projet etudiant) et QRCoder (MIT).
/// Les reservations doivent etre chargees avec Client, Paiements et Chambre.TypeChambre.
/// </summary>
public static class PdfDocuments
{
    private const string Navy = "#0B1730";
    private const string Gold = "#D4A24C";
    private const string Muted = "#6B7280";
    private const string LineColor = "#E5E7EB";

    static PdfDocuments()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    // ================== QR CODE ==================
    /// <summary>Genere une image PNG de QR code pour le texte donne.</summary>
    public static byte[] QrPng(string text, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    /// <summary>Contenu lu par un lecteur de QR code : permet de retrouver la reservation a la reception.</summary>
    public static string QrContent(Reservation r) =>
        $"HOTEL|{r.Reference}|{r.Client?.Prenom} {r.Client?.Nom}|{r.DateArrivee:yyyy-MM-dd}|{r.DateDepart:yyyy-MM-dd}";

    // ================== OUTILS DE MISE EN FORME ==================
    // 1500 -> "1 500,00 DH" (espace normal : toutes les polices l'affichent)
    private static string Money(decimal v) =>
        v.ToString("#,##0.00", CultureInfo.InvariantCulture).Replace(",", " ").Replace(".", ",") + " DH";

    private static string StatutLabel(string s) => s switch
    {
        "EnAttente" => "En attente de validation",
        "Confirmee" => "Confirmée",
        "Annulee" => "Annulée",
        "Terminee" => "Terminée",
        _ => s
    };

    private static string ModeLabel(string m) => m switch
    {
        "Carte" => "Carte bancaire",
        "Especes" => "Espèces",
        "Virement" => "Virement",
        "Cheque" => "Chèque",
        _ => m
    };

    private static void Header(IContainer container, string title)
    {
        container.Background(Navy).Padding(18).Row(row =>
        {
            row.RelativeItem().Column(c =>
            {
                c.Item().Text("Gestion Hôtel").FontSize(20).Bold().FontColor("#FFFFFF");
                c.Item().Text("Réservations").FontSize(10).FontColor("#C7D2FE");
            });
            row.ConstantItem(220).AlignRight().AlignMiddle()
                .Text(title).FontSize(14).Bold().FontColor(Gold);
        });
    }

    private static void Footer(IContainer container, string message)
    {
        container.Column(c =>
        {
            c.Item().LineHorizontal(1).LineColor(LineColor);
            c.Item().PaddingTop(6).AlignCenter().Text(message).FontSize(9).FontColor(Muted);
        });
    }

    private static void Block(IContainer c, string title, params (string Label, string Value)[] lines)
    {
        c.Border(1).BorderColor(LineColor).Padding(12).Column(col =>
        {
            col.Spacing(4);
            col.Item().Text(title).FontSize(9).Bold().FontColor(Muted);
            foreach (var l in lines)
            {
                col.Item().Text(t =>
                {
                    t.Span(l.Label + " : ").FontColor(Muted);
                    t.Span(l.Value).SemiBold();
                });
            }
        });
    }

    private static IContainer HeaderCell(IContainer c) =>
        c.Background("#F3F4F6").Padding(7).DefaultTextStyle(x => x.SemiBold().FontSize(10));

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(LineColor).Padding(7);

    private static string ClientName(Reservation r) => $"{r.Client?.Prenom} {r.Client?.Nom}".Trim();
    private static string RoomText(Reservation r) => $"{r.Chambre?.TypeChambre?.Libelle} (n° {r.Chambre?.Numero})";
    private static string Phone(Reservation r) => string.IsNullOrWhiteSpace(r.Client?.Telephone) ? "-" : r.Client!.Telephone!;

    // ================== BON DE RESERVATION (VOUCHER) ==================
    public static byte[] Voucher(Reservation r)
    {
        var nuits = (r.DateDepart - r.DateArrivee).Days;
        var paye = r.Paiements.Where(p => p.Statut == "Valide").Sum(p => p.Montant);
        var reste = r.MontantTotal - paye;
        var qr = QrPng(QrContent(r));

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(t => t.FontSize(11).FontFamily("Arial").FontColor("#111827"));

                page.Header().Element(h => Header(h, "BON DE RÉSERVATION"));

                page.Content().PaddingVertical(22).Column(col =>
                {
                    col.Spacing(16);

                    // Reference + QR code
                    col.Item().Border(1).BorderColor(LineColor).Padding(16).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Spacing(6);
                            c.Item().Text("Référence de réservation").FontSize(10).FontColor(Muted);
                            c.Item().Text(r.Reference).FontSize(24).Bold().FontColor(Navy);
                            c.Item().Text(StatutLabel(r.Statut)).FontSize(13).Bold()
                                .FontColor(r.Statut == "Confirmee" || r.Statut == "Terminee" ? "#15803D"
                                         : r.Statut == "Annulee" ? "#B91C1C" : "#B45309");
                            c.Item().PaddingTop(6).Text("Présentez ce bon (imprimé ou sur téléphone) à la réception à votre arrivée.")
                                .FontSize(10).FontColor(Muted);
                        });
                        row.ConstantItem(120).Column(c =>
                        {
                            c.Item().Width(110).Height(110).Image(qr).FitArea();
                            c.Item().PaddingTop(2).AlignCenter().Text("Scannez à l'arrivée").FontSize(8).FontColor(Muted);
                        });
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(16);
                        row.RelativeItem().Element(c => Block(c, "CLIENT",
                            ("Nom", ClientName(r)),
                            ("Email", r.Client?.Email ?? ""),
                            ("Téléphone", Phone(r))));
                        row.RelativeItem().Element(c => Block(c, "CHAMBRE",
                            ("Type", r.Chambre?.TypeChambre?.Libelle ?? ""),
                            ("Numéro", r.Chambre?.Numero ?? ""),
                            ("Personnes", r.NbPersonnes.ToString())));
                    });

                    col.Item().Element(c => Block(c, "SÉJOUR",
                        ("Arrivée", r.DateArrivee.ToString("dddd dd/MM/yyyy", new CultureInfo("fr-FR"))),
                        ("Départ", r.DateDepart.ToString("dddd dd/MM/yyyy", new CultureInfo("fr-FR"))),
                        ("Durée", nuits + (nuits > 1 ? " nuits" : " nuit"))));

                    col.Item().AlignRight().Width(270).Column(t =>
                    {
                        t.Spacing(4);
                        t.Item().Row(x =>
                        {
                            x.RelativeItem().Text("Montant total").FontColor(Muted);
                            x.ConstantItem(110).AlignRight().Text(Money(r.MontantTotal)).SemiBold();
                        });
                        t.Item().Row(x =>
                        {
                            x.RelativeItem().Text("Déjà payé").FontColor(Muted);
                            x.ConstantItem(110).AlignRight().Text(Money(paye));
                        });
                        t.Item().Background("#FBF3E2").Padding(8).Row(x =>
                        {
                            x.RelativeItem().Text("Reste à payer").Bold();
                            x.ConstantItem(110).AlignRight().Text(Money(reste)).Bold();
                        });
                    });

                    col.Item().Text("Conditions : arrivée à partir de 14h00, départ avant 12h00. Pour toute modification ou annulation, contactez l'hôtel en indiquant votre référence.")
                        .FontSize(9).FontColor(Muted);
                });

                page.Footer().Element(f => Footer(f, "Ce bon de réservation est valable uniquement pour les dates indiquées. Merci de votre confiance."));
            });
        }).GeneratePdf();
    }

    // ================== RECU DE PAIEMENT ==================
    public static byte[] Receipt(Reservation r)
    {
        var paiements = r.Paiements.Where(p => p.Statut == "Valide").OrderBy(p => p.DatePaiement).ToList();
        var paye = paiements.Sum(p => p.Montant);
        var reste = r.MontantTotal - paye;
        var nuits = (r.DateDepart - r.DateArrivee).Days;
        var numero = $"REC-{r.Reference}-{(paiements.LastOrDefault()?.Id ?? 0):D4}";
        var dateEmission = DateTime.Now;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(t => t.FontSize(11).FontFamily("Arial").FontColor("#111827"));

                page.Header().Element(h => Header(h, "REÇU DE PAIEMENT"));

                page.Content().PaddingVertical(22).Column(col =>
                {
                    col.Spacing(16);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text(t =>
                        {
                            t.Span("Reçu n° ").FontColor(Muted);
                            t.Span(numero).SemiBold();
                        });
                        row.RelativeItem().AlignRight().Text(t =>
                        {
                            t.Span("Émis le ").FontColor(Muted);
                            t.Span(dateEmission.ToString("dd/MM/yyyy HH:mm")).SemiBold();
                        });
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(16);
                        row.RelativeItem().Element(c => Block(c, "CLIENT",
                            ("Nom", ClientName(r)),
                            ("Email", r.Client?.Email ?? ""),
                            ("Téléphone", Phone(r))));
                        row.RelativeItem().Element(c => Block(c, "RÉSERVATION",
                            ("Référence", r.Reference),
                            ("Statut", StatutLabel(r.Statut)),
                            ("Chambre", RoomText(r))));
                    });

                    col.Item().Element(c => Block(c, "SÉJOUR",
                        ("Arrivée", r.DateArrivee.ToString("dd/MM/yyyy")),
                        ("Départ", r.DateDepart.ToString("dd/MM/yyyy")),
                        ("Durée", nuits + (nuits > 1 ? " nuits" : " nuit")),
                        ("Personnes", r.NbPersonnes.ToString())));

                    col.Item().Text("Détail des paiements").FontSize(12).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Element(HeaderCell).Text("Date");
                            h.Cell().Element(HeaderCell).Text("Mode de paiement");
                            h.Cell().Element(HeaderCell).AlignRight().Text("Montant");
                        });
                        foreach (var p in paiements)
                        {
                            table.Cell().Element(BodyCell).Text(p.DatePaiement.ToString("dd/MM/yyyy HH:mm"));
                            table.Cell().Element(BodyCell).Text(ModeLabel(p.Mode));
                            table.Cell().Element(BodyCell).AlignRight().Text(Money(p.Montant));
                        }
                    });

                    col.Item().AlignRight().Width(270).Column(t =>
                    {
                        t.Spacing(4);
                        t.Item().Row(x =>
                        {
                            x.RelativeItem().Text("Montant total du séjour").FontColor(Muted);
                            x.ConstantItem(110).AlignRight().Text(Money(r.MontantTotal));
                        });
                        t.Item().Row(x =>
                        {
                            x.RelativeItem().Text("Total payé").FontColor(Muted);
                            x.ConstantItem(110).AlignRight().Text(Money(paye)).SemiBold();
                        });
                        t.Item().Background("#FBF3E2").Padding(8).Row(x =>
                        {
                            x.RelativeItem().Text("Reste à payer").Bold();
                            x.ConstantItem(110).AlignRight().Text(Money(reste)).Bold();
                        });
                    });

                    col.Item().AlignRight().Text(reste <= 0 ? "PAYÉ EN TOTALITÉ" : "PAIEMENT PARTIEL")
                        .FontSize(13).Bold().FontColor(reste <= 0 ? "#15803D" : "#B45309");
                });

                page.Footer().Element(f => Footer(f, "Ce reçu atteste des paiements enregistrés. Merci pour votre confiance."));
            });
        }).GeneratePdf();
    }
}
