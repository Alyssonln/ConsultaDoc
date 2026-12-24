using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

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

    public List<(Guid Id, string Texto)> Sugeridas { get; } = [];

    /// <summary>Segura a listagem das perguntas sugeridas, como <see cref="AtrasoDaListagem"/>.</summary>
    public TaskCompletionSource? AtrasoDasSugeridas { get; set; }

    /// <summary>A resposta da próxima pergunta.</summary>
    public Func<HttpResponseMessage> AoPerguntar { get; set; } = () => new RespostaSse().Resposta();

    /// <summary>O corpo JSON de cada pergunta recebida.</summary>
    public List<string> Perguntas { get; } = [];

    public List<(Guid Id, string Nome)> Colecoes { get; } = [];

    public static object Documento(
        string titulo, string status, int paginas = 3, string? erro = null, Guid? id = null, Guid? colecaoId = null) =>
        new DocumentoJson(id ?? Guid.NewGuid(), titulo, status, paginas, erro, colecaoId);

    private sealed record DocumentoJson(Guid Id, string Titulo, string Status, int Paginas, string? Erro, Guid? ColecaoId);

    /// <summary>O 202 do upload: o documento nasce Processando.</summary>
    public static HttpResponseMessage Aceito(string titulo, Guid id) =>
        new(HttpStatusCode.Accepted) { Content = JsonContent.Create(Documento(titulo, "Processando", id: id)) };

    public static HttpResponseMessage Problema(HttpStatusCode status, string detail) =>
        new(status) { Content = JsonContent.Create(new { detail }) };

    private static object Sugerida((Guid Id, string Texto) sugerida) => new { id = sugerida.Id, texto = sugerida.Texto };

    private async Task<HttpResponseMessage> EditarColecoes(HttpRequestMessage request, CancellationToken ct)
    {
        var rota = request.RequestUri!.AbsolutePath.Split('/');
        var corpo = request.Content is null ? default : await request.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (rota[1] == "documents")
        {
            Guid? destino = corpo.GetProperty("colecaoId") is { ValueKind: JsonValueKind.String } valor ? valor.GetGuid() : null;
            TrocarColecao(d => d.Id == Guid.Parse(rota[2]), destino);
        }
        else if (request.Method == HttpMethod.Post)
        {
            Colecoes.Add((Guid.NewGuid(), corpo.GetProperty("nome").GetString()!));
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { id = Colecoes[^1].Id, nome = Colecoes[^1].Nome }) };
        }
        else
        {
            var id = Guid.Parse(rota[2]);
            if (request.Method == HttpMethod.Put && Colecoes.All(c => c.Id != id))
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            if (request.Method == HttpMethod.Put)
            {
                Colecoes[Colecoes.FindIndex(c => c.Id == id)] = (id, corpo.GetProperty("nome").GetString()!);
            }
            else
            {
                Colecoes.RemoveAll(c => c.Id == id);
                TrocarColecao(d => d.ColecaoId == id, null);
            }
        }
        return new HttpResponseMessage(HttpStatusCode.NoContent);

        void TrocarColecao(Predicate<DocumentoJson> quais, Guid? destino)
        {
            for (var i = 0; i < Documentos.Count; i++)
                if (Documentos[i] is DocumentoJson documento && quais(documento))
                    Documentos[i] = documento with { ColecaoId = destino };
        }
    }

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
            case ("GET", "/collections"):
                return new HttpResponseMessage { Content = JsonContent.Create(Colecoes.Select(c => new { id = c.Id, nome = c.Nome }).ToList()) };
            case ("POST" or "PUT" or "DELETE", var rota) when rota.StartsWith("/collections") || rota.EndsWith("/collection"):
                return chave == Chave ? await EditarColecoes(request, cancellationToken) : new HttpResponseMessage(HttpStatusCode.Unauthorized);
            case ("GET", "/suggested-questions"):
                var sugeridas = new HttpResponseMessage { Content = JsonContent.Create(Sugeridas.Select(Sugerida).ToList()) };
                if (AtrasoDasSugeridas is { } espera)
                    await espera.Task.WaitAsync(cancellationToken);
                return sugeridas;
            case ("POST" or "DELETE", var rota) when rota.StartsWith("/suggested-questions") && chave != Chave:
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            case ("POST", "/suggested-questions"):
                var corpo = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
                Sugeridas.Add((Guid.NewGuid(), corpo.GetProperty("texto").GetString()!));
                return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(Sugerida(Sugeridas[^1])) };
            case ("DELETE", var rota) when rota.StartsWith("/suggested-questions/"):
                Sugeridas.RemoveAll(s => s.Id == Guid.Parse(rota.Split('/')[^1]));
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            default:
                throw new InvalidOperationException($"Rota inesperada: {request.Method} {request.RequestUri}");
        }
    }
}
