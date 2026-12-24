using System.IO.Pipelines;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>Uma resposta SSE que o teste escreve aos poucos, com o mesmo contrato de <c>POST /ask</c>.</summary>
internal sealed class RespostaSse
{
    private readonly Pipe _pipe = new();

    public HttpResponseMessage Resposta()
    {
        var conteudo = new StreamContent(_pipe.Reader.AsStream());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage { Content = conteudo };
    }

    public void Texto(string texto) => Enviar("texto", new { texto });

    public void Erro() => Enviar("erro", new { mensagem = "Não foi possível concluir a resposta. Tente novamente." });

    public void Final(string texto, object[]? citacoes = null, long? tokensEntrada = 1200, long? tokensSaida = 34) =>
        Enviar("final", new
        {
            status = "Respondida",
            texto,
            citacoes = citacoes ?? [],
            modelo = "gemini-3.5-flash-lite",
            tokensEntrada,
            tokensSaida,
            latenciaMs = 4230,
            traceId = "0af7651916cd43dd8448eb211c80319c",
        });

    public void SemDocumentos() =>
        Enviar("final", new { status = "SemDocumentos", texto = "Não há documentos prontos neste escopo.", citacoes = Array.Empty<object>(), latenciaMs = 12 });

    public static object Citacao(int numero, string titulo, int pagina, string trecho) =>
        new { numero, documentoId = Guid.NewGuid(), tituloDocumento = titulo, pagina, textoTrecho = trecho };

    /// <summary>A conexão cai sem o evento final.</summary>
    public void Encerrar() => _pipe.Writer.Complete();

    private void Enviar(string tipo, object dados) =>
        _pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes($"event: {tipo}\ndata: {JsonSerializer.Serialize(dados)}\n\n")).AsTask().Wait();
}
