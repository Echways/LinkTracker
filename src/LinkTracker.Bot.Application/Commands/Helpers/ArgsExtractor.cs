namespace LinkTracker.Bot.Application.Commands.Helpers;

public static class ArgsExtractor
{
    public static string ExtractArgs(string text)
    {
        var trimmed = text.Trim();

        var parts = trimmed.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 ? parts[1] : string.Empty;
    }
}