using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using Serilog;

namespace Hotel.Admin.Services;

/// <summary>Export (Excel .xlsx / CSV) et import (Excel / CSV) des donnees du back-office, ainsi que l'enregistrement des PDF.</summary>
public static class DataExchange
{
    private static readonly CultureInfo Fr = new("fr-FR");

    // =====================================================================
    //  EXPORT
    // =====================================================================
    public static void ExportClients()
    {
        using var db = Db.Create();
        var rows = db.Clients.OrderBy(c => c.Nom).ThenBy(c => c.Prenom).AsEnumerable()
            .Select(c => new object?[] { c.Id, c.Prenom, c.Nom, c.Email, c.Telephone, c.CIN_Passeport, c.Adresse, c.DateCreation })
            .ToList();
        Save("Clients", "Clients",
            new[] { "Id", "Prénom", "Nom", "Email", "Téléphone", "CIN/Passeport", "Adresse", "Date de création" }, rows);
    }

    public static void ExportChambres()
    {
        using var db = Db.Create();
        var rows = db.Chambres.Include(c => c.TypeChambre).OrderBy(c => c.Numero).AsEnumerable()
            .Select(c => new object?[] { c.Numero, c.Etage, c.TypeChambre?.Libelle, c.TypeChambre?.TarifNuit, c.Statut })
            .ToList();
        Save("Chambres", "Chambres", new[] { "Numéro", "Étage", "Type", "Tarif par nuit (DH)", "Statut" }, rows);
    }

    public static void ExportReservations()
    {
        using var db = Db.Create();
        var rows = db.Reservations
            .Include(r => r.Client)
            .Include(r => r.Paiements)
            .Include(r => r.Chambre!).ThenInclude(c => c.TypeChambre)
            .OrderByDescending(r => r.DateCreation).AsEnumerable()
            .Select(r => new object?[]
            {
                r.Reference, $"{r.Client?.Prenom} {r.Client?.Nom}", r.Client?.Email, r.Chambre?.Numero,
                r.Chambre?.TypeChambre?.Libelle, r.DateArrivee, r.DateDepart, (r.DateDepart - r.DateArrivee).Days,
                r.NbPersonnes, r.MontantTotal, r.Paiements.Where(p => p.Statut == "Valide").Sum(p => p.Montant),
                r.Statut, r.Source == "FrontOffice" ? "Web" : "Réception", r.DateCreation
            })
            .ToList();
        Save("Reservations", "Réservations",
            new[] { "Référence", "Client", "Email", "Chambre", "Type", "Arrivée", "Départ", "Nuits", "Personnes",
                    "Montant (DH)", "Payé (DH)", "Statut", "Source", "Créée le" }, rows);
    }

    public static void ExportPaiements()
    {
        using var db = Db.Create();
        var rows = db.Paiements
            .Include(p => p.Reservation!).ThenInclude(r => r.Client)
            .OrderByDescending(p => p.DatePaiement).AsEnumerable()
            .Select(p => new object?[]
            {
                p.Reservation?.Reference, $"{p.Reservation?.Client?.Prenom} {p.Reservation?.Client?.Nom}",
                p.Montant, p.Mode, p.DatePaiement, p.Statut
            })
            .ToList();
        Save("Paiements", "Paiements", new[] { "Réservation", "Client", "Montant (DH)", "Mode", "Date", "Statut" }, rows);
    }

    private static void Save(string fileName, string sheetTitle, string[] headers, List<object?[]> rows)
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"{fileName}_{DateTime.Now:yyyyMMdd}",
            Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv",
            DefaultExt = ".xlsx",
            Title = "Exporter " + sheetTitle
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                WriteCsv(dlg.FileName, headers, rows);
            else
                WriteXlsx(dlg.FileName, sheetTitle, headers, rows);

            Log.Information("Export {Titre} : {N} ligne(s) -> {Fichier}", sheetTitle, rows.Count, dlg.FileName);
            MessageBox.Show($"Export terminé : {rows.Count} ligne(s).\n\n{dlg.FileName}", "Export",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (IOException)
        {
            MessageBox.Show("Impossible d'écrire le fichier. Il est peut-être ouvert dans Excel : fermez-le puis réessayez.",
                "Export", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Echec de l'export {Titre}", sheetTitle);
            MessageBox.Show("L'export a échoué : " + ex.Message, "Export", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void WriteXlsx(string path, string sheetTitle, string[] headers, List<object?[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetTitle);

        for (int c = 0; c < headers.Length; c++)
            ws.Cell(1, c + 1).Value = headers[c];

        var head = ws.Range(1, 1, 1, headers.Length);
        head.Style.Font.Bold = true;
        head.Style.Font.FontColor = XLColor.White;
        head.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B1730");

        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < headers.Length; c++)
            {
                var v = rows[r][c];
                if (v == null) continue;
                var cell = ws.Cell(r + 2, c + 1);
                cell.Value = XLCellValue.FromObject(v);
                if (v is DateTime) cell.Style.DateFormat.Format = "dd/mm/yyyy";
            }
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        wb.SaveAs(path);
    }

    private static void WriteCsv(string path, string[] headers, List<object?[]> rows)
    {
        // separateur ";" et BOM UTF-8 : s'ouvre correctement dans Excel en francais
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", headers.Select(CsvEscape)));
        foreach (var row in rows)
            sb.AppendLine(string.Join(";", row.Select(v => CsvEscape(CsvText(v)))));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string CsvText(object? v) => v switch
    {
        null => "",
        DateTime d => d.ToString("dd/MM/yyyy", Fr),
        decimal m => m.ToString("0.00", Fr),
        double db => db.ToString("0.00", Fr),
        _ => v.ToString() ?? ""
    };

    private static string CsvEscape(string s) =>
        s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    // =====================================================================
    //  IMPORT
    // =====================================================================
    private static string Normalize(string header)
    {
        var d = header.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    private static string Cell(Dictionary<string, string> row, params string[] aliases)
    {
        foreach (var a in aliases)
            if (row.TryGetValue(a, out var v) && !string.IsNullOrWhiteSpace(v)) return v.Trim();
        return "";
    }

    /// <summary>Choisit un fichier Excel/CSV et le lit. Renvoie null si l'utilisateur annule ou si la lecture echoue.</summary>
    private static List<Dictionary<string, string>>? ReadTable(string title)
    {
        var dlg = new OpenFileDialog
        {
            Title = title,
            Filter = "Excel ou CSV (*.xlsx;*.csv)|*.xlsx;*.csv"
        };
        if (dlg.ShowDialog() != true) return null;

        try
        {
            var grid = dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                ? ReadCsv(dlg.FileName)
                : ReadXlsx(dlg.FileName);

            if (grid.Count < 2)
            {
                MessageBox.Show("Le fichier ne contient pas de données (il faut une ligne d'en-tête puis au moins une ligne).",
                    "Import", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }

            var headers = grid[0].Select(Normalize).ToList();
            var result = new List<Dictionary<string, string>>();
            for (int i = 1; i < grid.Count; i++)
            {
                if (grid[i].All(string.IsNullOrWhiteSpace)) continue;
                var dict = new Dictionary<string, string>();
                for (int c = 0; c < headers.Count && c < grid[i].Count; c++)
                    if (headers[c].Length > 0) dict[headers[c]] = grid[i][c];
                dict["__ligne"] = (i + 1).ToString();
                result.Add(dict);
            }
            return result;
        }
        catch (IOException)
        {
            MessageBox.Show("Impossible de lire le fichier. Il est peut-être ouvert dans Excel : fermez-le puis réessayez.",
                "Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Echec de la lecture du fichier d'import");
            MessageBox.Show("Fichier illisible : " + ex.Message, "Import", MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
    }

    private static List<List<string>> ReadXlsx(string path)
    {
        var grid = new List<List<string>>();
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheet(1);
        var used = ws.RangeUsed();
        if (used == null) return grid;

        int firstRow = used.FirstRow().RowNumber();
        int lastRow = used.LastRow().RowNumber();
        int firstCol = used.FirstColumn().ColumnNumber();
        int lastCol = used.LastColumn().ColumnNumber();

        for (int r = firstRow; r <= lastRow; r++)
        {
            var line = new List<string>();
            for (int c = firstCol; c <= lastCol; c++)
                line.Add(ws.Cell(r, c).GetString());
            grid.Add(line);
        }
        return grid;
    }

    private static List<List<string>> ReadCsv(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8);
        var firstLine = text.Split('\n')[0];
        char sep = firstLine.Count(ch => ch == ';') >= firstLine.Count(ch => ch == ',') ? ';' : ',';

        var grid = new List<List<string>>();
        var line = new List<string>();
        var cur = new StringBuilder();
        bool quoted = false;

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                    else quoted = false;
                }
                else cur.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == sep) { line.Add(cur.ToString()); cur.Clear(); }
            else if (ch == '\n')
            {
                line.Add(cur.ToString().TrimEnd('\r')); cur.Clear();
                grid.Add(line); line = new List<string>();
            }
            else cur.Append(ch);
        }
        if (cur.Length > 0 || line.Count > 0)
        {
            line.Add(cur.ToString().TrimEnd('\r'));
            grid.Add(line);
        }
        return grid;
    }

    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    private static void ShowReport(string what, int imported, List<string> ignored)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{imported} {what} importé(s), {ignored.Count} ignoré(s).");
        if (ignored.Count > 0)
        {
            sb.AppendLine();
            foreach (var msg in ignored.Take(12)) sb.AppendLine("• " + msg);
            if (ignored.Count > 12) sb.AppendLine($"… et {ignored.Count - 12} autre(s).");
        }
        Log.Information("Import {Quoi} : {Ok} importe(s), {Ko} ignore(s)", what, imported, ignored.Count);
        MessageBox.Show(sb.ToString(), "Import terminé", MessageBoxButton.OK,
            ignored.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    /// <summary>Colonnes attendues : Prénom, Nom, Email (obligatoires) ; Téléphone, CIN/Passeport, Adresse (facultatives).</summary>
    public static bool ImportClients()
    {
        var rows = ReadTable("Importer des clients (Excel ou CSV)");
        if (rows == null) return false;

        using var db = Db.Create();
        var existing = new HashSet<string>(db.Clients.Select(c => c.Email.ToLower()));
        int imported = 0;
        var ignored = new List<string>();

        foreach (var row in rows)
        {
            var ligne = row["__ligne"];
            var prenom = Cell(row, "prenom", "firstname");
            var nom = Cell(row, "nom", "lastname");
            var email = Cell(row, "email", "mail", "courriel");

            if (prenom.Length == 0 || nom.Length == 0 || email.Length == 0)
            {
                ignored.Add($"ligne {ligne} : prénom, nom et email sont obligatoires");
                continue;
            }
            if (!EmailRegex.IsMatch(email))
            {
                ignored.Add($"ligne {ligne} : email invalide ({email})");
                continue;
            }
            if (!existing.Add(email.ToLower()))
            {
                ignored.Add($"ligne {ligne} : email déjà existant ({email})");
                continue;
            }

            var tel = Cell(row, "telephone", "tel", "phone");
            var cin = Cell(row, "cin", "cinpasseport", "passeport");
            var adr = Cell(row, "adresse", "address");
            db.Clients.Add(new Hotel.Data.Models.Client
            {
                Prenom = prenom,
                Nom = nom,
                Email = email,
                Telephone = tel.Length == 0 ? null : tel,
                CIN_Passeport = cin.Length == 0 ? null : cin,
                Adresse = adr.Length == 0 ? null : adr
            });
            imported++;
        }

        db.SaveChanges();
        ShowReport("client", imported, ignored);
        return imported > 0;
    }

    /// <summary>Colonnes attendues : Numéro, Étage, Type (libellé d'un type existant) ; Statut facultatif (Disponible, Maintenance).</summary>
    public static bool ImportChambres()
    {
        var rows = ReadTable("Importer des chambres (Excel ou CSV)");
        if (rows == null) return false;

        using var db = Db.Create();
        var types = db.TypesChambre.ToList();
        var numeros = new HashSet<string>(db.Chambres.Select(c => c.Numero.ToLower()));
        int imported = 0;
        var ignored = new List<string>();

        foreach (var row in rows)
        {
            var ligne = row["__ligne"];
            var numero = Cell(row, "numero", "num", "chambre");
            var etageText = Cell(row, "etage", "floor");
            var typeText = Cell(row, "type", "typechambre", "categorie");
            var statut = Cell(row, "statut", "status");

            if (numero.Length == 0 || typeText.Length == 0)
            {
                ignored.Add($"ligne {ligne} : numéro et type sont obligatoires");
                continue;
            }
            int etage = 0;
            if (etageText.Length > 0 && !int.TryParse(etageText, out etage))
            {
                ignored.Add($"ligne {ligne} : étage invalide ({etageText})");
                continue;
            }
            var type = types.FirstOrDefault(t => t.Libelle.Equals(typeText, StringComparison.OrdinalIgnoreCase));
            if (type == null)
            {
                ignored.Add($"ligne {ligne} : type inconnu « {typeText} » (créez-le d'abord dans « Types de chambres »)");
                continue;
            }
            if (!numeros.Add(numero.ToLower()))
            {
                ignored.Add($"ligne {ligne} : numéro déjà existant ({numero})");
                continue;
            }

            if (statut.Length == 0) statut = "Disponible";
            else if (statut.Equals("maintenance", StringComparison.OrdinalIgnoreCase)) statut = "Maintenance";
            else statut = "Disponible";

            db.Chambres.Add(new Hotel.Data.Models.Chambre
            {
                Numero = numero,
                Etage = etage,
                TypeChambreId = type.Id,
                Statut = statut
            });
            imported++;
        }

        db.SaveChanges();
        ShowReport("chambre", imported, ignored);
        return imported > 0;
    }

    // =====================================================================
    //  PDF : enregistrer puis ouvrir
    // =====================================================================
    public static void SavePdf(string fileName, byte[] data)
    {
        var dlg = new SaveFileDialog { FileName = fileName, Filter = "PDF (*.pdf)|*.pdf", DefaultExt = ".pdf" };
        if (dlg.ShowDialog() != true) return;

        try
        {
            File.WriteAllBytes(dlg.FileName, data);
            Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
        catch (IOException)
        {
            MessageBox.Show("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.",
                "PDF", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Echec de l'enregistrement du PDF");
            MessageBox.Show("Échec : " + ex.Message, "PDF", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
