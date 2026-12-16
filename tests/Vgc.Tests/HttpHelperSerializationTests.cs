using System.Net;
using System.Text.Json;
using Vgc.Providers;
using Vgc.Providers.Seedance;
using Xunit;

namespace Vgc.Tests;

public sealed class HttpHelperSerializationTests
{
    [Fact]
    public async Task Post_serializes_the_body_through_the_supplied_type_info()
    {
        // The request is disposed once the call returns, so the body has to be
        // captured while the handler still owns it.
        string? sent = null;
        var handler = new FakeHttpHandler(request =>
        {
            sent = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return FakeHttpHandler.Json(HttpStatusCode.OK, """{"id":"t-1"}""");
        });

        using var http = new HttpHelper(handler, maxRetries: 0);
        var body = new SeedanceRequest
        {
            Model = "doubao-seedance-2-5-260628",
            Content = [new SeedanceContent { Type = "text", Text = "a cat" }],
        };

        var doc = await http.SendJsonAsync(
            HttpMethod.Post,
            "https://example.test/tasks",
            "key",
            body,
            ProviderJsonContext.Default.SeedanceRequest,
            retryable: false,
            ct: CancellationToken.None);

        Assert.Equal("t-1", doc.RootElement.GetProperty("id").GetString());
        Assert.Contains("\"model\"", sent);
    }

    [Fact]
    public async Task Get_without_a_body_sends_no_content()
    {
        var handler = FakeHttpHandler.RespondSequence(
            FakeHttpHandler.Json(HttpStatusCode.OK, """{"status":"queued"}"""));

        using var http = new HttpHelper(handler, maxRetries: 0);

        await http.SendJsonAsync(
            HttpMethod.Get, "https://example.test/tasks/t-1", "key",
            retryable: true, ct: CancellationToken.None);

        Assert.Null(handler.Requests[0].Content);
    }
}
