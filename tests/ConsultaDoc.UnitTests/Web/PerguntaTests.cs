using System.Net;
using Bunit;
using ConsultaDoc.Web;
using ConsultaDoc.Web.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>Perguntar e ver a resposta citada, a partir da página inicial.</summary>
public sealed class PerguntaTests : BunitContext, IAsyncLifetime
{
    private const string Falhou = "Não foi possível concluir a resposta. Tente novamente.";
    private const string SemCitacao = "Resposta sem citação: confira nos documentos.";

    private readonly FakeTimeProvider _time = new();
    private readonly ApiStub _api = new();
    private readonly RespostaSse _resposta = new();

    public PerguntaTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
        Services.AddConsultaDocState();
        _api.AoPerguntar = _resposta.Resposta;
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private IRenderedComponent<Home> Perguntar(string pergunta = "Quando roda o backup?")
    {
        var pagina = Render<Home>();
        pagina.Find(".question-box input").Input(pergunta);
        pagina.Find(".question-box").Submit();
        return pagina;
    }

    private IRenderedComponent<Home> Responder(string texto, params object[] citacoes)
    {
        var pagina = Perguntar();
        _resposta.Final(texto, citacoes);
        pagina.WaitForElement(".answer-footer");
        return pagina;
    }

    [Fact]
    public void Antes_do_primeiro_pedaco_mostra_o_indicador_e_o_skeleton()
    {
        var pagina = Perguntar();

        pagina.WaitForAssertion(() => Assert.Single(_api.Perguntas));
        Assert.Contains("Quando roda o backup?", _api.Perguntas[0]);
        Assert.Contains("Procurando nos documentos…", pagina.Markup);
        Assert.NotEmpty(pagina.FindAll(".answer-card .mud-skeleton"));
        Assert.Equal("Quando roda o backup?", pagina.Find(".answer-question").TextContent);
        Assert.NotEmpty(pagina.FindAll(".results-top .question-box"));
    }

    [Fact]
    public void Nao_envia_pergunta_vazia_nem_outra_enquanto_responde()
    {
        var pagina = Render<Home>();
        pagina.Find(".question-box input").Input("   ");
        pagina.Find(".question-box").Submit();
        Assert.Empty(_api.Perguntas);

        pagina.Find(".question-box input").Input("Primeira?");
        pagina.Find(".question-box").Submit();
        pagina.WaitForAssertion(() => Assert.True(pagina.Find(".question-box button").HasAttribute("disabled")));
        pagina.Find(".question-box").Submit();
        Assert.Single(_api.Perguntas);
    }

    [Fact]
    public void Durante_o_streaming_os_marcadores_aparecem_crus()
    {
        var pagina = Perguntar();

        _resposta.Texto("O backup roda à noite [7]");
        pagina.WaitForAssertion(() => Assert.Contains("O backup roda à noite [7]", pagina.Find(".answer-text").TextContent));
        _resposta.Texto(", **sempre** [3].");
        pagina.WaitForAssertion(() => Assert.Contains("à noite [7], sempre [3].", pagina.Find(".answer-text").TextContent));

        Assert.Empty(pagina.FindAll("button.cite"));
        Assert.Empty(pagina.FindAll(".answer-footer"));
        Assert.DoesNotContain("Procurando nos documentos…", pagina.Markup);
    }

    [Fact]
    public void No_fim_o_texto_definitivo_substitui_o_parcial_e_os_marcadores_viram_botoes()
    {
        var pagina = Perguntar();
        _resposta.Texto("O backup roda à noite [7][9].");
        _resposta.Final("O backup roda à noite [1].", [RespostaSse.Citacao(1, "Manual", 12, "O backup diário roda à noite.")]);

        pagina.WaitForAssertion(() => Assert.Equal("1", pagina.Find(".answer-text button.cite").TextContent));
        Assert.DoesNotContain("[7]", pagina.Markup);
        Assert.DoesNotContain("[9]", pagina.Markup);
        Assert.DoesNotContain(SemCitacao, pagina.Markup);
        Assert.False(pagina.Find(".question-box button").HasAttribute("disabled"));
    }

    [Fact]
    public void Cada_citacao_tem_um_cartao_com_documento_pagina_e_trecho_e_o_marcador_leva_a_ele()
    {
        var pagina = Responder("Um [1]. Dois [2].",
            RespostaSse.Citacao(1, "Manual do servidor", 12, "O backup diário roda à noite."),
            RespostaSse.Citacao(2, "Guia", 3, "Reinicie <b>sempre</b>."));

        var cartoes = pagina.FindAll(".source-card");
        Assert.Equal(2, cartoes.Count);
        Assert.Contains("Manual do servidor", cartoes[0].TextContent);
        Assert.Contains("Página 12", cartoes[0].TextContent);
        Assert.Contains("O backup diário roda à noite.", cartoes[0].TextContent);
        Assert.Contains("Guia", cartoes[1].TextContent);
        Assert.Contains("Página 3", cartoes[1].TextContent);
        Assert.Contains("Reinicie <b>sempre</b>.", cartoes[1].TextContent);

        pagina.FindAll("button.cite")[1].Click();
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Sem_citacao_valida_mostra_o_aviso_e_nenhum_cartao()
    {
        var pagina = Responder("O backup roda à noite.");

        Assert.Contains(SemCitacao, pagina.Markup);
        Assert.Empty(pagina.FindAll(".source-card"));
    }

    [Fact]
    public void O_markdown_vira_paragrafos_listas_e_negrito()
    {
        var pagina = Responder("Há **dois [1]** modos:\n\n- diário\n- semanal\n\nPassos:\n1. pare\n\n2. copie\n\nFim.",
            RespostaSse.Citacao(1, "Manual", 1, "Trecho."));

        pagina.Find(".answer-text").MarkupMatches("""
            <div class:ignore>
              <p>Há <strong>dois <button type="button" class="cite" aria-label="Ver a fonte 1">1</button></strong> modos:</p>
              <ul><li>diário</li><li>semanal</li></ul>
              <p>Passos:</p>
              <ol start="1"><li>pare</li><li>copie</li></ol>
              <p>Fim.</p>
            </div>
            """);
    }

    [Fact]
    public void Html_na_resposta_aparece_como_texto()
    {
        const string html = "<img src=x onerror=alert(1)> **<script>alert(2)</script>**";
        var pagina = Responder(html);

        Assert.Empty(pagina.FindAll(".answer-text img, .answer-text script"));
        Assert.Equal(html.Replace("**", ""), pagina.Find(".answer-text").TextContent.Trim());
    }

    [Theory]
    [InlineData(1200L, 34L, "1.234 tokens")]
    [InlineData(null, null, "tokens n/d")]
    public void O_rodape_mostra_modelo_tokens_e_tempo(long? entrada, long? saida, string tokens)
    {
        var pagina = Perguntar();
        _resposta.Final("Resposta.", tokensEntrada: entrada, tokensSaida: saida);

        var rodape = pagina.WaitForElement(".answer-footer").TextContent;
        Assert.Contains("gemini-3.5-flash-lite", rodape);
        Assert.Contains(tokens, rodape);
        Assert.Contains("4,2 s", rodape);
    }

    [Fact]
    public void Depois_de_60_segundos_desiste_e_descarta_o_texto_parcial()
    {
        var pagina = Perguntar();
        _resposta.Texto("O backup");
        pagina.WaitForAssertion(() => Assert.Contains("O backup", pagina.Find(".answer-text").TextContent));

        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.DoesNotContain(Falhou, pagina.Markup);

        _time.Advance(TimeSpan.FromSeconds(1));
        pagina.WaitForAssertion(() => Assert.Contains(Falhou, pagina.Markup));
        Assert.Empty(pagina.FindAll(".answer-text"));
        Assert.False(pagina.Find(".question-box button").HasAttribute("disabled"));
    }

    [Fact]
    public void O_evento_erro_descarta_o_texto_parcial()
    {
        var pagina = Perguntar();
        _resposta.Texto("O backup");
        _resposta.Erro();

        pagina.WaitForAssertion(() => Assert.Contains(Falhou, pagina.Markup));
        Assert.Empty(pagina.FindAll(".answer-text"));
    }

    [Fact]
    public void Uma_conexao_que_cai_sem_o_evento_final_vira_erro()
    {
        var pagina = Perguntar();
        _resposta.Texto("O backup");
        _resposta.Encerrar();

        pagina.WaitForAssertion(() => Assert.Contains(Falhou, pagina.Markup));
    }

    [Fact]
    public void Uma_recusa_da_API_vira_erro()
    {
        _api.AoPerguntar = () => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var pagina = Perguntar();

        pagina.WaitForAssertion(() => Assert.Contains(Falhou, pagina.Markup));
    }

    async ValueTask IAsyncDisposable.DisposeAsync() => await base.DisposeAsync();
}
