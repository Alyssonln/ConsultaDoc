using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using ConsultaDoc.IntegrationTests.Documents;
using Microsoft.Extensions.AI;
using Npgsql;

namespace ConsultaDoc.IntegrationTests.Questions;

/// <summary>Da pergunta ao evento final, com o LLM e os embeddings falsos.</summary>
public sealed class PerguntaTests(BaseFixture fixture) : IAsyncDisposable
{
    private const string Pergunta = "Quando roda o backup?";

    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Pagina(int numero) => $"Esta e a pagina numero {numero} do manual, com texto suficiente para virar um trecho.";

    private async Task<DocumentoJson> EnviarManual(int paginas, string titulo = "Manual")
    {
        var pdf = Pdfs.ComPaginas([.. Enumerable.Range(1, paginas).Select(n => new[] { Pagina(n), $"Documento {titulo}." })]);
        using var resposta = await BaseApi.Enviar(_base.Administrador, pdf, $"{titulo}.pdf");
        var enviado = (await resposta.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!;
        var documento = await _base.EsperarProcessar(enviado.Id);
        Assert.Equal("Pronto", documento.Status);
        return documento;
    }

    /// <summary>Faz a pergunta ter o mesmo vetor da página, que passa a ser o trecho mais próximo.</summary>
    private void AproximarPerguntaDa(int pagina)
    {
        var entrada = _base.Embeddings.Entradas.Single(e => e.Contains($"pagina numero {pagina} do"));
        _base.Embeddings.Fixar($"task: search result | query: {Pergunta}", FakeEmbeddingGenerator.Vetor(entrada));
    }

    /// <summary>Sem <paramref name="escopo"/>, a pergunta vale para todos os documentos.</summary>
    private async Task<List<(string Tipo, JsonElement Dados)>> Perguntar(object? escopo = null)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/ask") { Content = JsonContent.Create(new { pergunta = Pergunta, escopo }) };
        using var resposta = await _base.Visitante.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, Ct);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("text/event-stream", resposta.Content.Headers.ContentType?.MediaType);

        var eventos = new List<(string, JsonElement)>();
        await foreach (var evento in SseParser.Create(await resposta.Content.ReadAsStreamAsync(Ct)).EnumerateAsync(Ct))
            eventos.Add((evento.EventType, JsonElement.Parse(evento.Data)));
        return eventos;
    }

    private string PromptDoUsuario() => Assert.Single(_base.Chat.Pedidos).Single(m => m.Role == ChatRole.User).Text;

    [Fact]
    public async Task O_evento_final_traz_o_texto_renumerado_e_so_as_citacoes_usadas()
    {
        var manual = await EnviarManual(paginas: 3);
        AproximarPerguntaDa(pagina: 2);
        _base.Chat.Pedacos = ["O backup [9] roda", " à noite [1].\n", "- Sempre [1][7]."];
        _base.Chat.Uso = new UsageDetails { InputTokenCount = 1200, OutputTokenCount = 34 };

        var eventos = await Perguntar();

        // Durante o streaming, o texto sai como o LLM escreveu.
        Assert.Equal(["texto", "texto", "texto", "final"], eventos.Select(e => e.Tipo));
        Assert.Equal(_base.Chat.Pedacos, eventos.SkipLast(1).Select(e => e.Dados.GetProperty("texto").GetString()));

        var final = eventos[^1].Dados;
        Assert.Equal("Respondida", final.GetProperty("status").GetString());
        Assert.Equal("O backup roda à noite [1].\n- Sempre [1].", final.GetProperty("texto").GetString());
        var citacao = Assert.Single(final.GetProperty("citacoes").EnumerateArray());
        Assert.Equal(1, citacao.GetProperty("numero").GetInt32());
        Assert.Equal(manual.Id, citacao.GetProperty("documentoId").GetGuid());
        Assert.Equal("Manual", citacao.GetProperty("tituloDocumento").GetString());
        Assert.Equal(2, citacao.GetProperty("pagina").GetInt32());
        Assert.StartsWith("Esta e a pagina numero 2 do manual", citacao.GetProperty("textoTrecho").GetString());
        Assert.Equal(FakeChatClient.Modelo, final.GetProperty("modelo").GetString());
        Assert.Equal(1200, final.GetProperty("tokensEntrada").GetInt64());
        Assert.Equal(34, final.GetProperty("tokensSaida").GetInt64());
        Assert.True(final.GetProperty("latenciaMs").GetInt64() >= 0);
        Assert.Matches("^[0-9a-f]{32}$", final.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task As_citacoes_seguem_a_ordem_em_que_aparecem_no_texto()
    {
        await EnviarManual(paginas: 3);
        AproximarPerguntaDa(pagina: 3);
        _base.Chat.Pedacos = ["Um [2]. Dois [1]."];

        var final = (await Perguntar())[^1].Dados;

        Assert.Equal("Um [1]. Dois [2].", final.GetProperty("texto").GetString());
        var citacoes = final.GetProperty("citacoes").EnumerateArray().ToList();
        Assert.Equal([1, 2], citacoes.Select(c => c.GetProperty("numero").GetInt32()));
        Assert.NotEqual(3, citacoes[0].GetProperty("pagina").GetInt32());
        Assert.Equal(3, citacoes[1].GetProperty("pagina").GetInt32());
    }

    [Fact]
    public async Task Vao_ao_LLM_os_8_trechos_mais_proximos_numerados_com_a_pergunta()
    {
        await EnviarManual(paginas: 10);
        AproximarPerguntaDa(pagina: 7);

        await Perguntar();

        var prompt = PromptDoUsuario();
        Assert.Contains(Pergunta, prompt);
        for (var numero = 1; numero <= 8; numero++)
            Assert.Contains($"[{numero}]", prompt);
        Assert.DoesNotContain("[9]", prompt);
        Assert.InRange(prompt.IndexOf("pagina numero 7"), prompt.IndexOf("[1]"), prompt.IndexOf("[2]"));
    }

    [Fact]
    public async Task Documento_com_vetores_de_outro_modelo_fica_fora_da_busca()
    {
        await EnviarManual(paginas: 2, "Atual");
        await EnviarManual(paginas: 3, "Antigo");
        await using (var banco = NpgsqlDataSource.Create(_base.ConnectionString))
        await using (var comando = banco.CreateCommand("""UPDATE "Documents" SET "EmbeddingModel" = 'modelo-antigo' WHERE "Title" = 'Antigo'"""))
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(Ct));

        await Perguntar();

        var prompt = PromptDoUsuario();
        Assert.Contains("Documento Atual.", prompt);
        Assert.DoesNotContain("Documento Antigo.", prompt);
    }

    [Fact]
    public async Task A_pergunta_so_ve_os_trechos_do_escopo()
    {
        // 10 páginas fora do escopo: sem o filtro, elas tomariam vagas dos 8 trechos.
        await EnviarManual(paginas: 10, "Solto");
        var (alfa, beta) = (await EnviarManual(paginas: 2, "Alfa"), await EnviarManual(paginas: 2, "Beta"));
        var colecao = await _base.CriarColecao("Manuais");
        await _base.Mover(alfa.Id, colecao.Id);
        await _base.Mover(beta.Id, colecao.Id);
        _base.Chat.Pedacos = [string.Concat(Enumerable.Range(1, 8).Select(n => $"Item [{n}]. "))];

        Assert.Equal([alfa.Id, alfa.Id, beta.Id, beta.Id], await DocumentosCitados(new { tipo = "Colecao", id = colecao.Id }));
        Assert.Equal([beta.Id, beta.Id], await DocumentosCitados(new { tipo = "Documento", id = beta.Id }));
        Assert.Equal(8, (await DocumentosCitados(new { tipo = "Todos" })).Count);

        async Task<List<Guid>> DocumentosCitados(object escopo) =>
            [.. (await Perguntar(escopo))[^1].Dados.GetProperty("citacoes").EnumerateArray()
                .Select(c => c.GetProperty("documentoId").GetGuid()).Order()];
    }

    [Fact]
    public async Task Escopo_sem_documento_Pronto_devolve_SemDocumentos_sem_busca_e_sem_LLM()
    {
        await VerificarSemDocumentos(null); // base vazia

        await EnviarManual(paginas: 1);
        var vazia = await _base.CriarColecao("Vazia");
        using var envio = await BaseApi.Enviar(_base.Administrador, Pdfs.ComPaginas(["x"]), "Escaneado.pdf");
        var escaneado = await _base.EsperarProcessar((await envio.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!.Id);
        Assert.Equal("Erro", escaneado.Status);

        await VerificarSemDocumentos(new { tipo = "Colecao", id = vazia.Id });
        await VerificarSemDocumentos(new { tipo = "Documento", id = escaneado.Id });
        await VerificarSemDocumentos(new { tipo = "Colecao", id = Guid.NewGuid() }); // excluída enquanto o Visitante escrevia

        async Task VerificarSemDocumentos(object? escopo)
        {
            var embeddings = _base.Embeddings.Entradas.Count;

            var (tipo, final) = Assert.Single(await Perguntar(escopo));

            Assert.Equal("final", tipo);
            Assert.Equal("SemDocumentos", final.GetProperty("status").GetString());
            Assert.Equal("Não há documentos prontos neste escopo.", final.GetProperty("texto").GetString());
            Assert.Empty(final.GetProperty("citacoes").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, final.GetProperty("modelo").ValueKind);
            Assert.Empty(_base.Chat.Pedidos);
            Assert.Equal(embeddings, _base.Embeddings.Entradas.Count);
        }
    }

    [Fact]
    public async Task So_com_documentos_de_outro_modelo_de_embedding_tambem_e_SemDocumentos()
    {
        await EnviarManual(paginas: 1);
        await using (var banco = NpgsqlDataSource.Create(_base.ConnectionString))
        await using (var comando = banco.CreateCommand("""UPDATE "Documents" SET "EmbeddingModel" = 'modelo-antigo'"""))
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(Ct));

        var final = (await Perguntar())[^1].Dados;

        Assert.Equal("SemDocumentos", final.GetProperty("status").GetString());
        Assert.Empty(_base.Chat.Pedidos);
    }

    // Acontece se o Administrador move o último documento da coleção entre a conferência do escopo e a busca.
    [Fact]
    public async Task Se_a_busca_nao_traz_nenhum_trecho_o_LLM_nao_e_chamado()
    {
        await EnviarManual(paginas: 1);
        await using (var banco = NpgsqlDataSource.Create(_base.ConnectionString))
        await using (var comando = banco.CreateCommand("""DELETE FROM "Chunks" """))
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(Ct));

        var final = (await Perguntar())[^1].Dados;

        Assert.Equal("SemDocumentos", final.GetProperty("status").GetString());
        Assert.Empty(_base.Chat.Pedidos);
    }

    [Theory]
    [InlineData("Pasta", true)]
    [InlineData(null, true)]
    [InlineData("Colecao", false)]
    [InlineData("Documento", false)]
    public async Task Recusa_escopo_invalido(string? tipo, bool comId)
    {
        var escopo = new { tipo, id = comId ? Guid.NewGuid() : (Guid?)null };
        using var resposta = await _base.Visitante.PostAsJsonAsync("/ask", new { pergunta = Pergunta, escopo }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Escopo inválido.", (await resposta.Content.ReadFromJsonAsync<ProblemaJson>(Ct))!.Detail);
        Assert.Empty(_base.Chat.Pedidos);
    }

    [Fact]
    public async Task Sem_citacao_valida_continua_Respondida_e_os_tokens_podem_vir_vazios()
    {
        await EnviarManual(paginas: 1);
        _base.Chat.Pedacos = ["O backup roda à noite [5]."];

        var final = (await Perguntar())[^1].Dados;

        Assert.Equal("Respondida", final.GetProperty("status").GetString());
        Assert.Equal("O backup roda à noite.", final.GetProperty("texto").GetString());
        Assert.Empty(final.GetProperty("citacoes").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, final.GetProperty("tokensEntrada").ValueKind);
        Assert.Equal(JsonValueKind.Null, final.GetProperty("tokensSaida").ValueKind);
    }

    [Fact]
    public async Task Se_o_provedor_cai_o_ultimo_evento_e_erro_sem_detalhes_internos()
    {
        await EnviarManual(paginas: 1);
        _base.Chat.Pedacos = ["O backup"];
        _base.Chat.CaiNoFim = true;

        var eventos = await Perguntar();

        Assert.Equal(["texto", "erro"], eventos.Select(e => e.Tipo));
        Assert.Equal("Não foi possível concluir a resposta. Tente novamente.", eventos[^1].Dados.GetProperty("mensagem").GetString());
    }

    [Theory]
    [InlineData("O backup roda", "length")]
    [InlineData("O backup roda", "content_filter")]
    [InlineData("", "stop")]
    public async Task Resposta_cortada_ou_vazia_termina_em_erro(string texto, string motivo)
    {
        await EnviarManual(paginas: 1);
        _base.Chat.Pedacos = [texto];
        _base.Chat.Motivo = new ChatFinishReason(motivo);

        var eventos = await Perguntar();

        Assert.Equal("erro", eventos[^1].Tipo);
        Assert.DoesNotContain(eventos, e => e.Tipo == "final");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Recusa_pergunta_vazia(string? pergunta)
    {
        using var resposta = await _base.Visitante.PostAsJsonAsync("/ask", new { pergunta }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Escreva uma pergunta.", (await resposta.Content.ReadFromJsonAsync<ProblemaJson>(Ct))!.Detail);
        Assert.Empty(_base.Chat.Pedidos);
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
