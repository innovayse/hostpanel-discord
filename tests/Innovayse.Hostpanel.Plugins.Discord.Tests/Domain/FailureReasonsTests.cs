using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Domain;

/// <summary>The reason codes of a failure.</summary>
public sealed class FailureReasonsTests
{
    /// <summary>Every kind maps to a code the host accepts.</summary>
    /// <param name="kind">The failure kind.</param>
    /// <param name="code">Discord's error code, or <see langword="null"/>.</param>
    /// <param name="expected">The expected reason.</param>
    [Theory]
    [InlineData(DiscordFailureKind.RateLimited, null, "rate_limited")]
    [InlineData(DiscordFailureKind.Unavailable, null, "service_unavailable")]
    [InlineData(DiscordFailureKind.Uncertain, null, "outcome_unknown")]
    [InlineData(DiscordFailureKind.UnreadableAnswer, null, "unreadable_answer")]
    [InlineData(DiscordFailureKind.Refused, null, "refused")]
    [InlineData(DiscordFailureKind.Refused, 10015, "discord_10015")]
    public void Of_GivesAValidCode(DiscordFailureKind kind, int? code, string expected)
    {
        var reason = FailureReasons.Of(new DiscordApiException("execute webhook", kind, 400, code));

        Assert.Equal(expected, reason);
        Assert.True(NotificationDeliveryResult.IsValidReason(reason));
    }
}
