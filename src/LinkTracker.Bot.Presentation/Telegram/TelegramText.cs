namespace LinkTracker.Bot.Presentation.Telegram;

internal static class TelegramText
{
    private const int Limit = 4096;

    public static IEnumerable<string> Split(string text)
    {
        var start = 0;
        while (text.Length - start > Limit)
        {
            var end = start + Limit;
            var newline = text.LastIndexOf('\n', end - 1, Limit);
            if (newline >= start + Limit / 2)
            {
                end = newline + 1;
            }
            else if (char.IsHighSurrogate(text[end - 1]))
            {
                end--;
            }

            var part = text[start..end];
            if (!string.IsNullOrWhiteSpace(part))
            {
                yield return part;
            }

            start = end;
        }

        var tail = text[start..];
        if (!string.IsNullOrWhiteSpace(tail))
        {
            yield return tail;
        }
    }
}
