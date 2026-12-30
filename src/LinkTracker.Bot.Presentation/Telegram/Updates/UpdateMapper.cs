using LinkTracker.Bot.Application.Dialogs.Abstractions;
using LinkTracker.Bot.Application.Routing;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Presentation.Telegram.Updates;

public sealed class UpdateMapper(
    UpdateRouter router,
    TelegramReplySender replySender,
    ILogger<UpdateMapper> logger)
{
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct, string? username = null)
    {
        var request = Map(update, username);
        if (request is null)
        {
            return;
        }

        if (request.CallbackQueryId is not null)
        {
            await botClient.AnswerCallbackQuery(request.CallbackQueryId, cancellationToken: ct);
        }

        var reply = await router.RouteAsync(request, ct);

        await replySender.SendAsync(reply, ct);
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken ct)
    {
        logger.LogError(exception, "Polling failed.");
        return Task.CompletedTask;
    }

    internal static BotRequest? Map(Update update, string? username)
    {
        if (update is { Type: UpdateType.Message, Message: { } msg })
        {
            var chatId = msg.Chat.Id;

            if (msg.Contact is { } contact)
            {
                return new BotRequest(
                    chatId,
                    BotRequestType.Contact,
                    Phone: contact.PhoneNumber
                );
            }

            if (string.IsNullOrWhiteSpace(msg.Text))
            {
                return null;
            }

            var text = msg.Text.Trim();

            if (!text.StartsWith('/'))
            {
                return new BotRequest(
                    chatId,
                    BotRequestType.Text,
                    text
                );
            }

            var token = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0];
            var suffix = token.IndexOf('@');
            if (suffix >= 0)
            {
                if (!string.Equals(token[(suffix + 1)..], username, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                text = text.Remove(suffix, token.Length - suffix);
                token = token[..suffix];
            }

            var cmd = token[1..];

            return new BotRequest(
                chatId,
                BotRequestType.Command,
                text,
                cmd
            );
        }

        if (update.Type != UpdateType.CallbackQuery || update.CallbackQuery is not { } cb)
        {
            return null;
        }

        {
            var chatId = cb.Message?.Chat.Id;
            if (chatId is null)
            {
                return null;
            }

            return new BotRequest(
                chatId.Value,
                BotRequestType.Callback,
                CallbackData: cb.Data,
                MessageId: cb.Message?.MessageId,
                CallbackQueryId: cb.Id
            );
        }
    }
}