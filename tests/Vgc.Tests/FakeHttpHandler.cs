using System.Net;
using System.Net.Http;
using System.Text;

namespace Vgc.Tests;

/// <summary>
/// A scripted HTTP handler. Records every request so a test can assert how
/// many attempts were made, and answers from a queue or a callback.
/// </summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage>? _responder;
    private readonly Queue<HttpResponseMessage> _queue = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public FakeHttpHandler() { }

    public FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _responder = responder;
    }

    public static FakeHttpHandler RespondSequence(params HttpResponseMessage[] responses)
    {
        var handler = new FakeHttpHandler();
        foreach (var response in responses)
        {
            handler._queue.Enqueue(response);
        }
        return handler;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (Requests)
        {
            Requests.Add(request);
        }
        if (_responder is not null)
        {
            return Task.FromResult(_responder(request));
        }
        if (_queue.Count == 0)
        {
            throw new InvalidOperationException("FakeHttpHandler ran out of scripted responses.");
        }
        return Task.FromResult(_queue.Dequeue());
    }
}
