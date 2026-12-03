using System.Globalization;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Discord.Domain;

/// <summary>
/// The short machine codes the plugin gives for a message that was not delivered. A code is lower case ASCII, at most 64
/// characters, and never holds Discord's text or the webhook address: a refusal names only Discord's numeric error code.
/// </summary>
public static class FailureReasons
{
    /// <summary>Discord answered 429.</summary>
    public const string RateLimited = "rate_limited";

    /// <summary>Discord answered 503.</summary>
    public const string ServiceUnavailable = "service_unavailable";

    /// <summary>Discord may have posted the message but the answer is lost or unreadable.</summary>
    public const string OutcomeUnknown = "outcome_unknown";

    /// <summary>Discord answered success with a body that is not a message.</summary>
    public const string UnreadableAnswer = "unreadable_answer";

    /// <summary>Discord refused the message and gave no error code.</summary>
    public const string Refused = "refused";

    /// <summary>Another delivery of the same event is posting it now.</summary>
    public const string DeliveryInProgress = "delivery_in_progress";

    /// <summary>A setting is missing or malformed.</summary>
    public const string NotConfigured = "not_configured";

    /// <summary>The plugin store could not be read or written before anything was sent.</summary>
    public const string StoreUnavailable = "store_unavailable";

    /// <summary>A message for an audience the channel does not serve: a Discord channel is read by staff only.</summary>
    public const string AudienceNotSupported = "audience_not_supported";

    /// <summary>The prefix of a refusal that names Discord's numeric error code.</summary>
    private const string RefusalPrefix = "discord_";

    /// <summary>Gives the code of a failed call to Discord.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The code, for example <c>rate_limited</c> or <c>discord_10015</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The failure kind is not a defined one.</exception>
    public static string Of(DiscordApiException failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return failure.Kind switch
        {
            DiscordFailureKind.RateLimited => RateLimited,
            DiscordFailureKind.Unavailable => ServiceUnavailable,
            DiscordFailureKind.Uncertain => OutcomeUnknown,
            DiscordFailureKind.UnreadableAnswer => UnreadableAnswer,
            DiscordFailureKind.Refused => failure.ErrorCode is { } code
                ? RefusalPrefix + code.ToString(CultureInfo.InvariantCulture)
                : Refused,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure.Kind, "Unknown failure kind."),
        };
    }
}
