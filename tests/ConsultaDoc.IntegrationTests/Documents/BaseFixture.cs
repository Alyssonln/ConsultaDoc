using System.Net.Http.Headers;
using System.Net.Http.Json;
using ConsultaDoc.IntegrationTests.Questions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(ConsultaDoc.IntegrationTests.Documents.BaseFixture))]

namespace ConsultaDoc.IntegrationTests.Documents;

/// <summary>Postgres com pgvector e MinIO reais. Cada API criada aqui ganha um banco só dela.</summary>
public sealed class BaseFixture : IAsyncLifetime
{
    // Mesma imagem do AppHost (src/ConsultaDoc.AppHost/AppHost.cs): mantenha as duas em sincronia.
    private const string MinioImage = "pgsty/minio:RELEASE.2026-08-04T00-00-00Z";
    private const ushort MinioPort = 9000;
    private const string MinioUser = "consultadoc";
    private const string MinioPassword = "senha-dos-testes";

    private readonly PostgresFixture _postgres = new();

    // O pacote Testcontainers.Minio parou na 4.15 e não funciona com o Testcontainers 4.17: contêiner genérico.
    private readonly IContainer _minio = new ContainerBuilder(MinioImage)
        .WithCommand("server", "/data")
        .WithEnvironment("MINIO_ROOT_USER", MinioUser)
        .WithEnvironment("MINIO_ROOT_PASSWORD", MinioPassword)
        .WithPortBinding(MinioPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(http => http.ForPath("/minio/health/ready").ForPort(MinioPort)))
        .Build();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.InitializeAsync().AsTask(), _minio.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _minio.DisposeAsync();
    }

    public BaseApi CriarApi() => new(_postgres.ConnectionString, new Dictionary<string, string>
    {
        ["Storage:Endpoint"] = $"http://{_minio.Hostname}:{_minio.GetMappedPublicPort(MinioPort)}",
        ["Storage:Bucket"] = $"testes-{Guid.NewGuid():N}",
        ["Storage:AccessKey"] = MinioUser,
        ["Storage:SecretKey"] = MinioPassword,
    });
}

/// <summary>Uma API com banco e bucket próprios, a chave de administrador dos testes e a IA falsa (chat e embeddings).</summary>
public sealed class BaseApi : IAsyncDisposable
{
    public const string Chave = "chave-de-administrador-dos-testes";

    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;

    public BaseApi(string servidor, Dictionary<string, string> settings)
    {
        ConnectionString = new Npgsql.NpgsqlConnectionStringBuilder(servidor) { Database = $"teste_{Guid.NewGuid():N}" }.ConnectionString;
        settings["Administrador:Chave"] = Chave;
        settings["Ambiente:PrepararNaInicializacao"] = "true";
        _factory = new ApiFactory(ConnectionString, settings: settings);
        _api = _factory.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(Embeddings);
            services.AddSingleton<IChatClient>(Chat);
        }));
        Visitante = _api.CreateClient();
        SemRedirecionar = _api.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Administrador = _api.CreateClient();
        Administrador.DefaultRequestHeaders.Add("X-Admin-Key", Chave);
    }

    public string ConnectionString { get; }
    public FakeEmbeddingGenerator Embeddings { get; } = new();
    public FakeChatClient Chat { get; } = new();
    public HttpClient Visitante { get; }
    public HttpClient Administrador { get; }

    /// <summary>Um Visitante que vê o redirecionamento em vez de segui-lo.</summary>
    public HttpClient SemRedirecionar { get; }

    public IServiceProvider Services => _api.Services;

    public static async Task<HttpResponseMessage> Enviar(HttpClient cliente, byte[] arquivo, string nome)
    {
        var conteudo = new ByteArrayContent(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using var form = new MultipartFormDataContent { { conteudo, "arquivo", nome } };
        return await cliente.PostAsync("/documents", form, TestContext.Current.CancellationToken);
    }

    public async Task<List<DocumentoJson>> Listar() =>
        (await Visitante.GetFromJsonAsync<List<DocumentoJson>>("/documents", TestContext.Current.CancellationToken))!;

    public async Task<ColecaoJson> CriarColecao(string nome)
    {
        using var resposta = await Administrador.PostAsJsonAsync("/collections", new { nome }, TestContext.Current.CancellationToken);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ColecaoJson>(TestContext.Current.CancellationToken))!;
    }

    public async Task Mover(Guid documentoId, Guid? colecaoId)
    {
        using var resposta = await Administrador.PutAsJsonAsync(
            $"/documents/{documentoId}/collection", new { colecaoId }, TestContext.Current.CancellationToken);
        resposta.EnsureSuccessStatusCode();
    }

    /// <summary>Espera o documento sair de Processando.</summary>
    public async Task<DocumentoJson> EsperarProcessar(Guid id)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limite.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            var documento = (await Listar()).Single(d => d.Id == id);
            if (documento.Status != "Processando")
                return documento;
            await Task.Delay(50, limite.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Embeddings.Liberar();
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
    }
}

/// <summary>O contrato JSON de um documento, como o front o recebe.</summary>
public sealed record DocumentoJson(Guid Id, string Titulo, string Status, int Paginas, string? Erro, Guid? ColecaoId = null);

public sealed record ColecaoJson(Guid Id, string Nome);

public sealed record ProblemaJson(string? Detail);
