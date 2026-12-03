using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Notifications;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Discord.Application;

/// <summary>
/// Discord notification channel. The host decides which business events reach it (staff choose them per channel in the
/// admin panel) and hands each one over as a <see cref="NotificationMessage"/> through
/// <see cref="INotificationChannelPlugin.DeliverAsync"/>. A staff message is posted to the Discord channel of the
/// configured webhook, rendered from the operator's template with the record number and the admin link, once per event
/// id (see <see cref="DiscordNotifier"/>); a client message is skipped, because a channel is read by staff. It answers
/// the admin's <c>POST /test</c>, which posts a real test message. The admin's Test Connection button reads the webhook
/// without posting anything (<see cref="IPluginStatus"/>). Configured from the admin Integrations page through the
/// <c>integration:discord:*</c> settings; the webhook address holds the webhook token, so it is a secret setting,
/// stored encrypted by the host and never logged.
/// </summary>
public sealed class DiscordNotificationPlugin : IPluginEndpoints, IPluginStatus, INotificationChannelPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "discord";

    /// <summary>The admin route that posts a test message.</summary>
    public const string TestRoute = "/test";

    /// <summary>Reads the settings.</summary>
    private readonly DiscordSettingsReader _settings;

    /// <summary>The plugin store the idempotency markers live in.</summary>
    private readonly IPluginStore _store;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<DiscordNotificationPlugin> _logger;

    /// <summary>HTTP client used for every call to Discord.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the back off and the request deadlines run on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the plugin; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="store">
    /// The plugin-wide store; the host's activator passes it because this public constructor asks for it.
    /// </param>
    public DiscordNotificationPlugin(
        IConfiguration configuration,
        ILogger<DiscordNotificationPlugin> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System, store)
    {
    }

    /// <summary>
    /// Test seam: initializes the plugin with an explicit HTTP client and clock. Internal, so the activator only ever
    /// sees the factory constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Discord calls.</param>
    /// <param name="time">The clock the back off and the request deadlines run on.</param>
    /// <param name="store">The plugin store the idempotency markers live in.</param>
    internal DiscordNotificationPlugin(
        IConfiguration configuration,
        ILogger<DiscordNotificationPlugin> logger,
        HttpClient httpClient,
        TimeProvider time,
        IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(store);

        _settings = new DiscordSettingsReader(configuration);
        _logger = logger;
        _http = httpClient;
        _time = time;
        _store = store;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws for a failed message or a missing setting: an unconfigured plugin answers a retry (the operator may
    /// still fix the settings), and every other outcome is an answer built by <see cref="DiscordNotifier"/>.
    /// </remarks>
    public async Task<NotificationDeliveryResult> DeliverAsync(NotificationMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        DiscordNotifier notifier;
        try
        {
            notifier = CreateNotifier();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("Discord posted nothing for event {EventId}: {Reason}", message.EventId, ex.Message);
            return NotificationDeliveryResult.RetryLater(reason: FailureReasons.NotConfigured);
        }

        return await notifier.DeliverAsync(message, _store, ct);
    }

    /// <inheritdoc/>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area == PluginArea.Admin && call.Method == PluginRouteMethod.Post && call.Route == TestRoute)
        {
            DiscordNotifier notifier;
            try
            {
                notifier = CreateNotifier();
            }
            catch (InvalidOperationException ex)
            {
                return PluginReply.Problem((int)HttpStatusCode.Conflict, "not_configured", ex.Message);
            }

            return await new DiscordTestMessageEndpoint(notifier).HandleAsync(ct);
        }

        return PluginReply.Problem((int)HttpStatusCode.NotFound, "route_not_found");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the webhook with its token, so a deleted webhook or a wrong token shows as unavailable. It posts no
    /// message; the admin's <c>POST /test</c> does. The detail never carries the webhook address or a Discord body.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        DiscordApiClient client;
        try
        {
            client = CreateClient();
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            await client.CheckWebhookAsync(ct);
            return new PluginStatusReport(PluginHealth.Healthy, "Discord accepted the webhook.");
        }
        catch (DiscordApiException ex) when (ex.Kind == DiscordFailureKind.Refused)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, "Discord refused the webhook: it was deleted or the address is wrong.");
        }
        catch (DiscordApiException ex) when (ex.IsRetryable)
        {
            return new PluginStatusReport(PluginHealth.Degraded, ex.Message);
        }
        catch (DiscordApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }
    }

    /// <summary>Builds the Discord client from the settings.</summary>
    /// <returns>The client.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    private DiscordApiClient CreateClient()
    {
        return new DiscordApiClient(_http, new PluginHttp(_time), _settings.ReadClient(), _time);
    }

    /// <summary>Builds the notifier from the settings.</summary>
    /// <returns>The notifier.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    private DiscordNotifier CreateNotifier()
    {
        var clientOptions = _settings.ReadClient();
        var options = _settings.ReadNotifications();
        var client = new DiscordApiClient(_http, new PluginHttp(_time), clientOptions, _time);
        return new DiscordNotifier(
            client,
            clientOptions.Webhook.Id,
            options,
            [clientOptions.Webhook.Token, _settings.ReadWebhookText()],
            _time,
            _logger);
    }
}
