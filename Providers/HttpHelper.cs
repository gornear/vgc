using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Vgc.Core;

namespace Vgc.Providers;

/// <summary>
/// A thin HTTP helper shared by every provider.
///
/// It centralizes the retry policy, the timeouts, and the mapping from an HTTP
/// failure to a <see cref="VgcException"/> with a stable code, so each provider
/// only describes its own request and response shapes.
///
/// Retry policy:
/// <list type="bullet">
///   <item>Idempotent calls (queries, downloads) retry on transient failures.</item>
///   <item>Non-idempotent calls (create task, upload) retry only when the
///   request provably never reached the server, such as a DNS failure or a
///   refused connection. A reset mid-flight is not retried, because the server
///   may have acted on it.</item>
///   <item>Backoff is exponential with jitter, and honors <c>Retry-After</c>.</item>
/// </list>
/// </summary>
public sealed class HttpHelper : IDisposable
{
    /// <summary>Timeout for ordinary API calls.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Timeout for downloading a generated video. A 4K clip can be hundreds of
    /// megabytes, so the request timeout is far too short for this.
    /// </summary>
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly HttpClient _downloadHttp;
    private readonly int _maxAttempts;

    /// <param name="maxRetries">
    /// Total attempts minus one. Comes from the config's <c>runtime.http_retries</c>.
    /// </param>
    public HttpHelper(int maxRetries = 5)
        : this(null, maxRetries)
    {
    }

    /// <param name="handler">
    /// Test seam. When null, a real socket-backed handler is used.
    /// </param>
    public HttpHelper(HttpMessageHandler? handler, int maxRetries = 5)
    {
        _maxAttempts = Math.Clamp(maxRetries, 1, 10) + 1;
        _http = handler is null
            ? new HttpClient { Timeout = RequestTimeout }
            : new HttpClient(handler) { Timeout = RequestTimeout };
        _downloadHttp = handler is null
            ? new HttpClient { Timeout = DownloadTimeout }
            : new HttpClient(handler) { Timeout = DownloadTimeout };
    }

    /// <summary>Send a request with no body and return the parsed JSON response.</summary>
    public async Task<JsonDocument> SendJsonAsync(
        HttpMethod method,
        string url,
        string? apiKey,
        bool retryable,
        CancellationToken ct,
        IReadOnlyDictionary<string, string>? extraHeaders = null)
    {
        using var response = await SendAsync<object>(method, url, apiKey, null, null, retryable, ct, extraHeaders);
        return await ReadJsonAsync(response, ct);
    }

    /// <summary>
    /// Send a request whose body is serialized through a source-generated
    /// <see cref="JsonTypeInfo{TBody}"/>. Binding the type at compile time is
    /// what keeps Native AOT from needing a runtime type lookup, and it turns a
    /// missing <c>JsonSerializable</c> registration into a compile error.
    /// </summary>
    public async Task<JsonDocument> SendJsonAsync<TBody>(
        HttpMethod method,
        string url,
        string? apiKey,
        TBody body,
        JsonTypeInfo<TBody> bodyTypeInfo,
        bool retryable,
        CancellationToken ct,
        IReadOnlyDictionary<string, string>? extraHeaders = null,
        bool submission = false)
    {
        using var response = await SendAsync(method, url, apiKey, body, bodyTypeInfo, retryable, ct, extraHeaders, submission);
        return await ReadJsonAsync(response, ct);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(text))
        {
            return JsonDocument.Parse("{}");
        }
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw VgcException.Api(
                "InvalidResponse",
                $"The API returned a non-JSON body (HTTP {(int)response.StatusCode}): {Truncate(text, 500)}");
        }
    }

    /// <summary>Send a request and return the raw response.</summary>
    public async Task<HttpResponseMessage> SendAsync<TBody>(
        HttpMethod method,
        string url,
        string? apiKey,
        TBody? body,
        JsonTypeInfo<TBody>? bodyTypeInfo,
        bool retryable,
        CancellationToken ct,
        IReadOnlyDictionary<string, string>? extraHeaders = null,
        bool submission = false)
    {
        var attempt = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            using var request = new HttpRequestMessage(method, url);
            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");
            }
            if (extraHeaders is not null)
            {
                foreach (var (key, value) in extraHeaders)
                {
                    request.Headers.TryAddWithoutValidation(key, value);
                }
            }
            if (body is not null && bodyTypeInfo is not null)
            {
                var json = JsonSerializer.Serialize(body, bodyTypeInfo);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                // HttpClient.Timeout fired. The request may or may not have
                // reached the server, so only an idempotent call is retried.
                if (retryable && attempt < _maxAttempts - 1)
                {
                    await BackoffAsync(attempt, null, ct);
                    attempt++;
                    continue;
                }
                throw VgcException.Timeout(
                    $"Request to {url} timed out after {RequestTimeout.TotalSeconds:0}s.");
            }
            catch (HttpRequestException ex)
            {
                // A failure before the request was written is safe to retry even
                // for a non-idempotent call: the server never saw it.
                var neverSent = WasNeverSent(ex);
                var canRetry = (retryable || neverSent) && attempt < _maxAttempts - 1;

                if (canRetry)
                {
                    await BackoffAsync(attempt, null, ct);
                    attempt++;
                    continue;
                }

                throw VgcException.Network(
                    $"Request to {url} failed: {Describe(ex)}",
                    neverSent
                        ? null
                        : "The request may have reached the server. Check the provider's task list before retrying.");
            }

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            var status = (int)response.StatusCode;
            var errorText = await response.Content.ReadAsStringAsync(ct);

            // Only a call the caller marked idempotent is retried. A 429 or 503
            // on a create-task call does not prove the server ignored it, and a
            // retry there can bill the user twice.
            if (retryable && IsTransient(status) && attempt < _maxAttempts - 1)
            {
                var retryAfter = GetRetryAfter(response);
                response.Dispose();
                await BackoffAsync(attempt, retryAfter, ct);
                attempt++;
                continue;
            }

            response.Dispose();
            if (submission && status is 429 or 503)
            {
                // A create-task call that got 429/503 may or may not have been
                // accepted. Keep the provider's own error code when the body
                // carries one, and add the billing warning on top.
                var mapped = MapError(status, errorText);
                throw new VgcException(
                    mapped.Code,
                    mapped.Message,
                    Core.ExitCode.Api,
                    "The request may have reached the server. Check the provider's task list before retrying, to avoid being billed twice.")
                {
                    HttpStatus = status,
                };
            }
            throw MapError(status, errorText);
        }
    }

    /// <summary>
    /// Send a fully-built request without retrying. Used for multipart uploads,
    /// which are non-idempotent and must never be resent.
    /// </summary>
    public async Task<HttpResponseMessage> SendRawAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        try
        {
            return await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw VgcException.Timeout(
                $"Request to {request.RequestUri} timed out after {RequestTimeout.TotalSeconds:0}s.");
        }
        catch (HttpRequestException ex)
        {
            throw VgcException.Network(
                $"Request to {request.RequestUri} failed: {Describe(ex)}");
        }
    }

    /// <summary>
    /// Stream a URL to <paramref name="destPath"/>, retrying transient
    /// failures. The body is copied straight to a temp file and renamed on
    /// success, so a large video never sits in memory and an interrupted
    /// download leaves no partial file behind.
    /// </summary>
    /// <returns>True when an existing file was replaced.</returns>
    public async Task<bool> DownloadToFileAsync(
        string url,
        string destPath,
        bool overwrite,
        CancellationToken ct)
    {
        var existed = File.Exists(destPath);
        if (existed && !overwrite)
        {
            throw new VgcException(
                "OutputExists",
                $"The output file already exists: {destPath}",
                Core.ExitCode.Api,
                "Pass a different --output, or drop --no-overwrite to replace it.");
        }

        var parent = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        var temp = $"{destPath}.{Environment.ProcessId}-{Random.Shared.Next(1000, 9999)}.part";
        var attempt = 0;
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    using var response = await _downloadHttp.GetAsync(
                        url, HttpCompletionOption.ResponseHeadersRead, ct);
                    if (response.IsSuccessStatusCode)
                    {
                        await using (var source = await response.Content.ReadAsStreamAsync(ct))
                        await using (var target = new FileStream(
                            temp, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 81920))
                        {
                            await source.CopyToAsync(target, ct);
                        }
                        File.Move(temp, destPath, overwrite: true);
                        return existed;
                    }

                    var status = (int)response.StatusCode;
                    if (IsTransient(status) && attempt < _maxAttempts - 1)
                    {
                        var retryAfter = GetRetryAfter(response);
                        await BackoffAsync(attempt, retryAfter, ct);
                        attempt++;
                        continue;
                    }

                    throw VgcException.Network(
                        $"Downloading the video from {url} returned HTTP {status}.");
                }
                catch (HttpRequestException ex)
                {
                    if (attempt < _maxAttempts - 1)
                    {
                        await BackoffAsync(attempt, null, ct);
                        attempt++;
                        continue;
                    }
                    throw VgcException.Network($"Could not download the video from {url}: {Describe(ex)}");
                }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested)
                {
                    if (attempt < _maxAttempts - 1)
                    {
                        await BackoffAsync(attempt, null, ct);
                        attempt++;
                        continue;
                    }
                    throw VgcException.Timeout(
                        $"Downloading the video from {url} timed out after {DownloadTimeout.TotalMinutes:0} minutes.");
                }
                catch (IOException ex)
                {
                    throw new VgcException(
                        "OutputWriteFailed",
                        $"Could not write the video to '{destPath}': {ex.Message}",
                        Core.ExitCode.Api,
                        "Check that the output directory exists, is writable, and has free space.");
                }
            }
        }
        finally
        {
            if (File.Exists(temp))
            {
                try
                {
                    File.Delete(temp);
                }
                catch (IOException)
                {
                    // Best effort; a leftover .part file is harmless.
                }
            }
        }
    }

    /// <summary>
    /// True when the failure happened before the request could be written, so
    /// the server never saw it and a retry cannot duplicate an effect.
    /// </summary>
    private static bool WasNeverSent(HttpRequestException ex)
    {
        // A DNS failure or a refused connection means no bytes were sent.
        if (ex.InnerException is SocketException socket)
        {
            return socket.SocketErrorCode is
                SocketError.HostNotFound or
                SocketError.NoData or
                SocketError.TryAgain or
                SocketError.ConnectionRefused or
                SocketError.NetworkUnreachable or
                SocketError.HostUnreachable;
        }
        return false;
    }

    private static string Describe(HttpRequestException ex)
    {
        return ex.InnerException is SocketException socket
            ? $"{ex.Message} ({socket.SocketErrorCode})"
            : ex.Message;
    }

    private static bool IsTransient(int status) => status is 408 or 429 or 500 or 502 or 503 or 504;

    /// <summary>
    /// Read a <c>Retry-After</c> header, which a 429 or 503 response may carry.
    /// Both the delay-seconds and the HTTP-date forms are accepted.
    /// </summary>
    private static TimeSpan? GetRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header is null)
        {
            return null;
        }
        if (header.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta > TimeSpan.FromMinutes(5) ? TimeSpan.FromMinutes(5) : delta;
        }
        if (header.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                return wait > TimeSpan.FromMinutes(5) ? TimeSpan.FromMinutes(5) : wait;
            }
        }
        return null;
    }

    /// <summary>
    /// Exponential backoff with jitter. A server-supplied delay wins over the
    /// computed one. Jitter keeps concurrent agents from retrying in lockstep.
    /// </summary>
    private static async Task BackoffAsync(int attempt, TimeSpan? retryAfter, CancellationToken ct)
    {
        TimeSpan delay;
        if (retryAfter is { } serverDelay)
        {
            delay = serverDelay;
        }
        else
        {
            // 1s, 2s, 4s, 8s, 16s, capped at 30s, plus up to 1s of jitter.
            var baseSeconds = Math.Min(30, Math.Pow(2, attempt));
            var jitter = Random.Shared.NextDouble();
            delay = TimeSpan.FromSeconds(baseSeconds + jitter);
        }

        await Task.Delay(delay, ct);
    }

    /// <summary>
    /// Turn an HTTP error body into a <see cref="VgcException"/>, pulling the
    /// provider's own error code and message out when the shape is recognized.
    /// </summary>
    private static VgcException MapError(int status, string body)
    {
        string? code = null;
        string? message = null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            // Ark and magi2: {"error": {"code": ..., "message": ...}}
            if (root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object)
            {
                code = GetString(err, "code");
                message = GetString(err, "message");
            }
            // HappyWan: {"output": {"code": ..., "message": ...}}
            else if (root.TryGetProperty("output", out var output)
                && output.ValueKind == JsonValueKind.Object
                && GetString(output, "code") is { } outputCode)
            {
                code = outputCode;
                message = GetString(output, "message");
            }
            // Fallback: {"code": ..., "message": ...}
            else if (root.ValueKind == JsonValueKind.Object)
            {
                code = GetString(root, "code");
                message = GetString(root, "message");
            }
        }
        catch (JsonException)
        {
            // Fall through to the raw body.
        }

        code ??= $"HTTP{status}";
        message ??= Truncate(body, 500);

        var hint = status switch
        {
            401 or 403 => "Check that the API key is correct and has access to this model.",
            404 => "Check the task id, or that the model is available in this region.",
            429 => "Rate limited. Wait and retry, or lower the request rate.",
            _ => null,
        };

        if (code is "ModelNotOpen" or "AccessDenied")
        {
            hint = "Open the model in the provider's console first.";
        }

        return new VgcException(code, message, Core.ExitCode.Api, hint)
        {
            HttpStatus = status,
        };
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }
        return null;
    }

    private static string Truncate(string text, int max)
    {
        return text.Length <= max ? text : text[..max] + "...";
    }

    public void Dispose()
    {
        _http.Dispose();
        _downloadHttp.Dispose();
    }
}
