using Innovayse.Hostpanel.Plugins.Discord.Domain;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;

/// <summary>Where Discord's HTTP API lives and the limits of a call to it.</summary>
public static class DiscordEndpoint
{
    /// <summary>The versioned API base every call goes to, whichever allowed host the operator's address named.</summary>
    public static readonly Uri BaseAddress = new("https://discord.com/api/v10/");

    /// <summary>How long one call may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The largest answer read, in bytes.</summary>
    public const int MaxAnswerBytes = 64 * 1024;

    /// <summary>
    /// Gives the address that executes the webhook. <c>wait=true</c> makes Discord answer only once the message is
    /// posted, with the message, so a success is a confirmed post.
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    /// <returns>The absolute address.</returns>
    public static Uri Execute(DiscordWebhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        return new Uri(Webhook(webhook) + "?wait=true");
    }

    /// <summary>Gives the address of the webhook with its token.</summary>
    /// <param name="webhook">The webhook.</param>
    /// <returns>The absolute address.</returns>
    public static Uri Webhook(DiscordWebhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        return new Uri(BaseAddress, $"webhooks/{webhook.Id}/{webhook.Token}");
    }
}
