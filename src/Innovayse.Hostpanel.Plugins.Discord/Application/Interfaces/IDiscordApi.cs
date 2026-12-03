using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Discord.Application.Interfaces;

/// <summary>The calls the plugin makes to the configured Discord webhook.</summary>
public interface IDiscordApi
{
    /// <summary>
    /// Posts one message through the webhook, with every mention suppressed and no link preview, and waits for Discord
    /// to confirm it.
    /// </summary>
    /// <param name="content">The cleaned message content, at most 2000 characters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Discord posted.</returns>
    /// <exception cref="DiscordApiException">Discord refused the message, was busy, or the outcome is unknown.</exception>
    Task<SentMessage> ExecuteAsync(string content, CancellationToken ct);

    /// <summary>Reads the webhook with its token, which proves the address works without posting anything.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when Discord knows the webhook.</returns>
    /// <exception cref="DiscordApiException">Discord refused the webhook or could not be reached.</exception>
    Task CheckWebhookAsync(CancellationToken ct);
}
