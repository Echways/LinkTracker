using Telegram.Bot;
using Telegram.Bot.Polling;

namespace LinkTracker.Bot.Presentation.Telegram.Updates;

public sealed class UpdateReceiver(UpdateMapper updateMapper)
{
    public Task RunAsync(ITelegramBotClient botClient, ReceiverOptions receiverOptions, CancellationToken ct, string? username = null)
    {
        return botClient.ReceiveAsync(
            (client, update, token) => updateMapper.HandleUpdateAsync(client, update, token, username),
            updateMapper.HandleErrorAsync,
            receiverOptions,
            ct
        );
    }
}