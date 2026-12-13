using System.IO;
using System.Globalization;
using System.Text;

namespace Hotel.Admin.Services;

/// <summary>Copie les photos des types de chambre dans le dossier wwwroot/img/rooms du site web.</summary>
public static class ImageService
{
    public static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>Cherche Hotel.Web/wwwroot : d'abord appsettings.json (Paths:WebRoot), sinon en remontant depuis l'executable.</summary>
    public static string? FindWebRoot()
    {
        var configured = AppSettings.Get("Paths", "WebRoot");
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured)) return configured;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Hotel.Web", "wwwroot");
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }

    public static string Slug(string text)
    {
        var d = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }
        return sb.ToString().Trim('-');
    }

    /// <summary>Copie la photo et renvoie son chemin web (ex. /img/rooms/suite-20261207.jpg), ou null si le dossier du site est introuvable.</summary>
    public static string? SaveRoomImage(string sourceFile, string typeLibelle)
    {
        var root = FindWebRoot();
        if (root == null) return null;

        var folder = Path.Combine(root, "img", "rooms");
        Directory.CreateDirectory(folder);

        var ext = Path.GetExtension(sourceFile).ToLowerInvariant();
        var name = $"{Slug(typeLibelle)}-{DateTime.Now:yyyyMMddHHmmss}{ext}";
        File.Copy(sourceFile, Path.Combine(folder, name), true);
        return "/img/rooms/" + name;
    }

    /// <summary>Chemin disque d'une photo deja enregistree (pour l'apercu), ou null.</summary>
    public static string? ResolveDiskPath(string webPath)
    {
        var root = FindWebRoot();
        if (root == null || string.IsNullOrWhiteSpace(webPath)) return null;
        var path = Path.Combine(root, webPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? path : null;
    }
}
