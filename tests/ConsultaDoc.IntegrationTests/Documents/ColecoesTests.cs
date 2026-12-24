using System.Net;
using System.Net.Http.Json;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>Coleções: qualquer um vê, só o Administrador organiza.</summary>
public sealed class ColecoesTests(BaseFixture fixture) : IAsyncDisposable
{
    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<List<ColecaoJson>> Listar() => (await _base.Visitante.GetFromJsonAsync<List<ColecaoJson>>("/collections", Ct))!;

    private async Task<DocumentoJson> EnviarDocumento(string titulo)
    {
        var pdf = Pdfs.ComPaginas([$"O documento {titulo} tem texto suficiente para virar um trecho da base."]);
        using var resposta = await BaseApi.Enviar(_base.Administrador, pdf, $"{titulo}.pdf");
        return (await resposta.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!;
    }

    private async Task<Guid?> ColecaoDo(Guid documentoId) => (await _base.Listar()).Single(d => d.Id == documentoId).ColecaoId;

    [Fact]
    public async Task O_Administrador_cria_e_renomeia_e_a_lista_sai_em_ordem_alfabetica()
    {
        using var resposta = await _base.Administrador.PostAsJsonAsync("/collections", new { nome = "  Segurança  " }, Ct);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var seguranca = (await resposta.Content.ReadFromJsonAsync<ColecaoJson>(Ct))!;
        Assert.Equal("Segurança", seguranca.Nome);
        var licitacoes = await _base.CriarColecao("Licitações");
        Assert.Equal([licitacoes, seguranca], await Listar());

        using var renomear = await _base.Administrador.PutAsJsonAsync($"/collections/{seguranca.Id}", new { nome = " Direito " }, Ct);

        Assert.Equal(HttpStatusCode.NoContent, renomear.StatusCode);
        Assert.Equal([seguranca with { Nome = "Direito" }, licitacoes], await Listar());
    }

    [Fact]
    public async Task Um_documento_muda_de_colecao_e_volta_a_ficar_sem()
    {
        var documento = await EnviarDocumento("Manual");
        Assert.Null(documento.ColecaoId);

        foreach (var destino in new Guid?[] { (await _base.CriarColecao("A")).Id, (await _base.CriarColecao("B")).Id, null })
        {
            await _base.Mover(documento.Id, destino);
            Assert.Equal(destino, await ColecaoDo(documento.Id));
        }
    }

    [Fact]
    public async Task Excluir_a_colecao_deixa_os_documentos_sem_colecao()
    {
        var colecao = await _base.CriarColecao("Manuais");
        var documento = await EnviarDocumento("Manual");
        await _base.Mover(documento.Id, colecao.Id);

        for (var i = 0; i < 2; i++) // excluir de novo não é erro
        {
            using var excluir = await _base.Administrador.DeleteAsync($"/collections/{colecao.Id}", Ct);
            Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        }

        Assert.Empty(await Listar());
        Assert.Null(await ColecaoDo(documento.Id));
        Assert.Equal("Pronto", (await _base.EsperarProcessar(documento.Id)).Status);
    }

    [Fact]
    public async Task Mover_ou_excluir_a_colecao_durante_o_processamento_nao_e_desfeito_pela_ingestao()
    {
        var (antiga, nova) = (await _base.CriarColecao("Antiga"), await _base.CriarColecao("Nova"));
        _base.Embeddings.Pausar();
        var documento = await EnviarDocumento("Manual");
        await _base.Mover(documento.Id, antiga.Id);
        await _base.Embeddings.EsperarPedido(Ct);

        // A ingestão já leu o documento: o que ela gravar no fim não pode trazer a coleção de antes.
        await _base.Mover(documento.Id, nova.Id);
        using (await _base.Administrador.DeleteAsync($"/collections/{antiga.Id}", Ct)) { }
        _base.Embeddings.Liberar();

        Assert.Equal("Pronto", (await _base.EsperarProcessar(documento.Id)).Status);
        Assert.Equal(nova.Id, await ColecaoDo(documento.Id));
    }

    [Fact]
    public async Task Sem_a_chave_de_administrador_nada_muda()
    {
        var colecao = await _base.CriarColecao("Manuais");
        var documento = await EnviarDocumento("Manual");
        var visitante = _base.Visitante;

        using var criar = await visitante.PostAsJsonAsync("/collections", new { nome = "Intrusa" }, Ct);
        using var renomear = await visitante.PutAsJsonAsync($"/collections/{colecao.Id}", new { nome = "Intrusa" }, Ct);
        using var excluir = await visitante.DeleteAsync($"/collections/{colecao.Id}", Ct);
        using var mover = await visitante.PutAsJsonAsync($"/documents/{documento.Id}/collection", new { colecaoId = colecao.Id }, Ct);

        Assert.All([criar, renomear, excluir, mover], r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
        Assert.Equal([colecao], await Listar());
        Assert.Null(await ColecaoDo(documento.Id));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Recusa_nome_vazio(string? nome)
    {
        var colecao = await _base.CriarColecao("Manuais");

        using var criar = await _base.Administrador.PostAsJsonAsync("/collections", new { nome }, Ct);
        using var renomear = await _base.Administrador.PutAsJsonAsync($"/collections/{colecao.Id}", new { nome }, Ct);

        foreach (var resposta in new[] { criar, renomear })
        {
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.Equal("Escreva o nome da coleção.", (await resposta.Content.ReadFromJsonAsync<ProblemaJson>(Ct))!.Detail);
        }
        Assert.Equal([colecao], await Listar());
    }

    [Fact]
    public async Task Colecao_ou_documento_que_nao_existe_responde_404()
    {
        var documento = await EnviarDocumento("Manual");

        using var renomear = await _base.Administrador.PutAsJsonAsync($"/collections/{Guid.NewGuid()}", new { nome = "Nova" }, Ct);
        using var moverParaNenhures = await _base.Administrador.PutAsJsonAsync($"/documents/{documento.Id}/collection", new { colecaoId = Guid.NewGuid() }, Ct);
        using var moverNinguem = await _base.Administrador.PutAsJsonAsync($"/documents/{Guid.NewGuid()}/collection", new { colecaoId = (Guid?)null }, Ct);

        Assert.All([renomear, moverParaNenhures, moverNinguem], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
