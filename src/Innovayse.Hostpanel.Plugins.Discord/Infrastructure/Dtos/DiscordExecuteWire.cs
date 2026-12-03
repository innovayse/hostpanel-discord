using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Dtos;

/// <summary>The JSON body of an executed webhook.</summary>
internal sealed class DiscordExecuteWire
{
    /// <summary>The message flag <c>SUPPRESS_EMBEDS</c> (<c>1 &lt;&lt; 2</c>): no link preview is built.</summary>
    public const int SuppressEmbeds = 1 << 2;

    /// <summary>Gets or sets the message content, at most 2000 characters.</summary>
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    /// <summary>Gets or sets the name to post under; left out when <see langword="null"/>.</summary>
    [JsonPropertyName("username")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Username { get; set; }

    /// <summary>Gets or sets which mentions may ping; always none.</summary>
    [JsonPropertyName("allowed_mentions")]
    public DiscordAllowedMentionsWire AllowedMentions { get; set; } = new();

    /// <summary>Gets or sets the message flags; <see cref="SuppressEmbeds"/>, so Discord never fetches the admin link.</summary>
    [JsonPropertyName("flags")]
    public int Flags { get; set; } = SuppressEmbeds;
}
