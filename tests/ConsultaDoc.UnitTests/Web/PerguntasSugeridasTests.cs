using AngleSharp.Dom;
using Bunit;
using ConsultaDoc.Web;
using ConsultaDoc.Web.Layout;
using ConsultaDoc.Web.Pages;
using ConsultaDoc.Web.Questions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>As perguntas sugeridas na tela inicial e a edição delas na gaveta, a partir da página inteira.</summary>
public sealed class PerguntasSugeridasTests : BunitContext, IAsyncLifetime
{
    private readonly ApiStub _api = new();

    public PerguntasSugeridasTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
        Services.AddConsultaDocState();
        _api.Sugeridas.Add((Guid.NewGuid(), "O que é HNSW?"));
        _api.Sugeridas.Add((Guid.NewGuid(), "Como implementar RAG em .NET?"));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private IRenderedComponent<MainLayout> Abrir() => Render<MainLayout>(pagina => pagina.Add(p => p.Body, body =>
    {
        body.OpenComponent<Home>(0);
        body.CloseComponent();
    }));

    private static string[] Chips(IRenderedComponent<MainLayout> pagina) =>
        [.. pagina.FindAll("button.suggestion").Select(chip => chip.TextContent.Trim())];

    private static IElement Botao(IRenderedComponent<MainLayout> pagina, string texto) =>
        pagina.FindAll("button").First(b => b.TextContent.Contains(texto));

    private IRenderedComponent<MainLayout> AbrirGaveta(bool administrador = true)
    {
        if (administrador)
            JSInterop.Setup<string?>("sessionStorage.getItem", _ => true).SetResult(ApiStub.Chave);
        var pagina = Abrir();
        Botao(pagina, "Documentos").Click();
        if (administrador)
            pagina.WaitForAssertion(() => Assert.Equal(2, pagina.FindAll(".suggestion-row").Count));
        return pagina;
    }

    private static void Adicionar(IRenderedComponent<MainLayout> pagina, string texto)
    {
        pagina.Find(".suggestion-add input").Input(texto);
        pagina.Find(".suggestion-add").Submit();
    }

    [Fact]
    public void A_tela_inicial_mostra_os_chips_e_o_clique_envia_a_pergunta()
    {
        var pagina = Abrir();
        pagina.WaitForAssertion(() => Assert.Equal(["O que é HNSW?", "Como implementar RAG em .NET?"], Chips(pagina)));

        pagina.FindAll("button.suggestion")[0].Click();

        pagina.WaitForAssertion(() => Assert.Equal("O que é HNSW?", pagina.Find(".answer-question").TextContent));
        Assert.Contains("HNSW", Assert.Single(_api.Perguntas));
        Assert.Equal("O que é HNSW?", pagina.Find(".question-box input").GetAttribute("value"));
    }

    [Theory]
    [InlineData(0, "0 documentos prontos")]
    [InlineData(1, "1 documento pronto")]
    [InlineData(2, "2 documentos prontos")]
    public void A_tela_inicial_conta_so_os_documentos_prontos(int prontos, string contagem)
    {
        for (var i = 0; i < prontos; i++)
            _api.Documentos.Add(ApiStub.Documento($"Manual {i}", "Pronto"));
        _api.Documentos.Add(ApiStub.Documento("Escaneado", "Erro", erro: "Sem texto."));

        var pagina = Abrir();

        pagina.WaitForAssertion(() => Assert.Equal($"{contagem} · 0 coleções", pagina.Find(".home-stats").TextContent.Trim()));
    }

    [Fact]
    public void O_Administrador_adiciona_e_remove_na_gaveta_e_a_tela_inicial_acompanha()
    {
        var pagina = AbrirGaveta();

        Adicionar(pagina, "Quando roda o backup?");
        pagina.WaitForAssertion(() =>
            Assert.Equal(["O que é HNSW?", "Como implementar RAG em .NET?", "Quando roda o backup?"], Chips(pagina)));
        Assert.Equal("", pagina.Find(".suggestion-add input").GetAttribute("value") ?? "");

        pagina.Find(".suggestion-row button").Click();
        pagina.WaitForAssertion(() => Assert.Equal(["Como implementar RAG em .NET?", "Quando roda o backup?"], Chips(pagina)));
        Assert.Equal(["Como implementar RAG em .NET?", "Quando roda o backup?"], _api.Sugeridas.Select(s => s.Texto));
    }

    [Fact]
    public async Task Uma_consulta_antiga_que_chega_atrasada_nao_desfaz_a_edicao()
    {
        var pagina = AbrirGaveta();
        var sugeridas = Services.GetRequiredService<SuggestedQuestions>();
        var atraso = _api.AtrasoDasSugeridas = new TaskCompletionSource();
        var consulta = pagina.InvokeAsync(sugeridas.RefreshAsync);

        Adicionar(pagina, "Quando roda o backup?");
        pagina.WaitForAssertion(() => Assert.Equal(3, Chips(pagina).Length));
        atraso.SetResult();
        await consulta;

        Assert.Equal(["O que é HNSW?", "Como implementar RAG em .NET?", "Quando roda o backup?"], Chips(pagina));
    }

    [Fact]
    public void Nao_adiciona_pergunta_vazia()
    {
        var pagina = AbrirGaveta();

        Adicionar(pagina, "   ");

        Assert.Equal(2, _api.Sugeridas.Count);
    }

    [Fact]
    public void O_Visitante_nao_ve_a_edicao()
    {
        var pagina = AbrirGaveta(administrador: false);

        pagina.WaitForAssertion(() => Assert.Equal(2, Chips(pagina).Length));
        Assert.Empty(pagina.FindAll(".suggestion-row, .suggestion-add"));
    }

    [Fact]
    public void Se_a_chave_deixou_de_valer_avisa_e_sai_do_modo_Administrador()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", _ => true).SetResult("chave-antiga");
        var pagina = Abrir();
        Botao(pagina, "Documentos").Click();
        pagina.WaitForAssertion(() => Assert.Equal(2, pagina.FindAll(".suggestion-row").Count));

        Adicionar(pagina, "Quando roda o backup?");

        pagina.WaitForAssertion(() =>
        {
            Assert.Contains("Chave de administrador inválida. Entre de novo.", pagina.Markup);
            Assert.Empty(pagina.FindAll(".suggestion-add"));
        });
        Assert.Equal(2, Chips(pagina).Length);
    }

    [Fact]
    public void Se_a_API_nao_responde_avisa_e_mantem_o_texto_digitado()
    {
        var pagina = AbrirGaveta();
        _api.ForaDoAr = true;

        Adicionar(pagina, "Quando roda o backup?");

        pagina.WaitForAssertion(() => Assert.Contains("Não foi possível salvar as perguntas sugeridas. Tente de novo.", pagina.Markup));
        Assert.Equal("Quando roda o backup?", pagina.Find(".suggestion-add input").GetAttribute("value"));
        Assert.Equal(2, Chips(pagina).Length);
    }

    async ValueTask IAsyncDisposable.DisposeAsync() => await base.DisposeAsync();
}
