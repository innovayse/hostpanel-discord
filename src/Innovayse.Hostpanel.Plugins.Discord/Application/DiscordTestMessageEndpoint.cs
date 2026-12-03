using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Discord.Application;

/// <summary>
/// The admin's connection test: posts one real test message to the configured channel. The body is ignored, so the
/// route can never be turned into a way to post to another webhook. The answer never holds the webhook address or a
/// Discord response body.
/// </summary>
public sealed class DiscordTestMessageEndpoint
{
    /// <summary>Posts the message.</summary>
    private readonly DiscordNotifier _notifier;

    /// <summary>Initializes a new instance of the <see cref="DiscordTestMessageEndpoint"/> class.</summary>
    /// <param name="notifier">Posts the message.</param>
    public DiscordTestMessageEndpoint(DiscordNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(notifier);
        _notifier = notifier;
    }

    /// <summary>Handles one test request.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A JSON reply with the message id when Discord posted the message; otherwise a problem: <c>discord_busy</c> (503)
    /// or <c>discord_refused</c> (502).
    /// </returns>
    public async Task<PluginReply> HandleAsync(CancellationToken ct)
    {
        try
        {
            var sent = await _notifier.SendTestAsync(ct);
            return PluginReply.Json(new { sent = true, messageId = sent.Id });
        }
        catch (DiscordApiException ex) when (ex.Kind is DiscordFailureKind.RateLimited or DiscordFailureKind.Unavailable)
        {
            return PluginReply.Problem((int)HttpStatusCode.ServiceUnavailable, "discord_busy", ex.Message);
        }
        catch (DiscordApiException ex)
        {
            return PluginReply.Problem((int)HttpStatusCode.BadGateway, "discord_refused", ex.Message);
        }
    }
}
