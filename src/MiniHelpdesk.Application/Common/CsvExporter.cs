using System.Text;

namespace MiniHelpdesk.Application.Common;

public static class CsvExporter
{
    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>
    /// Escapes a CSV cell according to RFC 4180 and mitigates CSV formula injection
    /// (DDE / spreadsheet formula execution) by prefixing dangerous leading characters with a single quote.
    /// </summary>
    public static string EscapeCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = value;
        var trimmedStart = sanitized.TrimStart(' ');
        if (trimmedStart.Length > 0 && FormulaTriggerChars.Contains(trimmedStart[0]))
        {
            sanitized = "'" + sanitized;
        }

        var mustQuote = sanitized.Contains(',') ||
                        sanitized.Contains('"') ||
                        sanitized.Contains('\n') ||
                        sanitized.Contains('\r') ||
                        sanitized.StartsWith('\'');

        if (!mustQuote)
        {
            return sanitized;
        }

        return $"\"{sanitized.Replace("\"", "\"\"")}\"";
    }

    public static byte[] BuildCsv<T>(
        IEnumerable<string> headers,
        IEnumerable<T> rows,
        Func<T, IEnumerable<string?>> rowSelector)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers.Select(EscapeCell)));

        foreach (var row in rows)
        {
            var cells = rowSelector(row).Select(EscapeCell);
            sb.AppendLine(string.Join(",", cells));
        }

        // UTF-8 with BOM ensures Excel opens UTF-8 / Vietnamese characters cleanly
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }
}
