using System.Net;
using System.Net.Http.Json;
using ConsultaDoc.IntegrationTests.Documents;

namespace ConsultaDoc.IntegrationTests.Questions;

/// <summary>A lista de perguntas sugeridas: qualquer um lê, só o Administrador edita.</summary>
public sealed class PerguntasSugeridasTests(BaseFixture fixture) : IAsyncDisposable
{
    private const string Rota = "/suggested-questions";

    private static readonly string[] Iniciais =
    [
        "Como implementar RAG em .NET?",
        "O que é a interface IChatClient e para que ela serve?",
        "O que é HNSW e por que ele é usado na busca vetorial?",
        "Qual estratégia de busca é recomendada para RAG: busca híbrida, HyDE ou reescrita de consulta?",
    ];

    private readonly BaseApi _base = fixture.CriarApi();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<List<SugeridaJson>> Listar() => (await _base.Visitante.GetFromJsonAsync<List<SugeridaJson>>(Rota, Ct))!;

    private async Task<string[]> Textos() => [.. (await Listar()).Select(s => s.Texto)];

    [Fact]
    public async Task O_Visitante_ve_a_lista_inicial_na_ordem() => Assert.Equal(Iniciais, await Textos());

    [Fact]
    public async Task O_Administrador_adiciona_no_fim_da_lista()
    {
        using var resposta = await _base.Administrador.PostAsJsonAsync(Rota, new { texto = "  Quando roda o backup?  " }, Ct);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<SugeridaJson>(Ct);
        Assert.Equal("Quando roda o backup?", criada!.Texto);
        Assert.Equal(criada, (await Listar())[^1]);
        Assert.Equal(Iniciais.Append("Quando roda o backup?"), await Textos());
    }

    [Fact]
    public async Task O_Administrador_remove_e_remover_de_novo_nao_e_erro()
    {
        var segunda = (await Listar())[1];

        for (var i = 0; i < 2; i++)
        {
            using var resposta = await _base.Administrador.DeleteAsync($"{Rota}/{segunda.Id}", Ct);
            Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        }

        Assert.Equal(Iniciais.Where(texto => texto != segunda.Texto), await Textos());
    }

    [Fact]
    public async Task Sem_a_chave_de_administrador_nada_muda()
    {
        using var adicionar = await _base.Visitante.PostAsJsonAsync(Rota, new { texto = "Intrusa?" }, Ct);
        using var remover = await _base.Visitante.DeleteAsync($"{Rota}/{(await Listar())[0].Id}", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, adicionar.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, remover.StatusCode);
        Assert.Equal(Iniciais, await Textos());
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Recusa_pergunta_vazia(string? texto)
    {
        using var resposta = await _base.Administrador.PostAsJsonAsync(Rota, new { texto }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Escreva uma pergunta.", (await resposta.Content.ReadFromJsonAsync<ProblemaJson>(Ct))!.Detail);
        Assert.Equal(Iniciais, await Textos());
    }

    public ValueTask DisposeAsync() => _base.DisposeAsync();

    private sealed record SugeridaJson(Guid Id, string Texto);
}
