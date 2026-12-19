using System.Text;

namespace OnlineSinavPortali.Helpers;

/// <summary>
/// Excel'de (Türkçe yerel ayar) doğru açılan CSV: ayırıcı ";", UTF-8 BOM.
/// Formül enjeksiyonuna karşı "=", "+", "-", "@" ile başlayan metin hücrelerinin başına ' eklenir.
/// </summary>
public static class CsvWriter
{
    public const char Separator = ';';

    public static byte[] Build(IEnumerable<string> header, IEnumerable<IEnumerable<string?>> rows)
    {
        var sb = new StringBuilder();
        AppendRow(sb, header);
        foreach (var row in rows) AppendRow(sb, row);

        // Preamble = BOM: Excel UTF-8'i (Türkçe karakterler) buna bakarak tanır.
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(sb.ToString())).ToArray();
    }

    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;

        var needsQuotes = value.Contains(Separator) || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        return needsQuotes ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    private static void AppendRow(StringBuilder sb, IEnumerable<string?> cells) =>
        sb.Append(string.Join(Separator, cells.Select(Escape))).Append("\r\n");
}
