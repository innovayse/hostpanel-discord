namespace Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;

/// <summary>Why a call to Discord failed. Values start at 1; 0 is not a failure.</summary>
public enum DiscordFailureKind
{
    /// <summary>Discord answered 429: too many requests. The request was not processed and may be sent again later.</summary>
    RateLimited = 1,

    /// <summary>Discord refused the request (a 4xx other than 429), for example a deleted webhook or an invalid body.</summary>
    Refused = 2,

    /// <summary>Discord answered 503: it is unavailable and did not process the request.</summary>
    Unavailable = 3,

    /// <summary>
    /// The outcome is unknown: a 5xx other than 503, a timeout or a dropped connection. Discord may have posted the
    /// message, so sending again could post it twice.
    /// </summary>
    Uncertain = 4,

    /// <summary>Discord answered success, but the body could not be read as the expected document.</summary>
    UnreadableAnswer = 5,
}
