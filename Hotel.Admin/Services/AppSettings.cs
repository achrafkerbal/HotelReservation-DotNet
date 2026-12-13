using System.IO;
using System.Text.Json;

namespace Hotel.Admin.Services;

/// <summary>Lecture simple du fichier appsettings.json (copie a cote de l'executable).</summary>
public static class AppSettings
{
    private static readonly JsonElement? Root = Load();

    private static JsonElement? Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    private static JsonElement? Find(string section, string key)
    {
        if (Root is not JsonElement root) return null;
        if (!root.TryGetProperty(section, out var sec)) return null;
        if (!sec.TryGetProperty(key, out var val)) return null;
        return val;
    }

    public static string Get(string section, string key, string fallback = "")
    {
        var v = Find(section, key);
        return v is JsonElement e && e.ValueKind == JsonValueKind.String ? e.GetString() ?? fallback : fallback;
    }

    public static bool GetBool(string section, string key, bool fallback = false)
    {
        var v = Find(section, key);
        if (v is JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.True) return true;
            if (e.ValueKind == JsonValueKind.False) return false;
        }
        return fallback;
    }

    public static int GetInt(string section, string key, int fallback = 0)
    {
        var v = Find(section, key);
        return v is JsonElement e && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i) ? i : fallback;
    }
}
