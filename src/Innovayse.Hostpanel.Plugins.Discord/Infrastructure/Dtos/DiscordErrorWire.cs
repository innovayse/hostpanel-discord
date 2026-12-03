using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Dtos;

/// <summary>
/// The error document Discord answers a failed request with: the JSON error code of a refusal, and the wait and scope of
/// a rate limit. Discord's <c>message</c> and <c>errors</c> are never read, so they can never reach a log.
/// </summary>
internal sealed class DiscordErrorWire
{
    /// <summary>Gets or sets Discord's numeric JSON error code, for example <c>10015</c> (unknown webhook).</summary>
    [JsonPropertyName("code")]
    public int? Code { get; set; }

    /// <summary>Gets or sets the seconds to wait before the next request, on a 429.</summary>
    [JsonPropertyName("retry_after")]
    public double? RetryAfter { get; set; }

    /// <summary>Gets or sets whether a 429 is the global rate limit rather than the webhook's own.</summary>
    [JsonPropertyName("global")]
    public bool? Global { get; set; }
}
