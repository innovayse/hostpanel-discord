using Hostpanel.Sdk.Plugins.Notifications;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Discord.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Discord.Application;

/// <summary>
/// Posts one message of the host to the Discord channel, once. A message is settled at most once per event id and
/// webhook in the plugin store: a delivery claims the event, posts, and marks it done, so a message the host delivers
/// again is not posted twice. A post Discord answers as too busy (429 or 503) is retried with a short back off inside the
/// delivery, and when that does not help, or Discord asks for a long wait, the answer is a retry carrying Discord's wait
/// for the host to schedule. A post whose outcome is unknown (a timeout, a dropped connection, any other 5xx) is never
/// sent again, because Discord may already have posted it. Only a staff message is posted: a Discord channel is read by
/// staff, never by one client. Nothing here throws for a failed message, only a cancellation is raised. No log line holds
/// the webhook address or the message text.
/// </summary>
public sealed class DiscordNotifier
{
    /// <summary>The content of the test message.</summary>
    public const string TestMessage = "Hostpanel test message: Discord notifications are set up.";

    /// <summary>The name of the post operation in a failure.</summary>
    private const string ExecuteOperation = "execute webhook";

    /// <summary>The start of the marker value of an event that was posted, followed by the message id.</summary>
    private const string SentMarker = "sent:";

    /// <summary>The start of the marker value of an event that failed for good, followed by the reason code.</summary>
    private const string FailedMarker = "failed:";

    /// <summary>The reason of a failure whose marker carries no valid one.</summary>
    private const string UnspecifiedFailure = "failed";

    /// <summary>How long a delivery may hold an event before another delivery may try it.</summary>
    private static readonly TimeSpan LockLifetime = TimeSpan.FromMinutes(5);

    /// <summary>How long a settled event is remembered; longer than any retry schedule of the host.</summary>
    private static readonly TimeSpan MarkerLifetime = TimeSpan.FromDays(7);

    /// <summary>The Discord webhook API.</summary>
    private readonly IDiscordApi _api;

    /// <summary>The id of the webhook, part of every store key.</summary>
    private readonly string _webhookId;

    /// <summary>What the operator chose.</summary>
    private readonly NotificationOptions _options;

    /// <summary>The secrets that must never appear in a message.</summary>
    private readonly IReadOnlyList<string?> _secrets;

    /// <summary>The clock the back off waits on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Structured logger; it never sees the webhook address or a text.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="DiscordNotifier"/> class.</summary>
    /// <param name="api">The Discord webhook API.</param>
    /// <param name="webhookId">The id of the webhook, part of every store key.</param>
    /// <param name="options">What the operator chose.</param>
    /// <param name="secrets">The secrets that must never appear in a message.</param>
    /// <param name="time">The clock the back off waits on.</param>
    /// <param name="logger">Structured logger.</param>
    public DiscordNotifier(
        IDiscordApi api,
        string webhookId,
        NotificationOptions options,
        IReadOnlyList<string?> secrets,
        TimeProvider time,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentException.ThrowIfNullOrWhiteSpace(webhookId);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);

        _api = api;
        _webhookId = webhookId;
        _options = options;
        _secrets = secrets;
        _time = time;
        _logger = logger;
    }

    /// <summary>Posts a staff message of the host to the channel; a client message is skipped.</summary>
    /// <param name="message">The message.</param>
    /// <param name="store">The plugin store the idempotency markers live in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer for the host; never an exception for a failed message.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    public async Task<NotificationDeliveryResult> DeliverAsync(
        NotificationMessage message, IPluginStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(store);

        if (message.Audience != NotificationAudience.Staff)
        {
            return NotificationDeliveryResult.Skipped(FailureReasons.AudienceNotSupported);
        }

        var content = MessageSafety.Clean(
            MessageTemplate.Render(
                _options.Template, MessageTemplate.Default, message.Text, message.Reference, message.AdminUrl?.AbsoluteUri),
            _secrets);

        try
        {
            return await DeliverOnceAsync(message.EventId, content, store, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The exception text of a store may name a key; only the type is logged. Everything that can throw here runs
            // before the post or settles a post already recorded, so a retry cannot post a second message.
            _logger.LogWarning(
                "Discord: event {EventId} could not be delivered ({Failure}); the host delivers it again",
                message.EventId,
                ex.GetType().Name);
            return NotificationDeliveryResult.RetryLater(reason: FailureReasons.StoreUnavailable);
        }
    }

    /// <summary>Posts the test message, with the same back off as a delivery, and without idempotency.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Discord posted.</returns>
    /// <exception cref="DiscordApiException">Discord refused the message, stayed too busy, or could not be reached.</exception>
    public Task<SentMessage> SendTestAsync(CancellationToken ct)
    {
        return SendWithBackoffAsync(MessageSafety.Clean(TestMessage, _secrets), ct);
    }

    /// <summary>Reads what an earlier delivery recorded for an event.</summary>
    /// <param name="marker">The stored marker value.</param>
    /// <returns>A failure when the earlier delivery recorded one, otherwise delivered.</returns>
    private static NotificationDeliveryResult ResultOf(string marker)
    {
        if (marker.StartsWith(FailedMarker, StringComparison.Ordinal))
        {
            var reason = marker[FailedMarker.Length..];
            return NotificationDeliveryResult.Failed(
                NotificationDeliveryResult.IsValidReason(reason) ? reason : UnspecifiedFailure);
        }

        return NotificationDeliveryResult.Delivered();
    }

    /// <summary>Claims a key, atomically when the store supports it.</summary>
    /// <param name="store">The plugin store.</param>
    /// <param name="key">The key to claim.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when this delivery holds the key now.</returns>
    private static async Task<bool> ClaimAsync(IPluginStore store, string key, CancellationToken ct)
    {
        if (store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, "1", LockLifetime, ct);
        }

        // An older host has no conditional write: the claim narrows the window between two deliveries but cannot close it.
        if (await store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await store.SetAsync(key, "1", ct);
        return true;
    }

    /// <summary>Posts an event once: reports a settled one, claims it, posts, and settles it.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="content">The cleaned message content.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer for the host.</returns>
    private async Task<NotificationDeliveryResult> DeliverOnceAsync(
        string eventId, string content, IPluginStore store, CancellationToken ct)
    {
        var doneKey = DeliveryKeys.Done(eventId, _webhookId);
        if (await store.GetAsync(doneKey, ct) is { } settled)
        {
            return ResultOf(settled);
        }

        var lockKey = DeliveryKeys.Lock(eventId, _webhookId);
        if (!await ClaimAsync(store, lockKey, ct))
        {
            return NotificationDeliveryResult.RetryLater(reason: FailureReasons.DeliveryInProgress);
        }

        try
        {
            // Another delivery may have settled the event between the first read and the claim.
            if (await store.GetAsync(doneKey, ct) is { } settledMeanwhile)
            {
                return ResultOf(settledMeanwhile);
            }

            return await SendAndSettleAsync(eventId, content, store, doneKey, ct);
        }
        finally
        {
            // Released even when the caller cancelled, so the next delivery is not held for the lock lifetime.
            await store.RemoveAsync(lockKey, CancellationToken.None);
        }
    }

    /// <summary>Posts an event and records what became of it.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="content">The cleaned message content.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="doneKey">The key that marks the event as settled.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer for the host.</returns>
    private async Task<NotificationDeliveryResult> SendAndSettleAsync(
        string eventId, string content, IPluginStore store, string doneKey, CancellationToken ct)
    {
        try
        {
            var sent = await SendWithBackoffAsync(content, ct);
            await RememberQuietlyAsync(store, doneKey, SentMarker + sent.Id);
            _logger.LogInformation("Discord posted message {MessageId} of event {EventId}", sent.Id, eventId);
            return NotificationDeliveryResult.Delivered();
        }
        catch (DiscordApiException ex) when (ex.IsRetryable)
        {
            _logger.LogWarning(
                "Discord is busy ({Failure}); event {EventId} is left to the host's next delivery", ex.Kind, eventId);
            return NotificationDeliveryResult.RetryLater(ex.RetryAfter, FailureReasons.Of(ex));
        }
        catch (DiscordApiException ex)
        {
            // Refused for good, or the outcome is unknown: posting again could only fail again or post twice.
            var reason = FailureReasons.Of(ex);
            await RememberQuietlyAsync(store, doneKey, FailedMarker + reason);
            _logger.LogError("Discord: event {EventId} failed and is not retried: {Failure}", eventId, ex.Message);
            return NotificationDeliveryResult.Failed(reason);
        }
    }

    /// <summary>Posts one message, waiting briefly and trying again while Discord answers that it is too busy.</summary>
    /// <param name="content">The cleaned message content.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Discord posted.</returns>
    /// <exception cref="DiscordApiException">The last attempt failed, or Discord asked for a wait above the short cap.</exception>
    private async Task<SentMessage> SendWithBackoffAsync(string content, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await SendOnceAsync(content, ct);
            }
            catch (DiscordApiException ex) when (ex.IsRetryable && attempt < RetryDelays.MaxSendAttempts)
            {
                if (RetryDelays.Before(attempt, ex.RetryAfter) is not { } delay)
                {
                    throw;
                }

                _logger.LogInformation("Discord is busy ({Failure}); attempt {Attempt} waits {Delay}", ex.Kind, attempt + 1, delay);
                await Task.Delay(delay, _time, ct);
            }
        }
    }

    /// <summary>Posts one message once; a cancellation while the request is out leaves the outcome unknown.</summary>
    /// <param name="content">The cleaned message content.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Discord posted.</returns>
    /// <exception cref="DiscordApiException">Discord refused the message, was busy, or the outcome is unknown.</exception>
    private async Task<SentMessage> SendOnceAsync(string content, CancellationToken ct)
    {
        try
        {
            return await _api.ExecuteAsync(content, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host stopped waiting while the request may have reached Discord: record it as unknown, never resend it.
            throw new DiscordApiException(ExecuteOperation, DiscordFailureKind.Uncertain);
        }
    }

    /// <summary>
    /// Writes a marker after the outcome of a post is known, and never lets a store fault undo that outcome: the answer
    /// is still the truth, and the host must not be told to retry a message that was posted. The marker expires when the
    /// store supports it, so markers never fill the store's quota.
    /// </summary>
    /// <param name="store">The plugin store.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>A task that completes when the marker is written or the write failed.</returns>
    private async Task RememberQuietlyAsync(IPluginStore store, string key, string value)
    {
        try
        {
            // Not cancellable: the host may have stopped waiting, and the marker is what stops a duplicate.
            if (store is IPluginStoreAdvanced advanced)
            {
                await advanced.SetAsync(key, value, MarkerLifetime, CancellationToken.None);
            }
            else
            {
                await store.SetAsync(key, value, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            // Only the type is logged: the text of a store fault may name a key.
            _logger.LogError("Discord could not record a posted message ({Failure}); a redelivery may post it again", ex.GetType().Name);
        }
    }
}
