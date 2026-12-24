using System.Net;
using System.Net.Http.Json;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>O PDF original, que o navegador baixa direto do storage por uma URL pré-assinada.</summary>
public sealed class PdfOriginalTests(BaseFixture fixture) : IAsyncDisposable
{
    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task O_Visitante_e_redirecionado_para_uma_URL_pre_assinada_que_o_front_consegue_ler()
    {
        var pdf = Pdfs.ComPaginas(["O backup diario roda sempre depois da meia-noite no servidor principal."]);
        using var envio = await BaseApi.Enviar(_base.Administrador, pdf, "Manual.pdf");
        var documento = (await envio.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!;

        using var resposta = await _base.SemRedirecionar.GetAsync($"/documents/{documento.Id}/pdf", Ct);

        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        Assert.Contains("X-Amz-Signature=", resposta.Headers.Location!.Query);

        // Num redirecionamento entre origens, o navegador manda "Origin: null" ao storage.
        using var navegador = new HttpClient();
        using var pedido = new HttpRequestMessage(HttpMethod.Get, resposta.Headers.Location);
        pedido.Headers.Add("Origin", "null");
        using var original = await navegador.SendAsync(pedido, Ct);

        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        Assert.Equal("application/pdf", original.Content.Headers.ContentType?.MediaType);
        Assert.Contains(original.Headers.GetValues("Access-Control-Allow-Origin").Single(), new[] { "*", "null" });
        Assert.Equal(pdf, await original.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task Documento_que_nao_existe_responde_404()
    {
        using var resposta = await _base.SemRedirecionar.GetAsync($"/documents/{Guid.NewGuid()}/pdf", Ct);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
