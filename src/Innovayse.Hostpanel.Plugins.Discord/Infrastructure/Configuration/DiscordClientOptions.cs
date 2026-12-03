using Innovayse.Hostpanel.Plugins.Discord.Domain;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;

/// <summary>
/// How the plugin reaches Discord: the webhook and the name to post under. A class and not a record, so no generated
/// <c>ToString</c> can ever print the webhook token.
/// </summary>
public sealed class DiscordClientOptions
{
    /// <summary>Initializes a new instance of the <see cref="DiscordClientOptions"/> class.</summary>
    /// <param name="webhook">The webhook.</param>
    /// <param name="username">The name to post under, or <see langword="null"/> for the webhook's own name.</param>
    public DiscordClientOptions(DiscordWebhook webhook, string? username)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        Webhook = webhook;
        Username = username;
    }

    /// <summary>Gets the webhook; its token is never logged or returned.</summary>
    public DiscordWebhook Webhook { get; }

    /// <summary>Gets the name to post under, or <see langword="null"/> for the webhook's own name.</summary>
    public string? Username { get; }
}
