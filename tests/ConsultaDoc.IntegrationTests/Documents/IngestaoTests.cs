using System.Net;
using System.Net.Http.Json;
using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>Do 202 até Pronto: o PDF no storage, os trechos e os vetores no banco.</summary>
public sealed class IngestaoTests(BaseFixture fixture) : IAsyncDisposable
{
    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly byte[] Manual = Pdfs.ComPaginas(
        ["O servidor deve ser reiniciado a cada atuali-", "zacao de seguranca publicada pela equipe."],
        ["7"],
        ["O backup diario roda sempre depois da meia-noite no servidor principal."]);

    private async Task<DocumentoJson> Enviar(byte[] arquivo, string nome)
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, arquivo, nome);
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!;
    }

    private async Task<List<T>> Consultar<T>(string sql, Func<NpgsqlDataReader, T> ler)
    {
        await using var banco = NpgsqlDataSource.Create(_base.ConnectionString);
        await using var comando = banco.CreateCommand(sql);
        await using var leitor = await comando.ExecuteReaderAsync(Ct);
        var linhas = new List<T>();
        while (await leitor.ReadAsync(Ct))
            linhas.Add(ler(leitor));
        return linhas;
    }

    [Fact]
    public async Task Um_pdf_valido_responde_202_aparece_como_Processando_e_vira_Pronto()
    {
        _base.Embeddings.Pausar();

        var enviado = await Enviar(Manual, "Manual do servidor.pdf");

        Assert.Equal(new DocumentoJson(enviado.Id, "Manual do servidor", "Processando", 3, null), enviado);
        Assert.Equal(enviado, Assert.Single(await _base.Listar()));

        _base.Embeddings.Liberar();
        Assert.Equal(enviado with { Status = "Pronto" }, await _base.EsperarProcessar(enviado.Id));
    }

    [Fact]
    public async Task Grava_os_trechos_com_pagina_ordem_e_vetor()
    {
        var enviado = await Enviar(Manual, "Manual do servidor.pdf");
        await _base.EsperarProcessar(enviado.Id);

        var trechos = await Consultar(
            """SELECT "Page", "Order", "Text", "Embedding"::text FROM "Chunks" ORDER BY "Page", "Order" """,
            r => (Pagina: r.GetInt32(0), Ordem: r.GetInt32(1), Texto: r.GetString(2), Vetor: r.GetString(3)));

        // A página 2 só tem o número "7": não gera trecho.
        Assert.Equal([(1, 0), (3, 0)], trechos.Select(t => (t.Pagina, t.Ordem)));
        Assert.Equal("O servidor deve ser reiniciado a cada atualizacao de seguranca publicada pela equipe.", trechos[0].Texto);
        Assert.Equal("O backup diario roda sempre depois da meia-noite no servidor principal.", trechos[1].Texto);

        // O título entra no embedding, no formato de tarefa de documento do gemini-embedding-2, mas não no texto guardado.
        var esperado = FakeEmbeddingGenerator.Vetor($"title: Manual do servidor | text: {trechos[0].Texto}");
        var gravado = trechos[0].Vetor.Trim('[', ']').Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(esperado, gravado);
    }

    [Fact]
    public async Task Pagina_de_duas_colunas_e_lida_uma_coluna_por_vez()
    {
        string[] esquerda = ["A primeira coluna explica", "como configurar o servidor", "antes de receber acessos."];
        string[] direita = ["A segunda coluna descreve", "como restaurar um backup", "depois de alguma falha."];
        var enviado = await Enviar(Pdfs.ComDuasColunas(esquerda, direita), "Duas colunas.pdf");
        await _base.EsperarProcessar(enviado.Id);

        var texto = Assert.Single(await Consultar("""SELECT "Text" FROM "Chunks" """, r => r.GetString(0)));

        Assert.Equal(string.Join(' ', [.. esquerda, .. direita]), string.Join(' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
    }

    [Fact]
    public async Task Guarda_o_pdf_original_no_storage()
    {
        var enviado = await Enviar(Manual, "Manual do servidor.pdf");

        var storage = _base.Services.GetRequiredService<IPdfStorage>();
        await using var pdf = await storage.OpenAsync(Document.StorageKeyFor(enviado.Id), Ct);
        using var copia = new MemoryStream();
        await pdf.CopyToAsync(copia, Ct);

        Assert.Equal(Manual, copia.ToArray());
    }

    [Fact]
    public async Task As_migracoes_criam_a_extensao_vector_e_o_indice_HNSW_de_cosseno()
    {
        Assert.Equal(["vector"], await Consultar("SELECT extname FROM pg_extension WHERE extname = 'vector'", r => r.GetString(0)));
        var indice = Assert.Single(await Consultar(
            "SELECT indexdef FROM pg_indexes WHERE indexdef LIKE '%hnsw%'", r => r.GetString(0)));
        Assert.Contains("vector_cosine_ops", indice);
        Assert.Equal(["vector(768)"], await Consultar(
            """SELECT format_type(atttypid, atttypmod) FROM pg_attribute WHERE attrelid = '"Chunks"'::regclass AND attname = 'Embedding'""",
            r => r.GetString(0)));
    }

    [Fact]
    public async Task Falha_no_embedding_vira_Erro_e_a_fila_continua()
    {
        var comFalha = await Enviar(Pdfs.ComPaginas([$"Este documento cita {FakeEmbeddingGenerator.Falha} e por isso falha."]), "falha.pdf");
        var seguinte = await Enviar(Manual, "Manual do servidor.pdf");

        var falhou = await _base.EsperarProcessar(comFalha.Id);

        Assert.Equal("Erro", falhou.Status);
        Assert.Equal("Não foi possível gerar os vetores do documento.", falhou.Erro);
        Assert.Equal("Pronto", (await _base.EsperarProcessar(seguinte.Id)).Status);
    }

    [Fact]
    public async Task Pdf_sem_texto_vira_Erro()
    {
        var enviado = await Enviar(Pdfs.ComPaginasVazias(2), "escaneado.pdf");

        var documento = await _base.EsperarProcessar(enviado.Id);

        Assert.Equal("Erro", documento.Status);
        Assert.Equal("O PDF não tem texto suficiente (parece escaneado).", documento.Erro);
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
