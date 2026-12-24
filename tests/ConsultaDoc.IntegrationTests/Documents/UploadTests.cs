using System.Net;
using System.Net.Http.Json;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>Upload de PDF: a chave de administrador e as recusas na hora, sem criar Documento.</summary>
public sealed class UploadTests(BaseFixture fixture) : IAsyncDisposable
{
    private const int MB = 1024 * 1024;

    private readonly BaseApi _base = fixture.CriarApi();

    private static byte[] PdfValido(string texto) => Pdfs.ComPaginas([texto + " com texto suficiente para virar um trecho da base."]);

    private async Task AssertRecusado(HttpResponseMessage resposta, HttpStatusCode status, string mensagem)
    {
        Assert.Equal(status, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemaJson>(TestContext.Current.CancellationToken);
        Assert.Equal(mensagem, problema!.Detail);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("errada")]
    public async Task Sem_a_chave_de_administrador_o_upload_responde_401(string? chave)
    {
        if (chave is not null)
            _base.Visitante.DefaultRequestHeaders.Add("X-Admin-Key", chave);

        using var resposta = await BaseApi.Enviar(_base.Visitante, PdfValido("Intruso"), "intruso.pdf");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task A_chave_pode_ser_conferida_antes_de_enviar()
    {
        using var visitante = await _base.Visitante.GetAsync("/admin", TestContext.Current.CancellationToken);
        using var administrador = await _base.Administrador.GetAsync("/admin", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, visitante.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, administrador.StatusCode);
    }

    [Fact]
    public async Task Recusa_arquivo_que_nao_e_pdf()
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, "só um texto"u8.ToArray(), "notas.pdf");

        await AssertRecusado(resposta, HttpStatusCode.BadRequest, "O arquivo não é um PDF válido.");
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task Recusa_pdf_corrompido()
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, "%PDF-1.7\nlixo sem estrutura"u8.ToArray(), "quebrado.pdf");

        await AssertRecusado(resposta, HttpStatusCode.BadRequest, "O arquivo não é um PDF válido.");
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task Recusa_requisicao_sem_arquivo()
    {
        using var resposta = await _base.Administrador.PostAsync("/documents", null, TestContext.Current.CancellationToken);

        await AssertRecusado(resposta, HttpStatusCode.BadRequest, "Envie um arquivo PDF.");
    }

    [Theory]
    [InlineData(20 * MB + 1)]
    [InlineData(22 * MB)]
    public async Task Recusa_pdf_acima_de_20_MB(int tamanho)
    {
        var arquivo = new byte[tamanho];
        "%PDF-1.7"u8.CopyTo(arquivo);

        using var resposta = await BaseApi.Enviar(_base.Administrador, arquivo, "enorme.pdf");

        await AssertRecusado(resposta, HttpStatusCode.RequestEntityTooLarge, "O PDF passa do limite de 20 MB.");
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task Recusa_pdf_acima_de_400_paginas()
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, Pdfs.ComPaginasVazias(401), "longo.pdf");

        await AssertRecusado(resposta, HttpStatusCode.BadRequest, "O PDF tem 401 páginas; o limite é 400.");
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task Recusa_pdf_com_senha()
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, Pdfs.ComSenha(), "secreto.pdf");

        await AssertRecusado(resposta, HttpStatusCode.BadRequest, "O PDF está protegido por senha.");
        Assert.Empty(await _base.Listar());
    }

    [Fact]
    public async Task Recusa_duplicata_com_o_titulo_do_documento_existente()
    {
        var arquivo = PdfValido("Manual");
        using var primeiro = await BaseApi.Enviar(_base.Administrador, arquivo, "Manual do servidor.pdf");
        Assert.Equal(HttpStatusCode.Accepted, primeiro.StatusCode);

        using var resposta = await BaseApi.Enviar(_base.Administrador, arquivo, "outro nome.pdf");

        await AssertRecusado(resposta, HttpStatusCode.Conflict, "Este PDF já está na base: Manual do servidor");
        Assert.Single(await _base.Listar());
    }

    [Fact]
    public async Task Envios_simultaneos_do_mesmo_arquivo_criam_um_documento_so()
    {
        var arquivo = PdfValido("Simultaneo");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => BaseApi.Enviar(_base.Administrador, arquivo, $"copia {i}.pdf")));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Equal(3, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await _base.Listar());
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
