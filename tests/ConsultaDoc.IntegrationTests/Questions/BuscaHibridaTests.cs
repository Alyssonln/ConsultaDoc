using System.Net;
using System.Net.Http.Json;
using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Infrastructure;
using ConsultaDoc.Infrastructure.Persistence;
using ConsultaDoc.IntegrationTests.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ConsultaDoc.IntegrationTests.Questions;

/// <summary>A busca por palavra-chave e a fusão com a busca por significado, no Postgres real.</summary>
public sealed class BuscaHibridaTests(BaseFixture fixture) : IAsyncDisposable
{
    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> Enviar(string titulo, params string[][] paginas)
    {
        using var resposta = await BaseApi.Enviar(_base.Administrador, Pdfs.ComPaginas(paginas), $"{titulo}.pdf");
        var documento = await _base.EsperarProcessar((await resposta.Content.ReadFromJsonAsync<DocumentoJson>(Ct))!.Id);
        Assert.Equal("Pronto", documento.Status);
        return documento.Id;
    }

    private async Task<string> PromptDe(string pergunta, object? escopo = null)
    {
        _base.Chat.Pedidos.Clear();
        using var resposta = await _base.Visitante.PostAsJsonAsync("/ask", new { pergunta, escopo }, Ct);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("event: final", await resposta.Content.ReadAsStringAsync(Ct));
        return Assert.Single(_base.Chat.Pedidos).Single(m => m.Role == ChatRole.User).Text;
    }

    private async Task<List<T>> Consultar<T>(string sql, params object[] parametros)
    {
        await using var banco = NpgsqlDataSource.Create(_base.ConnectionString);
        await using var comando = banco.CreateCommand(sql);
        foreach (var valor in parametros)
            comando.Parameters.Add(new NpgsqlParameter { Value = valor });
        await using var linhas = await comando.ExecuteReaderAsync(Ct);
        var lista = new List<T>();
        while (await linhas.ReadAsync(Ct))
            lista.Add(linhas.GetFieldValue<T>(0));
        return lista;
    }

    [Theory]
    [InlineData("art. 5º", "artig 5")]
    [InlineData("artigo 5", "artig 5")]
    [InlineData("Arts. 5o", "artig 5")]
    [InlineData("NR-12", "nr12")]
    [InlineData("NR 12", "nr12")]
    [InlineData("NR12.", "nr12")]
    public async Task A_configuracao_pt_unaccent_da_o_mesmo_termo_as_varias_escritas(string texto, string termos)
    {
        var encontrados = await Consultar<string>(
            "SELECT unnest(lexemes) FROM ts_debug('pt_unaccent', $1)", TermNormalizer.Normalize(texto));

        Assert.Equal(termos, string.Join(' ', encontrados));
    }

    // Pelo tsvector: com o unaccent, o ts_debug mostra a palavra sem acento, e não o termo final.
    [Theory]
    [InlineData("recuperação", "'recuperaca':1")]
    [InlineData("recuperacao", "'recuperaca':1")]
    [InlineData("o que não são, já até será", "")] // palavras vazias com acento também saem
    public async Task A_configuracao_pt_unaccent_ignora_os_acentos(string texto, string termos) =>
        Assert.Equal(termos, Assert.Single(await Consultar<string>("SELECT to_tsvector('pt_unaccent', $1)::text", texto)));

    [Theory]
    [InlineData("O que diz a NR-12?")]
    [InlineData("o que diz a nr 12")]
    [InlineData("NR12")]
    [InlineData("Qual manutencao segue a NR 12 -prensas?")] // o hífen não pode virar uma negação
    public async Task Acha_a_sigla_escrita_de_outro_jeito_mesmo_longe_por_significado(string pergunta)
    {
        await EnviarManualComNr12NaPagina(20);
        Afastar(pergunta, "NR 12");

        Assert.Contains("pagina 20 ", await PromptDe(pergunta));
    }

    [Theory]
    [InlineData("O que diz o artigo 5?", "Conforme o art. 5\u00BA desta norma.")]
    [InlineData("qual o objetivo da iso 9001", "Certificada pela ISO 9001.")]
    [InlineData("A Lei 8.666/93 ainda vale?", "Compras conforme a norma 8.666 de 1993.")]
    [InlineData("Qual o custo-beneficio?", "Avaliar custo e prazo.")] // um termo composto não pode exigir todas as partes
    public async Task Acha_o_termo_escrito_de_outro_jeito(string pergunta, string linha)
    {
        await EnviarManualCom(linha, pagina: 20);
        Afastar(pergunta, "pagina 20 ");

        Assert.Contains("pagina 20 ", await PromptDe(pergunta));
    }

    // Palavras comuns da pergunta, repetidas em muitos trechos, não podem tirar a sigla dos candidatos.
    [Fact]
    public async Task Acha_a_sigla_mesmo_com_muitos_trechos_que_repetem_as_outras_palavras()
    {
        await Enviar("Normas", [.. Enumerable.Range(1, 41).Select(n => new[]
            { $"Texto da pagina {n} do manual, longo o bastante para virar um trecho.", n == 41 ? "Vale a NR 12 aqui." : "A norma exige cuidado e exige treino." })]);
        const string pergunta = "O que a NR-12 exige?";
        Afastar(pergunta, "NR 12");

        Assert.Contains("NR 12", await PromptDe(pergunta));
    }

    [Fact]
    public async Task Sem_a_sigla_no_escopo_valem_as_outras_palavras()
    {
        await EnviarManualCom("As prensas ficam no galpao.", pagina: 20);
        const string pergunta = "O que a NR-12 fala de prensas?";
        Afastar(pergunta, "prensas");

        Assert.Contains("prensas ficam", await PromptDe(pergunta));
    }

    [Fact]
    public async Task A_busca_por_palavra_chave_respeita_o_escopo()
    {
        await EnviarManualComNr12NaPagina(20);
        var outro = await Enviar("Outro", ["Este documento fala de ferias e de folgas, sem nenhuma norma citada."]);

        Assert.DoesNotContain("NR 12", await PromptDe("O que diz a NR-12?", new { tipo = "Documento", id = outro }));
    }

    [Fact]
    public async Task No_maximo_5_trechos_vem_de_um_mesmo_documento()
    {
        await EnviarManualComNr12NaPagina(20);
        await Enviar("Curto", ["Este documento curto tem uma pagina so, com texto suficiente para um trecho."]);

        var prompt = await PromptDe("Algo sem palavra em comum?");

        Assert.Equal(5, prompt.Split("Texto da pagina").Length - 1);
        Assert.Contains("documento curto", prompt);
    }

    [Fact]
    public async Task A_migracao_normaliza_os_trechos_que_ja_existiam()
    {
        string[] textos =
        [
            "Conforme o art. 5o da Lei no 8.666, a NR-12 vale.", "ARTS. 5o e 6o; a 3a turma; § 2o", "a norma NR-\n12 e a nr 35",
            "EM 2024, A LEI 8.666 e a ISO 9001", "state of the art, GPT-4o, guarda-chuva, custa - 12", "N.o 7 e n° 9, NR\u201110A e DOS 5",
            "NR-10/NR-12, NR - 35, custa - 7 e a Lei 8.666/93", "ART. 7o\n\nATÉ 10 de MÊS 12, Rio-São 5, pré-1988, KM 12",
        ];
        await using var db = _base.Services.CreateAsyncScope();
        var banco = db.ServiceProvider.GetRequiredService<ConsultaDocDbContext>();
        var migrador = banco.GetService<IMigrator>();
        await migrador.MigrateAsync("Colecoes", Ct);
        var documento = Guid.NewGuid();
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO "Documents" ("Id", "Title", "Status", "PageCount", "Sha256", "StorageKey", "CreatedAt")
            VALUES ({documento}, 'Antigo', 'Pronto', 1, 'hash', 'chave', now())
            """, Ct);
        for (var i = 0; i < textos.Length; i++)
            await banco.Database.ExecuteSqlAsync($"""
                INSERT INTO "Chunks" ("Id", "DocumentId", "Page", "Order", "Text", "Embedding")
                VALUES ({Guid.NewGuid()}, {documento}, 1, {i}, {textos[i]}, array_fill(0.1::real, ARRAY[768])::vector)
                """, Ct);

        await migrador.MigrateAsync(cancellationToken: Ct);

        var normalizados = await Consultar<string>("""SELECT "NormalizedText" FROM "Chunks" ORDER BY "Order" """);
        Assert.Equal(textos.Select(TermNormalizer.Normalize), normalizados);
        Assert.Equal([0], await Consultar<int>(
            """SELECT "Order" FROM "Chunks" WHERE "SearchVector" @@ to_tsquery('pt_unaccent', 'nr12 & artigo & 5')"""));
    }

    private Task<Guid> EnviarManualComNr12NaPagina(int pagina) => EnviarManualCom("Vale a NR 12 aqui.", pagina);

    private Task<Guid> EnviarManualCom(string linha, int pagina) => Enviar("Manual", [.. Enumerable.Range(1, pagina).Select(n => new[]
        { $"Texto da pagina {n} do manual, longo o bastante para virar um trecho.", n == pagina ? linha : "Sem mais." })]);

    /// <summary>Faz o trecho com <paramref name="marca"/> ser o mais distante da pergunta: só a palavra-chave o acha.</summary>
    private void Afastar(string pergunta, string marca)
    {
        var trecho = _base.Embeddings.Entradas.Single(e => e.Contains(marca));
        _base.Embeddings.Fixar(EmbeddingInput.ForQuery(pergunta), [.. FakeEmbeddingGenerator.Vetor(trecho).Select(v => -v)]);
    }

    [Fact]
    public async Task Com_vetores_reais_acha_a_sigla_que_a_busca_por_significado_deixa_de_fora()
    {
        Assert.SkipUnless(VetoresReais.Gravados, "Falta gravar vetores-reais.json: veja \"Vetores reais\" no README.");
        var vetores = VetoresReais.Ler();
        foreach (var (entrada, vetor) in vetores)
            _base.Embeddings.Fixar(entrada, vetor);
        await Enviar(VetoresReais.Titulo, VetoresReais.Paginas);
        Assert.All(_base.Embeddings.Entradas, entrada => Assert.Contains(entrada, vetores.Keys)); // senão, grave de novo

        // A premissa do teste: por cosseno, o trecho certo não chega aos 8. Os vetores do Gemini têm norma 1.
        var pergunta = vetores[EmbeddingInput.ForQuery(VetoresReais.Pergunta)];
        var porCosseno = _base.Embeddings.Entradas.OrderByDescending(e => vetores[e].Zip(pergunta, (a, b) => a * b).Sum()).ToList();
        Assert.True(porCosseno.FindIndex(e => e.Contains(VetoresReais.TrechoCerto)) >= 8, "O trecho certo já está entre os 8 por cosseno.");

        Assert.Contains(VetoresReais.TrechoCerto, await PromptDe(VetoresReais.Pergunta));
    }

    /// <summary>
    /// Chama o Gemini, com a chave dos User Secrets da API. Só roda a pedido (<c>-explicit only</c>), quando os textos
    /// de <see cref="VetoresReais"/> mudam.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task Gravar_os_vetores_reais()
    {
        await Enviar(VetoresReais.Titulo, VetoresReais.Paginas);
        List<string> entradas = [.. _base.Embeddings.Entradas, EmbeddingInput.ForQuery(VetoresReais.Pergunta)];

        var configuracao = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:consultadoc"] = ApiFactory.BancoInacessivel })
            .Build();
        await using var servicos = new ServiceCollection().AddSingleton<IConfiguration>(configuracao)
            .AddInfrastructure(configuracao).BuildServiceProvider();
        var vetores = await servicos.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>()
            .GenerateAsync(entradas, cancellationToken: Ct);

        VetoresReais.Gravar(entradas.Zip(vetores, (entrada, vetor) => (entrada, vetor.Vector.ToArray())));
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();
}
