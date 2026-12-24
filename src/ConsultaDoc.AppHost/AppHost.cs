// Ambiente local com um comando: Postgres com pgvector, MinIO, API, front e Aspire Dashboard.
var builder = DistributedApplication.CreateBuilder(args);

// Mesma versão do Neon em produção: pgvector 0.8.7 sobre PG 18.
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "0.8.7-pg18")
    // A partir do PG 18 a imagem guarda os dados aqui; o WithDataVolume() monta em /data e o contêiner não sobe.
    .WithVolume("consultadoc-postgres-data", "/var/lib/postgresql")
    .WithLifetime(ContainerLifetime.Persistent);
var database = postgres.AddDatabase("consultadoc");

// S3 local, para o código de storage rodar igual à produção.
// A imagem oficial minio/minio saiu do Docker Hub; pgsty/minio é a build comunitária mantida.
var minioUser = builder.AddParameter("minio-user", "consultadoc");
var minioPassword = builder.AddParameter("minio-password",
    new GenerateParameterDefault { MinLength = 20, Special = false }, secret: true, persist: true);
// Mesma imagem do README e dos testes de integração (BaseFixture); mantenha todos em sincronia ao trocar a tag.
var minio = builder.AddContainer("minio", "pgsty/minio", "RELEASE.2026-08-04T00-00-00Z")
    .WithArgs("server", "/data", "--console-address", ":9001")
    .WithEnvironment("MINIO_ROOT_USER", minioUser)
    .WithEnvironment("MINIO_ROOT_PASSWORD", minioPassword)
    .WithHttpEndpoint(targetPort: 9000, name: "api")
    .WithHttpEndpoint(targetPort: 9001, name: "console")
    .WithHttpHealthCheck("/minio/health/ready", endpointName: "api")
    .WithVolume("consultadoc-minio-data", "/data")
    .WithLifetime(ContainerLifetime.Persistent);

// Gerada na primeira execução e guardada nos segredos locais do Aspire; o valor aparece no dashboard.
var adminKey = builder.AddParameter("admin-key",
    new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true, persist: true);

// A chave do Gemini fica nos User Secrets da API (IA:Embedding:Chave e IA:Chat:Chave).
// A API escuta na porta fixa de launchSettings (5180), que é a do appsettings.Development.json do front.
var api = builder.AddDotnetProject("api", "../ConsultaDoc.Api/ConsultaDoc.Api.csproj")
    .WithReference(database)
    .WithEnvironment("Storage__Endpoint", minio.GetEndpoint("api"))
    .WithEnvironment("Storage__Bucket", "consultadoc")
    .WithEnvironment("Storage__AccessKey", minioUser)
    .WithEnvironment("Storage__SecretKey", minioPassword)
    .WithEnvironment("Administrador__Chave", adminKey)
    .WithEnvironment("Ambiente__PrepararNaInicializacao", "true") // migrações e bucket
    .WaitFor(database)
    .WaitFor(minio);

// O front não espera a API: a faixa "Acordando o servidor…" cobre a espera.
builder.AddDotnetProject("web", "../ConsultaDoc.Web/ConsultaDoc.Web.csproj")
    .WithReference(api);

builder.Build().Run();
