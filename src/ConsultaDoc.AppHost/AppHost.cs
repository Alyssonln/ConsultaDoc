// Ambiente local com um comando: Postgres com pgvector, MinIO, API, front e Aspire Dashboard.
var builder = DistributedApplication.CreateBuilder(args);

// Mesma versão do Neon em produção: pgvector 0.8.7 sobre PG 18.
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "0.8.7-pg18")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var database = postgres.AddDatabase("consultadoc");

// S3 local, para o código de storage rodar igual à produção.
// A imagem oficial minio/minio saiu do Docker Hub; pgsty/minio é a build comunitária mantida.
var minioUser = builder.AddParameter("minio-user", "consultadoc");
var minioPassword = builder.AddParameter("minio-password",
    new GenerateParameterDefault { MinLength = 20, Special = false }, secret: true, persist: true);
// Mesma imagem citada no README; mantenha os dois em sincronia ao trocar a tag.
var minio = builder.AddContainer("minio", "pgsty/minio", "RELEASE.2026-08-04T00-00-00Z")
    .WithArgs("server", "/data", "--console-address", ":9001")
    .WithEnvironment("MINIO_ROOT_USER", minioUser)
    .WithEnvironment("MINIO_ROOT_PASSWORD", minioPassword)
    .WithHttpEndpoint(targetPort: 9000, name: "api")
    .WithHttpEndpoint(targetPort: 9001, name: "console")
    .WithVolume("consultadoc-minio-data", "/data")
    .WithLifetime(ContainerLifetime.Persistent);

// A API escuta na porta fixa de launchSettings (5180), que é a do appsettings.Development.json do front.
var api = builder.AddDotnetProject("api", "../ConsultaDoc.Api/ConsultaDoc.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(minio);

// O front não espera a API: a faixa "Acordando o servidor…" cobre a espera.
builder.AddDotnetProject("web", "../ConsultaDoc.Web/ConsultaDoc.Web.csproj")
    .WithReference(api);

builder.Build().Run();
