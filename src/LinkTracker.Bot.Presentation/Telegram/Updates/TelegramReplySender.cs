using LinkTracker.Bot.Application.Models;
using Telegram.Bot;
using Telegram.Bot.Types.ReplyMarkups;

namespace LinkTracker.Bot.Presentation.Telegram.Updates;

public sealed class TelegramReplySender(ITelegramBotClient botClient)
{
    public async Task SendAsync(OutgoingMessage reply, CancellationToken ct)
    {
        var markup = BuildMarkup(reply.Buttons);

        var parts = TelegramText.Split(reply.Text).ToArray();
        for (var index = 0; index < parts.Length; index++)
        {
            var keyboard = index == parts.Length - 1 ? markup : null;
            if (index == 0 && reply.EditMessageId is { } messageId)
            {
                await botClient.EditMessageText(
                    reply.ChatId, messageId, parts[index], replyMarkup: keyboard, cancellationToken: ct);
            }
            else
            {
                await botClient.SendMessage(
                    reply.ChatId, parts[index], replyMarkup: keyboard, cancellationToken: ct);
            }
        }
    }

    private static InlineKeyboardMarkup? BuildMarkup(IReadOnlyList<MessageButton>? buttons)
    {
        if (buttons is not { Count: > 0 })
        {
            return null;
        }

        return new InlineKeyboardMarkup(
            buttons.Select(b => InlineKeyboardButton.WithCallbackData(b.Text, b.CallbackData)));
    }
}
