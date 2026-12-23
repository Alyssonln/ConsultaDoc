namespace ConsultaDoc.IntegrationTests;

/// <summary>CORS: só a origem de produção do front e, em desenvolvimento, localhost.</summary>
public sealed class CorsTests
{
    // O preflight é respondido pelo middleware de CORS, sem tocar no banco.
    private const string SemBanco = ApiFactory.BancoInacessivel;
    private const string Front = "https://consultadoc.pages.dev";

    private static ApiFactory Desenvolvimento() => new(SemBanco, "Development");

    private static ApiFactory Producao() => new(SemBanco, "Production",
        new Dictionary<string, string> { ["Cors:AllowedOrigins:0"] = Front });

    private static async Task<string?> OrigemPermitida(ApiFactory api, string origem)
    {
        using var client = api.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/health");
        preflight.Headers.Add("Origin", origem);
        preflight.Headers.Add("Access-Control-Request-Method", "GET");

        using var response = await client.SendAsync(preflight, TestContext.Current.CancellationToken);

        return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var valores)
            ? valores.Single()
            : null;
    }

    [Theory]
    [InlineData("http://localhost:5170")]
    [InlineData("https://localhost:7001")]
    public async Task Em_desenvolvimento_aceita_localhost_em_qualquer_porta(string origem)
    {
        await using var api = Desenvolvimento();

        Assert.Equal(origem, await OrigemPermitida(api, origem));
    }

    [Fact]
    public async Task Em_desenvolvimento_recusa_origens_desconhecidas()
    {
        await using var api = Desenvolvimento();

        Assert.Null(await OrigemPermitida(api, "https://intruso.example.com"));
    }

    [Fact]
    public async Task Em_producao_aceita_a_origem_configurada_do_front()
    {
        await using var api = Producao();

        Assert.Equal(Front, await OrigemPermitida(api, Front));
    }

    [Fact]
    public async Task Em_producao_recusa_localhost()
    {
        await using var api = Producao();

        Assert.Null(await OrigemPermitida(api, "http://localhost:5170"));
    }
}
