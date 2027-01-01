using System.Text.RegularExpressions;

namespace VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;

public static class LogDisplay
{
    private static readonly Regex Credentials = new(
        """(?i)\b(authorization|proxy-authorization|x-api-key|api[_-]?key|access[_-]?token|refresh[_-]?token|token|password|client_secret|cookie|set-cookie)["']?[ \t]*[:=][ \t]*[^\r\n]*|\bbearer[ \t]+[^\s,;]+""",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    public static string Redact(string text)
    {
        return Credentials.Replace(text, "[redacted]");
    }
}
