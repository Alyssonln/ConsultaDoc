using Bunit;
using ConsultaDoc.Web.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor.Services;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>A faixa "Acordando o servidor…" enquanto /health não responde, por até 90 s.</summary>
public sealed class ServerWakeBannerTests : BunitContext
{
    private const string Waking = "Acordando o servidor…";
    private const string GaveUp = "O servidor não respondeu. Tente recarregar.";

    private readonly FakeTimeProvider _time = new();
    private readonly HealthEndpointStub _api = new();

    public ServerWakeBannerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("http://api.test/") });
    }

    [Fact]
    public void Mostra_a_faixa_enquanto_o_servidor_nao_responde()
    {
        _api.Always(HealthEndpointStub.NeverResponds);

        var banner = Render<ServerWakeBanner>();

        Assert.Contains(Waking, banner.Markup);
        Assert.DoesNotContain(GaveUp, banner.Markup);
    }

    [Fact]
    public void Some_quando_o_servidor_responde()
    {
        _api.Always(HealthEndpointStub.Ok);

        var banner = Render<ServerWakeBanner>();

        banner.WaitForAssertion(() => Assert.Empty(banner.Markup.Trim()));
    }

    [Fact]
    public void Depois_de_90_segundos_sem_resposta_pede_para_recarregar()
    {
        _api.Always(HealthEndpointStub.NeverResponds);
        var banner = Render<ServerWakeBanner>();

        _time.Advance(TimeSpan.FromSeconds(89));
        Assert.Contains(Waking, banner.Markup);

        _time.Advance(TimeSpan.FromSeconds(1));
        banner.WaitForAssertion(() =>
        {
            Assert.Contains(GaveUp, banner.Markup);
            Assert.DoesNotContain(Waking, banner.Markup);
        });
    }

    [Fact]
    public void Tenta_de_novo_enquanto_o_servidor_ainda_esta_subindo()
    {
        _api.Then(HealthEndpointStub.Unavailable)
            .Then(HealthEndpointStub.Unreachable)
            .Always(HealthEndpointStub.Ok);
        var banner = Render<ServerWakeBanner>();
        banner.WaitForState(() => _api.Calls == 1);

        _time.Advance(TimeSpan.FromSeconds(10));
        banner.WaitForState(() => _api.Calls == 2);
        _time.Advance(TimeSpan.FromSeconds(10));

        banner.WaitForAssertion(() => Assert.Empty(banner.Markup.Trim()));
        Assert.Equal(3, _api.Calls);
    }

    [Fact]
    public void Desiste_em_90_segundos_mesmo_se_o_servidor_so_responde_com_erro()
    {
        _api.Always(HealthEndpointStub.Unavailable);
        var banner = Render<ServerWakeBanner>();
        banner.WaitForState(() => _api.Calls == 1);

        _time.Advance(TimeSpan.FromSeconds(90));

        banner.WaitForAssertion(() => Assert.Contains(GaveUp, banner.Markup));
    }
}
