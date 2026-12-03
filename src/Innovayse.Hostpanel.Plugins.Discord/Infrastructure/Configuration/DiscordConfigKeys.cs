namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;

/// <summary>The keys of the settings declared in <c>plugin.json</c>, read as <c>integration:discord:{key}</c>.</summary>
public static class DiscordConfigKeys
{
    /// <summary>The channel webhook address, a secret setting: it holds the webhook token.</summary>
    public const string WebhookUrl = "webhook_url";

    /// <summary>The name messages are posted under; blank keeps the webhook's own name.</summary>
    public const string Username = "username";

    /// <summary>The template of a message.</summary>
    public const string MessageTemplate = "message_template";

    /// <summary>Gets every key the code reads.</summary>
    public static IReadOnlyList<string> All { get; } = [WebhookUrl, Username, MessageTemplate];
}
