using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;

/// <summary>
/// A call to Discord that did not succeed. The message is built from fixed words, the HTTP status and Discord's numeric
/// error code only: it never holds the webhook address or token, a message text or a Discord response body.
/// </summary>
public sealed class DiscordApiException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="DiscordApiException"/> class.</summary>
    /// <param name="operation">The operation that failed, a fixed word such as <c>execute webhook</c>.</param>
    /// <param name="kind">Why it failed.</param>
    /// <param name="httpStatus">The HTTP status Discord answered, or <see langword="null"/> when there was no answer.</param>
    /// <param name="errorCode">Discord's numeric JSON error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="retryAfter">How long Discord asked to wait before the next request, or <see langword="null"/>.</param>
    public DiscordApiException(
        string operation, DiscordFailureKind kind, int? httpStatus = null, int? errorCode = null, TimeSpan? retryAfter = null)
        : base(Describe(operation, kind, httpStatus, errorCode))
    {
        Operation = operation;
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the operation that failed.</summary>
    public string Operation { get; }

    /// <summary>Gets why the call failed.</summary>
    public DiscordFailureKind Kind { get; }

    /// <summary>Gets the HTTP status Discord answered, or <see langword="null"/> when there was no answer.</summary>
    public int? HttpStatus { get; }

    /// <summary>Gets Discord's numeric JSON error code, or <see langword="null"/> when it gave none.</summary>
    public int? ErrorCode { get; }

    /// <summary>Gets how long Discord asked to wait before the next request, or <see langword="null"/>.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets a value indicating whether sending the same request again later cannot post a message twice.</summary>
    public bool IsRetryable => Kind is DiscordFailureKind.RateLimited or DiscordFailureKind.Unavailable;

    /// <summary>Builds the fixed message of a failure.</summary>
    /// <param name="operation">The operation that failed.</param>
    /// <param name="kind">Why it failed.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorCode">Discord's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string Describe(string operation, DiscordFailureKind kind, int? httpStatus, int? errorCode)
    {
        var status = httpStatus is null ? "no answer" : $"HTTP {httpStatus}";
        var code = errorCode is null ? string.Empty : $", Discord error {errorCode}";
        return $"Discord {operation} failed ({kind}, {status}{code}).";
    }
}
