using System.Net;
using System.Net.Http.Json;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>Faz o papel da API para a gaveta, o login e as perguntas, com o mesmo contrato JSON.</summary>
internal sealed class ApiStub : HttpMessageHandler
{
    public const string Chave = "chave-certa";

    public List<object> Documentos { get; } = [];
    public bool ForaDoAr { get; set; }
    public int Listagens { get; private set; }

    /// <summary>Segura as listagens: a resposta reflete o momento do pedido, mas só chega quando a tarefa termina.</summary>
    public TaskCompletionSource? AtrasoDaListagem { get; set; }

    /// <summary>A resposta do próximo upload.</summary>
    public Func<HttpResponseMessage> AoEnviar { get; set; } = () => Aceito("Documento", Guid.NewGuid());

    public List<(string? Chave, string Corpo)> Envios { get; } = [];

    /// <summary>A resposta da próxima pergunta.</summary>
    public Func<HttpResponseMessage> AoPerguntar { get; set; } = () => new RespostaSse().Resposta();

    /// <summary>O corpo JSON de cada pergunta recebida.</summary>
    public List<string> Perguntas { get; } = [];

    public static object Documento(string titulo, string status, int paginas = 3, string? erro = null, Guid? id = null) =>
        new { id = id ?? Guid.NewGuid(), titulo, status, paginas, erro };

    /// <summary>O 202 do upload: o documento nasce Processando.</summary>
    public static HttpResponseMessage Aceito(string titulo, Guid id) =>
        new(HttpStatusCode.Accepted) { Content = JsonContent.Create(Documento(titulo, "Processando", id: id)) };

    public static HttpResponseMessage Problema(HttpStatusCode status, string detail) =>
        new(status) { Content = JsonContent.Create(new { detail }) };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (ForaDoAr)
            throw new HttpRequestException("Failed to fetch");

        var chave = request.Headers.TryGetValues("X-Admin-Key", out var valores) ? valores.Single() : null;
        switch (request.Method.Method, request.RequestUri!.AbsolutePath)
        {
            case ("GET", "/health"):
                return new HttpResponseMessage(HttpStatusCode.OK);
            case ("GET", "/admin"):
                return new HttpResponseMessage(chave == Chave ? HttpStatusCode.NoContent : HttpStatusCode.Unauthorized);
            case ("GET", "/documents"):
                Listagens++;
                var resposta = new HttpResponseMessage { Content = JsonContent.Create(Documentos.ToList()) };
                if (AtrasoDaListagem is { } atraso)
                    await atraso.Task.WaitAsync(cancellationToken);
                return resposta;
            case ("POST", "/documents"):
                Envios.Add((chave, await request.Content!.ReadAsStringAsync(cancellationToken)));
                return AoEnviar();
            case ("POST", "/ask"):
                Perguntas.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
                return AoPerguntar();
            default:
                throw new InvalidOperationException($"Rota inesperada: {request.Method} {request.RequestUri}");
        }
    }
}
