using System.Net;
using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.Seedance;
using Xunit;

namespace Vgc.Tests;

public sealed class RetryPolicyTests
{
    [Fact]
    public async Task Non_idempotent_post_is_not_retried_on_503()
    {
        var handler = FakeHttpHandler.RespondSequence(
            FakeHttpHandler.Status(HttpStatusCode.ServiceUnavailable),
            FakeHttpHandler.Json(HttpStatusCode.OK, """{"id":"t-1"}"""));

        using var http = new HttpHelper(handler, maxRetries: 5);
        var body = new SeedanceRequest
        {
            Model = "doubao-seedance-2-5-260628",
            Content = [new SeedanceContent { Type = "text", Text = "a cat" }],
        };

        var ex = await Assert.ThrowsAsync<VgcException>(() => http.SendJsonAsync(
            HttpMethod.Post, "https://example.test/tasks", "key", body,
            ProviderJsonContext.Default.SeedanceRequest, retryable: false, CancellationToken.None,
            submission: true));

        Assert.Equal("HTTP503", ex.Code);
        Assert.Equal(ExitCode.Api, ex.ExitCode);
        Assert.Contains("billed twice", ex.Hint);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Idempotent_get_is_retried_on_503()
    {
        var handler = FakeHttpHandler.RespondSequence(
            FakeHttpHandler.Status(HttpStatusCode.ServiceUnavailable),
            FakeHttpHandler.Json(HttpStatusCode.OK, """{"status":"queued"}"""));

        using var http = new HttpHelper(handler, maxRetries: 5);

        var doc = await http.SendJsonAsync(
            HttpMethod.Get, "https://example.test/tasks/t-1", "key",
            retryable: true, CancellationToken.None);

        Assert.Equal("queued", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Non_idempotent_post_is_retried_when_the_connection_was_refused()
    {
        var attempts = 0;
        var handler = new FakeHttpHandler(_ =>
        {
            attempts++;
            if (attempts == 1)
            {
                throw new HttpRequestException(
                    "refused",
                    new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionRefused));
            }
            return FakeHttpHandler.Json(HttpStatusCode.OK, """{"id":"t-1"}""");
        });

        using var http = new HttpHelper(handler, maxRetries: 5);
        var body = new SeedanceRequest
        {
            Model = "doubao-seedance-2-5-260628",
            Content = [new SeedanceContent { Type = "text", Text = "a cat" }],
        };

        var doc = await http.SendJsonAsync(
            HttpMethod.Post, "https://example.test/tasks", "key", body,
            ProviderJsonContext.Default.SeedanceRequest, retryable: false, CancellationToken.None);

        Assert.Equal("t-1", doc.RootElement.GetProperty("id").GetString());
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task Non_idempotent_post_is_not_retried_on_429()
    {
        var handler = FakeHttpHandler.RespondSequence(
            FakeHttpHandler.Status(HttpStatusCode.TooManyRequests),
            FakeHttpHandler.Json(HttpStatusCode.OK, """{"id":"t-1"}"""));

        using var http = new HttpHelper(handler, maxRetries: 5);
        var body = new SeedanceRequest
        {
            Model = "doubao-seedance-2-5-260628",
            Content = [new SeedanceContent { Type = "text", Text = "a cat" }],
        };

        var ex = await Assert.ThrowsAsync<VgcException>(() => http.SendJsonAsync(
            HttpMethod.Post, "https://example.test/tasks", "key", body,
            ProviderJsonContext.Default.SeedanceRequest, retryable: false, CancellationToken.None,
            submission: true));

        Assert.Equal("HTTP429", ex.Code);
        Assert.Equal(ExitCode.Api, ex.ExitCode);
        Assert.Contains("billed twice", ex.Hint);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_cancel_call_keeps_the_provider_error_code_on_503()
    {
        var handler = FakeHttpHandler.RespondSequence(
            FakeHttpHandler.Status(HttpStatusCode.ServiceUnavailable));

        using var http = new HttpHelper(handler, maxRetries: 5);

        var ex = await Assert.ThrowsAsync<VgcException>(() => http.SendJsonAsync(
            HttpMethod.Post, "https://example.test/tasks/t-1/cancel", "key",
            retryable: false, CancellationToken.None));

        Assert.Equal("HTTP503", ex.Code);
        Assert.Null(ex.Hint);
        Assert.Single(handler.Requests);
    }
}
