using System.ClientModel;
using System.ClientModel.Primitives;
using ConsultaDoc.Application.Documents;
using ConsultaDoc.Application.Ingestion;
using ConsultaDoc.Application.Questions;
using ConsultaDoc.Infrastructure.AI;
using ConsultaDoc.Infrastructure.Health;
using ConsultaDoc.Infrastructure.Hosting;
using ConsultaDoc.Infrastructure.Pdf;
using ConsultaDoc.Infrastructure.Persistence;
using ConsultaDoc.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenAI;

namespace ConsultaDoc.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "consultadoc";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"A connection string '{ConnectionStringName}' não foi configurada.");

        services.AddNpgsqlDataSource(connectionString, dataSource => dataSource.UseVector());
        services.AddDbContext<ConsultaDocDbContext>((provider, db) =>
            db.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql.UseVector()));
        services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres");
        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.Section);
        services.AddSingleton<S3PdfStorage>();
        services.AddSingleton<IPdfStorage>(provider => provider.GetRequiredService<S3PdfStorage>());

        services.AddOptions<ChunkingOptions>().BindConfiguration(ChunkingOptions.Section)
            .Validate(options => options.IsValid, $"Os parâmetros em '{ChunkingOptions.Section}' são inválidos.")
            .ValidateOnStart();
        services.AddOptions<EmbeddingOptions>().BindConfiguration(EmbeddingOptions.Section)
            .Validate(options => options.Dimensoes == EmbeddingOptions.DimensoesDoBanco,
                $"'{EmbeddingOptions.Section}:Dimensoes' precisa ser {EmbeddingOptions.DimensoesDoBanco}, como a coluna do banco.")
            .ValidateOnStart();
        services.AddSingleton(CreateEmbeddingGenerator);
        services.AddOptions<ChatProviderOptions>().BindConfiguration(ChatProviderOptions.Section);
        services.AddSingleton(CreateChatClient);

        services.AddSingleton<IPdfReader, PdfPigReader>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<ICollectionRepository, CollectionRepository>();
        services.AddScoped<DocumentUploader>();
        services.AddScoped<DocumentIngestor>();
        services.AddSingleton<IngestionQueue>();
        services.AddOptions<SearchOptions>().BindConfiguration(SearchOptions.Section)
            .Validate(options => options.IsValid, $"Os parâmetros em '{SearchOptions.Section}' são inválidos.")
            .ValidateOnStart();
        services.AddScoped<IChunkSearch, ChunkSearch>();
        services.AddScoped<QuestionAnswerer>();
        services.AddScoped<ISuggestedQuestionRepository, SuggestedQuestionRepository>();

        if (configuration.GetValue<bool>(EnvironmentPreparation.EnabledKey))
            services.AddHostedService<EnvironmentPreparation>();
        services.AddHostedService<IngestionWorker>();

        return services;
    }

    private static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<EmbeddingOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.Chave))
            return new UnconfiguredEmbeddingGenerator();

        return new OpenAIClient(new ApiKeyCredential(options.Chave), new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) })
            .GetEmbeddingClient(options.Modelo)
            .AsIEmbeddingGenerator(options.Dimensoes);
    }

    private static IChatClient CreateChatClient(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<ChatProviderOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.Chave))
            return new UnconfiguredChatClient();

        return new OpenAIClient(new ApiKeyCredential(options.Chave), new OpenAIClientOptions
            {
                Endpoint = new Uri(options.Endpoint),
                // O SDK repete 429 e 503 sozinho, o que gasta a cota e estoura o tempo limite da pergunta.
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            })
            .GetChatClient(options.Modelo)
            .AsIChatClient();
    }
}
