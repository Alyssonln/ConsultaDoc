# ConsultaDoc

Base de conhecimento pessoal a partir de PDFs: envie documentos e faça perguntas em linguagem natural, com respostas baseadas só nos documentos e citação de documento, página e trecho.

Construído com RAG em C#/.NET, com custo zero de operação.

> Em planejamento. As decisões estão sendo tomadas no mapa de issues `wayfinder:map` deste repositório.

## Como rodar localmente

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download) e um runtime de containers (Docker Desktop ou Podman).

```bash
dotnet run --project src/ConsultaDoc.AppHost
```

O AppHost do .NET Aspire sobe, com esse único comando:

| Recurso | Endereço |
| --- | --- |
| Aspire Dashboard | o link impresso no terminal |
| API | http://localhost:5180 (`GET /health`) |
| Front (Blazor WebAssembly) | http://localhost:5170 |
| Postgres com pgvector (`pgvector/pgvector:0.8.7-pg18`) | porta no dashboard |
| MinIO (S3 local) | API e console no dashboard |

A imagem oficial `minio/minio` saiu do Docker Hub, então o AppHost usa a build comunitária `pgsty/minio`, com a tag fixada.

## Testes

```bash
dotnet test --solution ConsultaDoc.slnx
```

- `ConsultaDoc.UnitTests`: lógica pura e componentes Blazor (bUnit).
- `ConsultaDoc.IntegrationTests`: a API via `WebApplicationFactory`, com Postgres real via Testcontainers (precisa de Docker).

O CI do GitHub Actions roda o build e todos os testes em cada PR e push na `main`, sem segredos de IA.
