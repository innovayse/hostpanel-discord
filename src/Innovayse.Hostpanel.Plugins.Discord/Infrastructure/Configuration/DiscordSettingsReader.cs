using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;

/// <summary>
/// Reads and checks the plugin settings. A setting that is missing or malformed is an
/// <see cref="InvalidOperationException"/> whose message names the setting and never its value.
/// </summary>
public sealed class DiscordSettingsReader
{
    /// <summary>The plugin id, the middle segment of every key.</summary>
    private const string PluginId = "discord";

    /// <summary>The configuration the host gave the plugin.</summary>
    private readonly IConfiguration _configuration;

    /// <summary>Initializes a new instance of the <see cref="DiscordSettingsReader"/> class.</summary>
    /// <param name="configuration">The configuration the host gave the plugin.</param>
    public DiscordSettingsReader(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _configuration = configuration;
    }

    /// <summary>Reads how the plugin reaches Discord.</summary>
    /// <returns>The client options.</returns>
    /// <exception cref="InvalidOperationException">The webhook address or the name is missing or malformed.</exception>
    public DiscordClientOptions ReadClient()
    {
        if (!DiscordWebhook.TryParse(Read(DiscordConfigKeys.WebhookUrl), out var webhook) || webhook is null)
        {
            throw Invalid("The webhook address is missing or is not an https://discord.com/api/webhooks/{id}/{token} address.");
        }

        var username = Read(DiscordConfigKeys.Username);
        if (username is not null && !WebhookUsername.IsValid(username))
        {
            throw Invalid($"The name is not 1 to {WebhookUsername.MaxLength} characters, or holds a word Discord refuses.");
        }

        return new DiscordClientOptions(webhook, username);
    }

    /// <summary>Reads the webhook address exactly as configured, so a message can never repeat it.</summary>
    /// <returns>The address, or <see langword="null"/> when it is not set.</returns>
    public string? ReadWebhookText()
    {
        return Read(DiscordConfigKeys.WebhookUrl);
    }

    /// <summary>Reads what the operator chose for the messages.</summary>
    /// <returns>The notification options.</returns>
    public NotificationOptions ReadNotifications()
    {
        return new NotificationOptions(Read(DiscordConfigKeys.MessageTemplate));
    }

    /// <summary>Builds the failure of a setting.</summary>
    /// <param name="message">What is wrong, without the value.</param>
    /// <returns>The exception.</returns>
    private static InvalidOperationException Invalid(string message)
    {
        return new InvalidOperationException("Discord: " + message);
    }

    /// <summary>Reads a setting, trimmed.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or <see langword="null"/> when it is not set or blank.</returns>
    private string? Read(string key)
    {
        var value = _configuration[$"integration:{PluginId}:{key}"];
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
