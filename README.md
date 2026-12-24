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

### CORS do storage

O navegador baixa os PDFs direto do storage, por uma URL pré-assinada. O bucket precisa aceitar leitura (`GET`) de qualquer origem, porque o navegador manda `Origin: null` depois do redirecionamento da API, e expor `Accept-Ranges`, `Content-Range` e `Content-Length`, para o PDF abrir sem baixar inteiro. O MinIO já vem assim. No Neon Object Storage, crie o bucket pela CLI, que libera todas as origens; os criados pela API S3 vêm sem regra de CORS.

### Segredos locais

A API precisa de uma chave do Gemini (o nível gratuito basta) para os documentos ficarem Prontos e para responder perguntas. Ela fica em User Secrets, e a mesma chave serve para os dois usos:

```bash
dotnet user-secrets set "IA:Embedding:Chave" "<sua chave>" --project src/ConsultaDoc.Api
dotnet user-secrets set "IA:Chat:Chave" "<sua chave>" --project src/ConsultaDoc.Api
```

A chave de administrador é gerada na primeira execução. Para enviar PDFs, copie o valor do parâmetro `admin-key` no Aspire Dashboard e use "Entrar como administrador" no front.

## Migrações do banco

A API aplica as migrações ao subir pelo AppHost. Para criar uma nova:

```bash
dotnet tool restore
dotnet ef migrations add <Nome> --project src/ConsultaDoc.Infrastructure --startup-project src/ConsultaDoc.Infrastructure --output-dir Persistence/Migrations
```

## Testes

```bash
dotnet test --solution ConsultaDoc.slnx
```

- `ConsultaDoc.UnitTests`: lógica pura e componentes Blazor (bUnit).
- `ConsultaDoc.IntegrationTests`: a API via `WebApplicationFactory`, com Postgres e MinIO reais via Testcontainers (precisa de Docker) e a IA falsa (chat e embeddings).

O CI do GitHub Actions roda o build e todos os testes em cada PR e push na `main`, sem segredos de IA.

### Vetores reais

Um teste da busca híbrida usa vetores do Gemini gravados em `tests/ConsultaDoc.IntegrationTests/Questions/vetores-reais.json`. Enquanto o arquivo não existe, o teste é pulado. Para gravá-lo, ou regravá-lo quando os textos de `VetoresReais.cs` mudarem, configure a chave do Gemini (veja "Segredos locais") e rode:

```bash
dotnet run --project tests/ConsultaDoc.IntegrationTests -- -explicit only -method "*Gravar_os_vetores_reais"
```
