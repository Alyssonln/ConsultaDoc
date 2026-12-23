using System.Net;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>Faz o papel da API: cada chamada a /health recebe a próxima resposta roteirizada.</summary>
internal sealed class HealthEndpointStub : HttpMessageHandler
{
    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _script = new();
    private Func<CancellationToken, Task<HttpResponseMessage>> _fallback = NeverResponds;

    public int Calls { get; private set; }

    public static Task<HttpResponseMessage> Ok(CancellationToken _) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

    public static Task<HttpResponseMessage> Unavailable(CancellationToken _) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

    public static Task<HttpResponseMessage> Unreachable(CancellationToken _) =>
        Task.FromException<HttpResponseMessage>(new HttpRequestException("Failed to fetch"));

    /// <summary>Servidor dormindo: a requisição fica pendurada até ser cancelada.</summary>
    public static async Task<HttpResponseMessage> NeverResponds(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new UnreachableException();
    }

    public HealthEndpointStub Then(Func<CancellationToken, Task<HttpResponseMessage>> response)
    {
        _script.Enqueue(response);
        return this;
    }

    public HealthEndpointStub Always(Func<CancellationToken, Task<HttpResponseMessage>> response)
    {
        _fallback = response;
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal("/health", request.RequestUri!.AbsolutePath);
        Calls++;
        var respond = _script.Count > 0 ? _script.Dequeue() : _fallback;
        return respond(cancellationToken);
    }
}

file sealed class UnreachableException : Exception;
