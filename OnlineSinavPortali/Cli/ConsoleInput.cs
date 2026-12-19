using System.Text;

namespace OnlineSinavPortali.Cli;

/// <summary>Komut satırı araçları (create-admin, seed-demo) için ortak girdi yardımcıları.</summary>
public static class ConsoleInput
{
    /// <summary>
    /// Terminalde karakterleri ekrana yansıtmadan okur; yönlendirilmiş girdide satır okur.
    /// Parola komut satırı argümanı olarak ALINMAZ (kabuk geçmişine düşmesin diye).
    /// </summary>
    public static string ReadSecret(string prompt)
    {
        Console.Write(prompt);

        if (Console.IsInputRedirected)
        {
            var line = Console.ReadLine() ?? string.Empty;
            Console.WriteLine();
            return line;
        }

        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0) sb.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                sb.Append(key.KeyChar);
            }
        }
        Console.WriteLine();
        return sb.ToString();
    }
}
