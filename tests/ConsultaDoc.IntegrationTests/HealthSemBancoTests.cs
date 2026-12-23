using System.Net;

namespace ConsultaDoc.IntegrationTests;

public sealed class HealthSemBancoTests
{
    [Fact]
    public async Task Health_responde_503_quando_o_banco_nao_responde()
    {
        await using var api = new ApiFactory(ApiFactory.BancoInacessivel);
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
