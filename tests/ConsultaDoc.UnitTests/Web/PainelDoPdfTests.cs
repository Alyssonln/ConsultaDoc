using AngleSharp.Dom;
using Bunit;
using ConsultaDoc.Web;
using ConsultaDoc.Web.Components;
using ConsultaDoc.Web.Layout;
using ConsultaDoc.Web.Pages;
using ConsultaDoc.Web.Pdf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>O painel do PDF, aberto por uma citação ou pela gaveta. O módulo JS (PDF.js) é simulado.</summary>
public sealed class PainelDoPdfTests : BunitContext, IAsyncLifetime
{
    private static readonly Guid Manual = Guid.NewGuid();
    private static readonly Guid Guia = Guid.NewGuid();

    private readonly ApiStub _api = new();
    private readonly RespostaSse _resposta = new();
    private readonly BunitJSModuleInterop _js;

    public PainelDoPdfTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _js = JSInterop.SetupModule("./js/pdf-viewer.js");
        _js.Mode = JSRuntimeMode.Loose;
        _js.Setup<int>("open", _ => true).SetResult(20);
        _js.Setup<string[]>("showPage", _ => true).SetResult(["Capítulo 1", "O backup diário roda sempre à noite."]);
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
        Services.AddConsultaDocState();
        _api.AoPerguntar = _resposta.Resposta;
        _api.Documentos.Add(ApiStub.Documento("Manual", "Pronto", 20, id: Manual));
        _api.Documentos.Add(ApiStub.Documento("Novo", "Processando"));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private IRenderedComponent<MainLayout> Abrir() => Render<MainLayout>(pagina => pagina.Add(p => p.Body, body =>
    {
        body.OpenComponent<Home>(0);
        body.CloseComponent();
    }));

    private static void Perguntar(IRenderedComponent<MainLayout> pagina)
    {
        pagina.Find(".question-box input").Input("Quando roda o backup?");
        pagina.Find(".question-box").Submit();
    }

    private IRenderedComponent<MainLayout> Responder()
    {
        var pagina = Abrir();
        Perguntar(pagina);
        _resposta.Final("Um [1]. Dois [2].",
        [
            new { numero = 1, documentoId = Manual, tituloDocumento = "Manual", pagina = 12, textoTrecho = "O backup diário roda sempre à noite." },
            new { numero = 2, documentoId = Guia, tituloDocumento = "Guia", pagina = 3, textoTrecho = "Reinicie sempre o servidor." },
        ]);
        pagina.WaitForElement(".source-card");
        return pagina;
    }

    private static IElement Botao(IRenderedComponent<MainLayout> pagina, string rotulo) => pagina.Find($".pdf-panel [aria-label='{rotulo}']");

    private void EsperarPainel(IRenderedComponent<MainLayout> pagina, string titulo, string posicao) =>
        pagina.WaitForAssertion(() =>
        {
            Assert.Equal(titulo, pagina.Find(".pdf-title").TextContent);
            Assert.Equal(posicao, pagina.Find(".pdf-position").TextContent.Trim());
        });

    private object?[] UltimaChamada(string funcao) => [.. _js.Invocations[funcao].Last().Arguments];

    [Theory]
    [InlineData("button.cite")]
    [InlineData(".source-card")]
    public void Clicar_no_marcador_ou_no_cartao_abre_a_pagina_citada_com_o_trecho_destacado(string alvo)
    {
        var pagina = Responder();

        pagina.FindAll(alvo)[0].Click();

        EsperarPainel(pagina, "Manual", "Página 12 de 20");
        Assert.Empty(pagina.FindAll(".source-card"));
        Assert.Equal($"http://api.test/documents/{Manual}/pdf", UltimaChamada("open")[1]);
        Assert.Equal(12, UltimaChamada("showPage")[1]);
        pagina.WaitForAssertion(() => Assert.Single(_js.Invocations["highlight"]));
        Assert.Equal([new HighlightRange(1, 0, 35)], Assert.IsAssignableFrom<IEnumerable<HighlightRange>>(UltimaChamada("highlight")[2]));
    }

    [Fact]
    public void As_setas_navegam_entre_as_citacoes()
    {
        var pagina = Responder();
        pagina.FindAll("button.cite")[0].Click();
        EsperarPainel(pagina, "Manual", "Página 12 de 20");
        Assert.Equal("1/2", pagina.Find(".pdf-citation").TextContent);
        Assert.True(Botao(pagina, "Citação anterior").HasAttribute("disabled"));

        Botao(pagina, "Próxima citação").Click();

        EsperarPainel(pagina, "Guia", "Página 3 de 20");
        Assert.Equal("2/2", pagina.Find(".pdf-citation").TextContent);
        Assert.True(Botao(pagina, "Próxima citação").HasAttribute("disabled"));
        Assert.Equal($"http://api.test/documents/{Guia}/pdf", UltimaChamada("open")[1]);

        Botao(pagina, "Citação anterior").Click();
        EsperarPainel(pagina, "Manual", "Página 12 de 20");
    }

    [Fact]
    public void Voltar_as_fontes_restaura_os_cartoes()
    {
        var pagina = Responder();
        pagina.FindAll("button.cite")[0].Click();
        EsperarPainel(pagina, "Manual", "Página 12 de 20");

        Botao(pagina, "Voltar às fontes").Click();

        Assert.Equal(2, pagina.FindAll(".source-card").Count);
        Assert.Empty(pagina.FindAll(".pdf-panel"));
        pagina.WaitForAssertion(() => Assert.NotEmpty(_js.Invocations["close"]));
    }

    [Fact]
    public async Task Nova_aba_abre_o_pdf_na_pagina_que_esta_na_tela()
    {
        var pagina = Responder();
        pagina.FindAll("button.cite")[0].Click();
        EsperarPainel(pagina, "Manual", "Página 12 de 20");
        var link = Botao(pagina, "Abrir em nova aba");
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal($"http://api.test/documents/{Manual}/pdf#page=12", link.GetAttribute("href"));

        // O visor avisa quando a rolagem chega a outra página.
        var painel = pagina.FindComponent<PdfPanel>();
        await pagina.InvokeAsync(() => painel.Instance.OnPageChanged(13));

        EsperarPainel(pagina, "Manual", "Página 13 de 20");
        Assert.EndsWith("#page=13", Botao(pagina, "Abrir em nova aba").GetAttribute("href"));
    }

    [Fact]
    public void A_gaveta_abre_na_pagina_1_so_os_documentos_prontos()
    {
        var pagina = Abrir();
        pagina.WaitForAssertion(() => Assert.Equal(2, pagina.FindAll(".doc-row").Count));

        Assert.Single(pagina.FindAll(".doc-row button"), b => b.TextContent.Contains("Abrir PDF")).Click();

        EsperarPainel(pagina, "Manual", "Página 1 de 20");
        Assert.Empty(pagina.FindAll(".pdf-citation"));
        Assert.Equal(1, UltimaChamada("showPage")[1]);

        Botao(pagina, "Fechar o PDF").Click();
        Assert.Contains("O que você quer saber?", pagina.Markup);
    }

    [Fact]
    public void Uma_pergunta_nova_fecha_o_painel()
    {
        var pagina = Responder();
        pagina.FindAll("button.cite")[0].Click();
        EsperarPainel(pagina, "Manual", "Página 12 de 20");

        _api.AoPerguntar = new RespostaSse().Resposta;
        Perguntar(pagina);

        pagina.WaitForAssertion(() => Assert.Empty(pagina.FindAll(".pdf-panel")));
    }

    [Fact]
    public void Se_o_pdf_nao_abre_avisa_e_mantem_a_nova_aba()
    {
        _js.Setup<int>("open", _ => true).SetException(new JSException("UnexpectedResponseException"));
        var pagina = Responder();

        pagina.FindAll("button.cite")[0].Click();

        pagina.WaitForAssertion(() => Assert.Contains("Não foi possível abrir o PDF.", pagina.Find(".pdf-panel").TextContent));
        Assert.NotNull(Botao(pagina, "Abrir em nova aba"));
    }

    async ValueTask IAsyncDisposable.DisposeAsync() => await base.DisposeAsync();
}
