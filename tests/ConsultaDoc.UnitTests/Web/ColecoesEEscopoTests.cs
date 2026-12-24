using AngleSharp.Dom;
using Bunit;
using ConsultaDoc.Web;
using ConsultaDoc.Web.Layout;
using ConsultaDoc.Web.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>O seletor de Escopo na caixa de pergunta e as coleções na gaveta, a partir da página inteira.</summary>
public sealed class ColecoesEEscopoTests : BunitContext, IAsyncLifetime
{
    private static readonly Guid Direito = Guid.NewGuid();
    private static readonly Guid Seguranca = Guid.NewGuid();
    private static readonly Guid Lei = Guid.NewGuid();
    private static readonly Guid Manual = Guid.NewGuid();

    private readonly ApiStub _api = new();
    private readonly RespostaSse _resposta = new();

    public ColecoesEEscopoTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
        Services.AddConsultaDocState();
        _api.AoPerguntar = _resposta.Resposta;
        _api.Colecoes.Add((Direito, "Direito"));
        _api.Colecoes.Add((Seguranca, "Segurança"));
        _api.Documentos.Add(ApiStub.Documento("Manual", "Pronto", id: Manual));
        _api.Documentos.Add(ApiStub.Documento("Lei", "Pronto", id: Lei, colecaoId: Direito));
        _api.Documentos.Add(ApiStub.Documento("Edital", "Processando", colecaoId: Direito));
        _api.Documentos.Add(ApiStub.Documento("Escaneado", "Erro", erro: "Sem texto."));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private IRenderedComponent<MainLayout> Abrir()
    {
        var pagina = Render<MainLayout>(p => p.Add(l => l.Body, body =>
        {
            body.OpenComponent<Home>(0);
            body.CloseComponent();
        }));
        pagina.WaitForElement(".home-stats");
        return pagina;
    }

    private IRenderedComponent<MainLayout> AbrirGaveta(bool administrador = false)
    {
        if (administrador)
            JSInterop.Setup<string?>("sessionStorage.getItem", _ => true).SetResult(ApiStub.Chave);
        var pagina = Abrir();
        pagina.FindAll("button").First(b => b.TextContent.Contains("Documentos (")).Click();
        pagina.WaitForElement(".doc-row");
        return pagina;
    }

    private static void Clicar(IRenderedComponent<MainLayout> pagina, string rotulo) => pagina.WaitForElement($"[aria-label='{rotulo}']").Click();

    private static List<IElement> Opcoes(IRenderedComponent<MainLayout> pagina)
    {
        pagina.WaitForElement(".mud-popover-open .mud-menu-item");
        return [.. pagina.FindAll(".mud-popover-open .mud-menu-item")];
    }

    private static void Escolher(IRenderedComponent<MainLayout> pagina, string opcao) =>
        Opcoes(pagina).Single(o => o.TextContent.Trim() == opcao).Click();

    private static void EsperarEscopo(IRenderedComponent<MainLayout> pagina, string rotulo) =>
        pagina.WaitForAssertion(() => Assert.Equal(rotulo, pagina.Find(".scope-label").TextContent));

    private static void Nomear(IRenderedComponent<MainLayout> pagina, string nome)
    {
        pagina.WaitForElement(".collection-name input").Input(nome);
        pagina.Find("#collection-name-form").Submit();
    }

    private static string[] Grupos(IRenderedComponent<MainLayout> pagina) =>
        [.. pagina.FindAll(".doc-group").Select(g =>
            $"{g.QuerySelector(".doc-group-name")!.TextContent}: {string.Join(", ", g.QuerySelectorAll(".doc-title").Select(t => t.TextContent))}")];

    [Fact]
    public void O_seletor_oferece_todos_colecoes_e_documentos_e_desabilita_os_que_nao_estao_Prontos()
    {
        var pagina = Abrir();
        EsperarEscopo(pagina, "Todos os documentos");

        pagina.Find("button.scope-button").Click();

        var opcoes = Opcoes(pagina);
        Assert.Equal(
            ["Todos os documentos", "Direito", "Segurança", "Manual", "Lei", "Edital · Processando", "Escaneado · Erro"],
            opcoes.Select(o => o.TextContent.Trim()));
        Assert.Equal(["Edital · Processando", "Escaneado · Erro"],
            opcoes.Where(o => o.ClassList.Contains("mud-disabled")).Select(o => o.TextContent.Trim()));
    }

    [Fact]
    public void A_pergunta_vai_com_o_escopo_escolhido()
    {
        var pagina = Abrir();
        pagina.Find("button.scope-button").Click();
        Escolher(pagina, "Direito");
        EsperarEscopo(pagina, "Direito");

        pagina.Find(".question-box input").Input("Qual o prazo?");
        pagina.Find(".question-box").Submit();

        pagina.WaitForAssertion(() => Assert.Equal("Direito", pagina.Find(".answer-scope").TextContent));
        Assert.Contains($$"""
            "escopo":{"tipo":"Colecao","id":"{{Direito}}"}
            """, Assert.Single(_api.Perguntas));
        EsperarEscopo(pagina, "Direito"); // a caixa mudou de lugar
    }

    [Fact]
    public void Sem_documentos_prontos_mostra_um_estado_vazio_proprio()
    {
        var pagina = Abrir();
        pagina.Find(".question-box input").Input("Qual o prazo?");
        pagina.Find(".question-box").Submit();
        _resposta.SemDocumentos();

        var vazio = pagina.WaitForElement(".answer-empty");

        Assert.Contains("Não há documentos prontos neste escopo.", vazio.TextContent);
        Assert.Contains("Escolha outro escopo", vazio.TextContent);
        Assert.DoesNotContain("Resposta sem citação", pagina.Markup);
        Assert.Empty(pagina.FindAll(".answer-footer, .source-card"));
    }

    [Fact]
    public void A_gaveta_agrupa_por_colecao_com_Sem_colecao_por_ultimo()
    {
        var pagina = AbrirGaveta();

        Assert.Equal(["Direito: Lei, Edital", "Segurança: ", "Sem coleção: Manual, Escaneado"], Grupos(pagina));
    }

    [Theory]
    [InlineData("Perguntar na coleção “Direito”", "Direito")]
    [InlineData("Perguntar só em “Manual”", "Manual")]
    public void As_acoes_de_escopo_da_gaveta_preenchem_o_seletor(string acao, string escopo)
    {
        var pagina = AbrirGaveta();

        Clicar(pagina, acao);

        EsperarEscopo(pagina, escopo);
        pagina.WaitForAssertion(() => Assert.Empty(pagina.FindAll(".mud-drawer--open")));
    }

    [Fact]
    public void So_da_para_perguntar_num_documento_Pronto()
    {
        var pagina = AbrirGaveta();

        Assert.Equal(["Perguntar só em “Lei”", "Perguntar só em “Manual”"],
            pagina.FindAll("[aria-label^='Perguntar só em']").Select(b => b.GetAttribute("aria-label")));
    }

    [Fact]
    public void O_Administrador_cria_e_renomeia_uma_colecao()
    {
        var pagina = AbrirGaveta(administrador: true);

        pagina.WaitForElement("button.collection-new").Click();
        Nomear(pagina, "  Manuais ");
        pagina.WaitForAssertion(() => Assert.Equal(["Direito: Lei, Edital", "Segurança: ", "Manuais: ", "Sem coleção: Manual, Escaneado"], Grupos(pagina)));

        Clicar(pagina, "Renomear a coleção “Segurança”");
        Nomear(pagina, "Trabalho");
        pagina.WaitForAssertion(() => Assert.Contains("Trabalho: ", Grupos(pagina)));
        Assert.Equal(["Direito", "Trabalho", "Manuais"], _api.Colecoes.Select(c => c.Nome));
    }

    [Fact]
    public void Excluir_pede_confirmacao_deixa_os_documentos_e_volta_o_escopo_para_todos()
    {
        var pagina = AbrirGaveta(administrador: true);
        Clicar(pagina, "Perguntar na coleção “Direito”");
        EsperarEscopo(pagina, "Direito");
        pagina.FindAll("button").First(b => b.TextContent.Contains("Documentos (")).Click();

        Clicar(pagina, "Excluir a coleção “Direito”");
        pagina.WaitForAssertion(() => Assert.Contains("ficam sem coleção", pagina.Find(".mud-dialog").TextContent));
        Assert.Equal(2, _api.Colecoes.Count);
        pagina.FindAll(".mud-dialog button").Single(b => b.TextContent.Trim() == "Excluir coleção").Click();

        pagina.WaitForAssertion(() => Assert.Equal(["Segurança: ", "Sem coleção: Manual, Lei, Edital, Escaneado"], Grupos(pagina)));
        EsperarEscopo(pagina, "Todos os documentos");
    }

    [Fact]
    public void O_Administrador_move_um_documento()
    {
        var pagina = AbrirGaveta(administrador: true);

        Clicar(pagina, "Mover “Lei”");
        Assert.Equal(["Segurança", "Sem coleção"], Opcoes(pagina).Select(o => o.TextContent.Trim()));
        Escolher(pagina, "Segurança");

        pagina.WaitForAssertion(() => Assert.Equal(["Direito: Edital", "Segurança: Lei", "Sem coleção: Manual, Escaneado"], Grupos(pagina)));
    }

    [Fact]
    public void O_Visitante_nao_ve_as_acoes_de_organizacao()
    {
        var pagina = AbrirGaveta();

        Assert.Empty(pagina.FindAll(".collection-new, [aria-label^='Renomear'], [aria-label^='Excluir'], [aria-label^='Mover']"));
    }

    [Fact]
    public void Se_a_API_nao_responde_avisa_e_nada_muda()
    {
        var pagina = AbrirGaveta(administrador: true);
        pagina.WaitForElement("button.collection-new").Click();
        _api.ForaDoAr = true;

        Nomear(pagina, "Manuais");

        pagina.WaitForAssertion(() => Assert.Contains("Não foi possível criar a coleção. Tente de novo.", pagina.Markup));
        Assert.Equal(3, Grupos(pagina).Length);
    }

    [Fact]
    public void Se_a_colecao_foi_excluida_em_outra_aba_a_gaveta_se_atualiza()
    {
        var pagina = AbrirGaveta(administrador: true);
        Clicar(pagina, "Renomear a coleção “Segurança”");
        _api.Colecoes.RemoveAll(c => c.Id == Seguranca);

        Nomear(pagina, "Trabalho");

        pagina.WaitForAssertion(() => Assert.Equal(["Direito: Lei, Edital", "Sem coleção: Manual, Escaneado"], Grupos(pagina)));
        Assert.Contains("Não foi possível renomear a coleção. Tente de novo.", pagina.Markup);
    }

    [Fact]
    public void A_tela_inicial_conta_os_documentos_prontos_e_as_colecoes()
    {
        var pagina = Abrir();
        Assert.Equal("2 documentos prontos · 2 coleções", pagina.Find(".home-stats").TextContent.Trim());
    }

    async ValueTask IAsyncDisposable.DisposeAsync() => await base.DisposeAsync();
}
