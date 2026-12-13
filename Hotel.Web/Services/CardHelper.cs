using System.Text.RegularExpressions;

namespace Hotel.Web.Services;

/// <summary>Controles de saisie d'une carte bancaire (simulation de paiement : rien n'est envoye a une banque).</summary>
public static class CardHelper
{
    public static string DigitsOnly(string? s) =>
        new string((s ?? "").Where(c => c is >= '0' and <= '9').ToArray());

    // Algorithme de Luhn : detecte les fautes de frappe dans le numero
    public static bool IsValidNumber(string digits)
    {
        if (digits.Length < 13 || digits.Length > 19) return false;
        int sum = 0;
        bool dbl = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int d = digits[i] - '0';
            if (dbl)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
            dbl = !dbl;
        }
        return sum % 10 == 0;
    }

    // Format MM/AA, date non depassee (valable jusqu'a la fin du mois indique)
    public static bool IsValidExpiry(string? s)
    {
        var m = Regex.Match((s ?? "").Trim(), @"^(0[1-9]|1[0-2])\s*/\s*(\d{2})$");
        if (!m.Success) return false;
        int month = int.Parse(m.Groups[1].Value);
        int year = 2000 + int.Parse(m.Groups[2].Value);
        var lastDay = new DateTime(year, month, 1).AddMonths(1).AddDays(-1);
        return lastDay >= DateTime.Today;
    }

    public static bool IsValidCvv(string? s) =>
        s != null && (s.Length == 3 || s.Length == 4) && s.All(c => c is >= '0' and <= '9');
}
