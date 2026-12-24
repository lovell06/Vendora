namespace Vendora.TestSupport;

// Stands in for another service. The responder can return any response, throw, or wait on the token to act slow.
public sealed class FakeHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    private readonly List<Uri?> _requestUris = [];

    public IReadOnlyList<Uri?> RequestUris => _requestUris;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        lock (_requestUris)
            _requestUris.Add(request.RequestUri);

        return responder(request, cancellationToken);
    }
}
