using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Discord.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure;

/// <summary>
/// Calls Discord's webhook API (<c>https://discord.com/api/v10/webhooks/{id}/{token}</c>). A webhook needs no other
/// credential: the token in the path authorizes the call, so the address is treated as a secret. Every call goes only to
/// <see cref="DiscordEndpoint.BaseAddress"/>, is bounded in time and size through <see cref="PluginHttp"/>, and fails with
/// a <see cref="DiscordApiException"/> whose message holds no address, token, message text or response body.
/// </summary>
internal sealed class DiscordApiClient : IDiscordApi
{
    /// <summary>The name of the post operation in a failure.</summary>
    private const string ExecuteOperation = "execute webhook";

    /// <summary>The name of the webhook read in a failure.</summary>
    private const string CheckOperation = "read webhook";

    /// <summary>The User-Agent Discord asks every API client to send.</summary>
    private const string UserAgent = "DiscordBot (https://github.com/innovayse/hostpanel-discord, 1.0.0)";

    /// <summary>HTTP client every call is sent on.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper every call is sent and read through.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The webhook and the name to post under.</summary>
    private readonly DiscordClientOptions _options;

    /// <summary>The clock a <c>Retry-After</c> date is compared with.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="DiscordApiClient"/> class.</summary>
    /// <param name="http">HTTP client every call is sent on.</param>
    /// <param name="pluginHttp">The SDK helper every call is sent and read through.</param>
    /// <param name="options">The webhook and the name to post under.</param>
    /// <param name="time">The clock a <c>Retry-After</c> date is compared with.</param>
    public DiscordApiClient(HttpClient http, PluginHttp pluginHttp, DiscordClientOptions options, TimeProvider time)
    {
        _http = http;
        _pluginHttp = pluginHttp;
        _options = options;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<SentMessage> ExecuteAsync(string content, CancellationToken ct)
    {
        var body = new DiscordExecuteWire { Content = content, Username = _options.Username };
        var address = DiscordEndpoint.Execute(_options.Webhook);
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = JsonContent.Create(body) };
        var answer = await SendAsync(request, address, ExecuteOperation, ct);
        var message = Read<DiscordMessageWire>(answer, ExecuteOperation);
        if (string.IsNullOrEmpty(message.Id) || !message.Id.All(char.IsAsciiDigit))
        {
            throw new DiscordApiException(ExecuteOperation, DiscordFailureKind.UnreadableAnswer, (int)HttpStatusCode.OK);
        }

        return new SentMessage(message.Id);
    }

    /// <inheritdoc/>
    public async Task CheckWebhookAsync(CancellationToken ct)
    {
        var address = DiscordEndpoint.Webhook(_options.Webhook);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        await SendAsync(request, address, CheckOperation, ct);
    }

    /// <summary>Parses a success answer.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="answer">The answer body.</param>
    /// <param name="operation">The operation, for a failure.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="DiscordApiException">The body is not the expected JSON document.</exception>
    private static T Read<T>(byte[] answer, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(answer)
                ?? throw new DiscordApiException(operation, DiscordFailureKind.UnreadableAnswer);
        }
        catch (JsonException)
        {
            throw new DiscordApiException(operation, DiscordFailureKind.UnreadableAnswer);
        }
    }

    /// <summary>Reads Discord's error document from a failure answer.</summary>
    /// <param name="answer">The answer body.</param>
    /// <returns>The document, or <see langword="null"/> when the body is not one (a proxy's HTML page, for example).</returns>
    private static DiscordErrorWire? ErrorOf(byte[] answer)
    {
        try
        {
            return JsonSerializer.Deserialize<DiscordErrorWire>(answer);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Tells why a failure status failed.</summary>
    /// <param name="status">The HTTP status, not a success.</param>
    /// <returns>The kind of failure.</returns>
    private static DiscordFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => DiscordFailureKind.RateLimited,
            HttpStatusCode.ServiceUnavailable => DiscordFailureKind.Unavailable,
            >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError => DiscordFailureKind.Refused,
            _ => DiscordFailureKind.Uncertain,
        };
    }

    /// <summary>Gives a wait in seconds as a time span, refusing a value that is not a finite, non negative number.</summary>
    /// <param name="seconds">The seconds, or <see langword="null"/>.</param>
    /// <returns>The wait, or <see langword="null"/>.</returns>
    private static TimeSpan? SecondsOf(double? seconds)
    {
        if (seconds is not { } value || double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            return null;
        }

        // Anything above a day is cut there; the host caps the wait further.
        return TimeSpan.FromSeconds(Math.Min(value, TimeSpan.FromDays(1).TotalSeconds));
    }

    /// <summary>Sends a request and reads the success answer.</summary>
    /// <param name="request">The request.</param>
    /// <param name="address">The address the request was built for.</param>
    /// <param name="operation">The operation, for a failure.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body of a success answer.</returns>
    /// <exception cref="DiscordApiException">The call failed; see <see cref="DiscordFailureKind"/>.</exception>
    private async Task<byte[]> SendAsync(HttpRequestMessage request, Uri address, string operation, CancellationToken ct)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, DiscordEndpoint.Timeout, ct);
            PluginHttp.EnsureFinalHost(response, address);
            var answer = await _pluginHttp.ReadBoundedAsync(response, DiscordEndpoint.MaxAnswerBytes, DiscordEndpoint.Timeout, ct);
            if (response.IsSuccessStatusCode)
            {
                return answer;
            }

            var error = ErrorOf(answer);
            var kind = KindOf(response.StatusCode);
            var retryAfter = kind == DiscordFailureKind.RateLimited
                ? SecondsOf(error?.RetryAfter) ?? RetryAfterOf(response)
                : RetryAfterOf(response);
            throw new DiscordApiException(operation, kind, (int)response.StatusCode, error?.Code, retryAfter);
        }
        catch (PluginHttpException)
        {
            // A timeout, a dropped connection or an answer too large: Discord may have processed the request.
            throw new DiscordApiException(operation, DiscordFailureKind.Uncertain);
        }
    }

    /// <summary>Reads the wait Discord asked for in the <c>Retry-After</c> header.</summary>
    /// <param name="response">The answer.</param>
    /// <returns>The wait, or <see langword="null"/> when the header is missing.</returns>
    private TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
        }

        if (header?.Date is { } date)
        {
            var wait = date - _time.GetUtcNow();
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }
}
