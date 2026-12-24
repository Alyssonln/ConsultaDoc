using System.Net;
using AngleSharp.Dom;
using Bunit;
using ConsultaDoc.Web;
using ConsultaDoc.Web.Layout;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>A gaveta "Documentos", o modo Administrador e as notificações, a partir da página inteira.</summary>
public sealed class DocumentosEAdministradorTests : BunitContext, IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new();
    private readonly ApiStub _api = new();

    public DocumentosEAdministradorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
        Services.AddConsultaDocState();
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private static IElement? Botao(IRenderedComponent<MainLayout> pagina, string texto) =>
        pagina.FindAll("button").FirstOrDefault(b => b.TextContent.Contains(texto));

    private IRenderedComponent<MainLayout> AbrirGaveta()
    {
        var pagina = Render<MainLayout>();
        pagina.WaitForAssertion(() => Assert.True(_api.Listagens > 0));
        Botao(pagina, "Documentos")!.Click();
        return pagina;
    }

    private static void Entrar(IRenderedComponent<MainLayout> pagina, string chave)
    {
        Botao(pagina, "Entrar como administrador")!.Click();
        pagina.WaitForElement("input[type=password]").Input(chave);
        pagina.WaitForAssertion(() => Assert.False(pagina.Find("button.login-submit").HasAttribute("disabled")));
        pagina.Find("button.login-submit").Click();
    }

    private static void EntrarComoAdministrador(IRenderedComponent<MainLayout> pagina)
    {
        Entrar(pagina, ApiStub.Chave);
        pagina.WaitForAssertion(() => Assert.NotNull(Botao(pagina, "Enviar PDF")));
    }

    private static void Enviar(IRenderedComponent<MainLayout> pagina, InputFileContent arquivo) =>
        pagina.FindComponent<InputFile>().UploadFiles(arquivo);

    [Fact]
    public void A_gaveta_mostra_status_paginas_e_o_motivo_do_erro()
    {
        _api.Documentos.Add(ApiStub.Documento("Manual", "Pronto", 12));
        _api.Documentos.Add(ApiStub.Documento("Guia", "Processando", 1));
        _api.Documentos.Add(ApiStub.Documento("Escaneado", "Erro", 5, "O PDF não tem texto suficiente."));

        var pagina = AbrirGaveta();

        pagina.WaitForAssertion(() =>
        {
            var linhas = pagina.FindAll(".doc-row").Select(l => l.TextContent).ToList();
            Assert.Equal(3, linhas.Count);
            Assert.Contains("Manual", linhas[0]);
            Assert.Contains("Pronto", linhas[0]);
            Assert.Contains("12 páginas", linhas[0]);
            Assert.Contains("Processando", linhas[1]);
            Assert.Contains("1 página", linhas[1]);
            Assert.DoesNotContain("1 páginas", linhas[1]);
            Assert.Contains("O PDF não tem texto suficiente.", linhas[2]);
        });
    }

    [Fact]
    public void O_status_se_atualiza_sozinho_a_cada_5_segundos_enquanto_houver_Processando()
    {
        var id = Guid.NewGuid();
        _api.Documentos.Add(ApiStub.Documento("Manual", "Processando", id: id));
        var pagina = AbrirGaveta();
        pagina.WaitForAssertion(() => Assert.Contains("Processando", pagina.Find(".doc-row").TextContent));
        var antes = _api.Listagens;

        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(antes, _api.Listagens);

        _api.Documentos[0] = ApiStub.Documento("Manual", "Pronto", id: id);
        _time.Advance(TimeSpan.FromSeconds(1));
        pagina.WaitForAssertion(() => Assert.Contains("Pronto", pagina.Find(".doc-row").TextContent));

        var depois = _api.Listagens;
        _time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(depois, _api.Listagens);
    }

    [Fact]
    public void A_consulta_do_status_continua_depois_de_uma_queda_da_rede()
    {
        var id = Guid.NewGuid();
        _api.Documentos.Add(ApiStub.Documento("Manual", "Processando", id: id));
        var pagina = AbrirGaveta();
        pagina.WaitForAssertion(() => Assert.Contains("Processando", pagina.Find(".doc-row").TextContent));

        _api.ForaDoAr = true;
        _time.Advance(TimeSpan.FromSeconds(5));
        _api.ForaDoAr = false;
        _api.Documentos[0] = ApiStub.Documento("Manual", "Pronto", id: id);

        pagina.WaitForAssertion(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(5));
            Assert.Contains("Pronto", pagina.Find(".doc-row").TextContent);
        });
    }

    [Fact]
    public void O_visitante_nao_ve_Enviar_PDF()
    {
        var pagina = AbrirGaveta();

        Assert.Null(Botao(pagina, "Enviar PDF"));
        Assert.Contains("Só o administrador envia", pagina.Markup);
    }

    [Fact]
    public void Com_a_chave_certa_entra_no_modo_Administrador_e_pode_sair()
    {
        var pagina = AbrirGaveta();

        EntrarComoAdministrador(pagina);
        Assert.Contains("Administrador", pagina.Find(".admin-chip").TextContent);
        Assert.Contains(JSInterop.Invocations["sessionStorage.setItem"], i => Equals(i.Arguments[1], ApiStub.Chave));

        pagina.Find(".admin-chip button").Click();
        pagina.WaitForAssertion(() =>
        {
            Assert.Null(Botao(pagina, "Enviar PDF"));
            Assert.NotNull(Botao(pagina, "Entrar como administrador"));
        });
        Assert.NotEmpty(JSInterop.Invocations["sessionStorage.removeItem"]);
    }

    [Fact]
    public void Com_a_chave_errada_o_dialogo_avisa_e_continua_Visitante()
    {
        var pagina = AbrirGaveta();

        Entrar(pagina, "chave-errada");

        pagina.WaitForAssertion(() => Assert.Contains("Chave de administrador inválida.", pagina.Markup));
        Assert.Null(Botao(pagina, "Enviar PDF"));
        Assert.Empty(JSInterop.Invocations["sessionStorage.setItem"]);
    }

    [Fact]
    public void A_chave_da_sessao_do_navegador_vale_depois_de_recarregar()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", _ => true).SetResult(ApiStub.Chave);

        var pagina = AbrirGaveta();

        pagina.WaitForAssertion(() => Assert.NotNull(Botao(pagina, "Enviar PDF")));
    }

    [Fact]
    public void Enviar_um_pdf_avisa_quando_comeca_a_processar_e_quando_fica_Pronto()
    {
        var id = Guid.NewGuid();
        _api.AoEnviar = () =>
        {
            _api.Documentos.Add(ApiStub.Documento("Manual", "Processando", id: id));
            return ApiStub.Aceito("Manual", id);
        };
        var pagina = AbrirGaveta();
        EntrarComoAdministrador(pagina);

        Enviar(pagina, InputFileContent.CreateFromText("%PDF-1.7 conteúdo", "Manual.pdf", contentType: "application/pdf"));

        pagina.WaitForAssertion(() =>
        {
            Assert.Contains("“Manual.pdf” enviado. Processando em segundo plano…", pagina.Markup);
            Assert.Contains("Processando", pagina.Find(".doc-row").TextContent);
        });
        var (chave, corpo) = Assert.Single(_api.Envios);
        Assert.Equal(ApiStub.Chave, chave);
        Assert.Contains("name=arquivo", corpo);
        Assert.Contains("%PDF-1.7 conteúdo", corpo);

        _api.Documentos[0] = ApiStub.Documento("Manual", "Pronto", id: id);
        _time.Advance(TimeSpan.FromSeconds(5));
        pagina.WaitForAssertion(() => Assert.Contains("“Manual” está pronto para perguntas.", pagina.Markup));
    }

    [Fact]
    public void Avisa_que_ficou_Pronto_mesmo_se_terminou_antes_da_primeira_consulta()
    {
        var id = Guid.NewGuid();
        _api.AoEnviar = () =>
        {
            _api.Documentos.Add(ApiStub.Documento("Bilhete", "Pronto", id: id));
            return ApiStub.Aceito("Bilhete", id);
        };
        var pagina = AbrirGaveta();
        EntrarComoAdministrador(pagina);

        Enviar(pagina, InputFileContent.CreateFromText("%PDF-1.7", "Bilhete.pdf"));

        pagina.WaitForAssertion(() => Assert.Contains("“Bilhete” está pronto para perguntas.", pagina.Markup));
    }

    [Fact]
    public void Uma_consulta_antiga_que_chega_atrasada_nao_apaga_o_documento_recem_enviado()
    {
        var id = Guid.NewGuid();
        _api.AoEnviar = () =>
        {
            _api.Documentos.Add(ApiStub.Documento("Manual", "Processando", id: id));
            return ApiStub.Aceito("Manual", id);
        };
        var pagina = Render<MainLayout>();
        pagina.WaitForAssertion(() => Assert.True(_api.Listagens > 0));
        EntrarComoAdministrador(pagina);

        // Abrir a gaveta pede a lista ainda vazia; a resposta só chega depois do envio.
        var atraso = _api.AtrasoDaListagem = new TaskCompletionSource();
        Botao(pagina, "Documentos")!.Click();
        _api.AtrasoDaListagem = null;
        Enviar(pagina, InputFileContent.CreateFromText("%PDF-1.7", "Manual.pdf"));
        pagina.WaitForAssertion(() => Assert.Single(_api.Envios));
        atraso.SetResult();

        pagina.WaitForAssertion(() => Assert.Contains("Manual", pagina.Find(".doc-row").TextContent));
        _api.Documentos[0] = ApiStub.Documento("Manual", "Pronto", id: id);
        pagina.WaitForAssertion(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(5));
            Assert.Single(pagina.FindAll(".mud-snackbar"), s => s.TextContent.Contains("“Manual” está pronto para perguntas."));
        });
    }

    [Fact]
    public void Mostra_o_motivo_quando_a_API_recusa_o_envio()
    {
        _api.AoEnviar = () => ApiStub.Problema(HttpStatusCode.Conflict, "Este PDF já está na base: Manual");
        var pagina = AbrirGaveta();
        EntrarComoAdministrador(pagina);

        Enviar(pagina, InputFileContent.CreateFromText("%PDF-1.7", "copia.pdf"));

        pagina.WaitForAssertion(() => Assert.Contains("Este PDF já está na base: Manual", pagina.Markup));
    }

    [Fact]
    public void Recusa_mais_de_20_MB_sem_enviar()
    {
        var pagina = AbrirGaveta();
        EntrarComoAdministrador(pagina);

        Enviar(pagina, InputFileContent.CreateFromBinary(new byte[20 * 1024 * 1024 + 1], "enorme.pdf"));

        pagina.WaitForAssertion(() => Assert.Contains("O PDF passa do limite de 20 MB.", pagina.Markup));
        Assert.Empty(_api.Envios);
    }

    [Fact]
    public void Se_a_chave_deixou_de_valer_o_envio_sai_do_modo_Administrador()
    {
        _api.AoEnviar = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        var pagina = AbrirGaveta();
        EntrarComoAdministrador(pagina);

        Enviar(pagina, InputFileContent.CreateFromText("%PDF-1.7", "Manual.pdf"));

        pagina.WaitForAssertion(() =>
        {
            Assert.Contains("Chave de administrador inválida.", pagina.Markup);
            Assert.NotNull(Botao(pagina, "Entrar como administrador"));
        });
    }

    async ValueTask IAsyncDisposable.DisposeAsync() => await base.DisposeAsync();
}
