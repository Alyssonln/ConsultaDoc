# Pesquisa: Langfuse gratuito e OpenTelemetry com Microsoft.Extensions.AI

> Issue: #7. Pesquisa feita em 2026-12-23, contra fontes primárias (documentação e código-fonte oficiais). Versões conferidas nessa data: Microsoft.Extensions.AI 11.1.0 (tag `v11.1.0` de dotnet/extensions, 2026-12-09), Langfuse v4.104.0 (2026-12-23), OpenTelemetry.Exporter.OpenTelemetryProtocol 1.22.0, semantic-conventions-genai v0.1.0 (2026-11-21) e `main`.

## Pergunta

Como registrar tokens, latência e trechos usados em cada resposta, sem custo?

## Resumo

- O plano **Hobby** do Langfuse Cloud é gratuito e **não exige cartão**: 50 mil unidades por mês, 30 dias de acesso aos dados, 2 usuários. Cada trace, observação (span) e score conta como uma unidade.
- O Langfuse recebe traces do .NET por **OTLP sobre HTTP** (protobuf ou JSON, **sem gRPC**) em `https://cloud.langfuse.com/api/public/otel/v1/traces`. Ele lê os atributos `gen_ai.*` que o Microsoft.Extensions.AI emite, inclusive `gen_ai.usage.input_tokens` e `gen_ai.usage.output_tokens`.
- `UseOpenTelemetry()` cria um span por chamada (`chat {modelo}` e `embeddings {modelo}`) com modelo, provedor, tokens e duração. O conteúdo do prompt e da resposta só entra com `EnableSensitiveData = true`. O texto enviado ao gerador de embeddings **nunca** é registrado.
- Nenhuma biblioteca registra os trechos recuperados: o ConsultaDoc cria o próprio span de recuperação, com `langfuse.observation.type = retriever` e os trechos e scores em `langfuse.observation.output` (JSON). O Langfuse **não** converte `gen_ai.operation.name = retrieval` em retriever sozinho.
- A pilha de custo zero continua de pé. A alternativa gratuita mais simples é o **Aspire Dashboard** (local, em memória). A alternativa hospedada é o **Grafana Cloud Free** (sem cartão, 14 dias de retenção).

## 1. Plano gratuito do Langfuse Cloud

Fonte: <https://langfuse.com/pricing> (consultada em 2026-12-23).

| Item | Hobby (grátis) |
| --- | --- |
| Cartão de crédito | Não exige ("does not require a credit card", FAQ da página) |
| Unidades incluídas | 50 mil por mês |
| O que é uma unidade | Cada trace, observação, score e resultado de faceta conta como 1 unidade |
| Acesso aos dados | 30 dias. Dados mais antigos continuam guardados e voltam a ficar acessíveis num upgrade |
| Usuários | 2 |
| Limite de ingestão | 1.000 requisições/min |
| Outros limites de API | API geral 30 req/min, Datasets 100 req/min, Observations v2 30 req/min, Metrics v2 100 req/dia |
| Uso adicional | Não há ("--" na tabela): o Hobby não tem cobrança por excedente |

**O que acontece ao passar de 50 mil.** A página de preços não diz. O código-fonte do Langfuse diz:

- `worker/src/ee/usageThresholds/constants.ts`: o plano gratuito tem limite de 50.000 eventos. Há e-mails de aviso ao chegar a 50 mil, 100 mil e 200 mil, e a **ingestão é bloqueada em 250 mil** (`BLOCKING_THRESHOLD = MAX_EVENTS_FREE_PLAN * 5`). A contagem é por ciclo de cobrança mensal (`usageAggregation.ts`, `getBillingCycleStart`).
- `web/src/pages/api/public/otel/v1/traces/index.ts`: com a organização bloqueada, o endpoint OTLP responde com erro `"Ingestion suspended: Usage threshold exceeded. Please upgrade your plan."`.

Ou seja, estourar o plano não gera cobrança, porque não há cartão. Primeiro chegam avisos por e-mail e depois os dados deixam de ser aceitos até o próximo ciclo. A aplicação não deve falhar por isso: o exportador OTLP roda em segundo plano (processador em lote) e só descarta os spans.

**Conta de unidades para o ConsultaDoc.** Cada span exportado é uma observação, e cada trace também conta. Uma pergunta típica gera 1 trace + span raiz + recuperação + embedding da pergunta + chat, ou seja, cerca de 5 unidades. Com isso cabem umas 10 mil perguntas por mês nas 50 mil unidades. A ingestão de PDFs também consome unidades (um span de embedding por lote de trechos). Spans de HttpClient, EF Core ou Npgsql multiplicam o consumo e não devem ir para o Langfuse (ver seção 2).

## 2. Como o Langfuse recebe dados do .NET

Fontes: <https://langfuse.com/integrations/native/opentelemetry>, <https://langfuse.com/integrations/native/opentelemetry/migration-to-v4>, <https://langfuse.com/resources/engineering/opentelemetry-languages.md> e o código de langfuse/langfuse em `main` (2026-12-23).

**Endpoint.** Região EU: `https://cloud.langfuse.com/api/public/otel`. Região US: `https://us.cloud.langfuse.com/api/public/otel`. Para traces, o caminho completo é `.../api/public/otel/v1/traces`.

**Protocolo.** OTLP sobre HTTP, com `http/protobuf` ou `http/json`. O gRPC **não** é suportado. O exportador .NET usa gRPC por padrão, então é obrigatório definir `OtlpExportProtocol.HttpProtobuf`. Com `HttpProtobuf` e o endpoint definido no código, o README do exportador diz que é preciso passar a URL completa, com `/v1/traces` (<https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol/README.md>).

**Autenticação.** A documentação atual mostra:

```
Authorization=Bearer sk-lf-...,langfuse-project-id=<id-do-projeto>,x-langfuse-ingestion-version=4
```

O código (`web/src/features/apiKey/helpers/parseAuthorizationHeader.ts`) aceita **os dois** formatos: `Basic base64(pk-lf-...:sk-lf-...)`, que era o formato documentado antes, e `Bearer <token>`. O cabeçalho `x-langfuse-ingestion-version: 4` ativa a ingestão em tempo real do modelo de dados v4. Sem ele, os dados podem levar até 10 minutos para aparecer.

**Só traces.** A rota `/api/public/otel/v1/metrics` existe, mas a função dela é vazia (`fn: async () => {}`): aceita e descarta as métricas. Métricas como `gen_ai.client.token.usage` não servem no Langfuse. Os tokens chegam pelos atributos dos spans.

**Atributos que o Langfuse entende** (doc + `packages/shared/src/server/otel/OtelIngestionProcessor.ts` e `ObservationTypeMapper.ts`):

| Atributo | Uso no Langfuse |
| --- | --- |
| `gen_ai.operation.name` | Tipo da observação: `chat`, `generate_content` e `text_completion` viram GENERATION, `embeddings` vira EMBEDDING, `execute_tool` vira TOOL, `invoke_agent` vira AGENT. **`retrieval` não está no mapa.** |
| `gen_ai.request.model`, `gen_ai.response.model` | Modelo (e cálculo de custo, quando o modelo é conhecido) |
| `gen_ai.request.*` | Parâmetros do modelo |
| `gen_ai.usage.input_tokens` / `output_tokens` (e os antigos `prompt_tokens` / `completion_tokens`) | Uso de tokens. Outros `gen_ai.usage.*` entram como detalhes de uso |
| `gen_ai.input.messages`, `gen_ai.output.messages`, `gen_ai.prompt`, `gen_ai.completion` | Entrada e saída da observação |
| `gen_ai.conversation.id` | Sessão |
| `langfuse.observation.type` | Força o tipo: `span`, `generation`, `event`, `embedding`, `agent`, `tool`, `chain`, `retriever`, `guardrail`, `evaluator`. Tem prioridade sobre as outras regras |
| `langfuse.observation.input` / `.output` (JSON) | Entrada e saída. Têm prioridade sobre os outros mapeamentos |
| `langfuse.observation.metadata.*`, `langfuse.trace.metadata.*` | Metadados filtráveis |
| `langfuse.trace.name`, `langfuse.trace.tags`, `langfuse.user.id`, `langfuse.session.id`, `langfuse.environment`, `langfuse.release` | Campos do trace |

Na v4, a entrada e a saída do trace (`langfuse.trace.input`/`output`) estão **obsoletas**. A pergunta e a resposta finais vão em `langfuse.observation.input`/`output` do **span raiz**.

**Filtragem.** A doc avisa que o Langfuse exige que o span raiz seja enviado. Mandar só alguns spans de um trace pode deixar o trace incompleto. Na prática, o ConsultaDoc deve registrar no `TracerProvider` só as fontes que importam: a própria `ActivitySource` (que cria o span raiz da pergunta) e `Experimental.Microsoft.Extensions.AI`, sem `AddAspNetCoreInstrumentation` nem `AddHttpClientInstrumentation` no exportador do Langfuse.

**SDK .NET oficial.** Não existe. A Langfuse orienta usar o SDK OpenTelemetry da própria linguagem. Existem pacotes NuGet da comunidade (por exemplo, `Langfuse.OpenTelemetry`), mas não são necessários.

Esboço de configuração (não testado):

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddSource("ConsultaDoc")                              // span raiz e recuperação
        .AddSource("Experimental.Microsoft.Extensions.AI")     // chat e embeddings
        .AddOtlpExporter(o =>
        {
            o.Protocol = OtlpExportProtocol.HttpProtobuf;
            o.Endpoint = new Uri("https://cloud.langfuse.com/api/public/otel/v1/traces");
            o.Headers = $"Authorization=Bearer {secretKey},langfuse-project-id={projectId},x-langfuse-ingestion-version=4";
        }));
```

## 3. O que `UseOpenTelemetry()` do Microsoft.Extensions.AI emite

Fonte: código de dotnet/extensions na tag `v11.1.0`, em `src/Libraries/Microsoft.Extensions.AI/`: `ChatCompletion/OpenTelemetryChatClient.cs`, `Embeddings/OpenTelemetryEmbeddingGenerator.cs` e `OpenTelemetryConsts.cs`. O pacote 11.1.0 tem alvo `net10.0`.

- **Convenção seguida:** GenAI semantic conventions **v1.41**, marcada como experimental e sujeita a mudança (comentário da classe).
- **Nome da `ActivitySource` e do `Meter`:** `Experimental.Microsoft.Extensions.AI` por padrão. Pode ser trocado pelo parâmetro `sourceName` de `UseOpenTelemetry(loggerFactory, sourceName, configure)`.
- Os spans só são criados se houver um listener (`_activitySource.HasListeners()`). Sem `AddSource(...)`, nada é emitido.

**IChatClient**, um span por chamada:

- Nome `chat {modelId}`, `ActivityKind.Client`.
- Sempre: `gen_ai.operation.name = chat`, `gen_ai.request.model`, `gen_ai.provider.name` e `server.address`/`server.port` (vindos de `ChatClientMetadata`), mais `gen_ai.request.stream` quando é streaming.
- Opções da requisição, quando definidas: `gen_ai.request.temperature`, `max_tokens`, `top_p`, `top_k`, `seed`, `stop_sequences`, `frequency_penalty`, `presence_penalty`, `gen_ai.output.type`, `gen_ai.conversation.id` e `gen_ai.tool.definitions`.
- Resposta: `gen_ai.response.id`, `gen_ai.response.model`, `gen_ai.response.finish_reasons`, **`gen_ai.usage.input_tokens`**, **`gen_ai.usage.output_tokens`**, `gen_ai.usage.cache_read.input_tokens`, `gen_ai.usage.reasoning.output_tokens` e `gen_ai.response.time_to_first_chunk` (streaming). Em caso de erro, `error.type`.
- **Conteúdo (opcional):** só com `EnableSensitiveData = true`, ou com a variável de ambiente `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true`. A propriedade definida no código vence a variável. Nesse caso entram `gen_ai.system_instructions`, `gen_ai.input.messages`, `gen_ai.output.messages` e as `AdditionalProperties` como tags. Como o prompt do RAG contém os trechos, ligar essa opção já mostra no Langfuse os trechos enviados ao LLM.
- **Métricas:** `gen_ai.client.operation.duration`, `gen_ai.client.token.usage` e, em streaming, `gen_ai.client.operation.time_to_first_chunk` e `time_per_output_chunk`. O Langfuse descarta essas métricas (seção 2). A latência no Langfuse vem da duração do span.

**IEmbeddingGenerator**, um span por chamada a `GenerateAsync`:

- Nome `embeddings {modelId}`, `ActivityKind.Client`.
- `gen_ai.operation.name = embeddings`, `gen_ai.request.model`, `gen_ai.provider.name`, `server.address`/`port`, `gen_ai.embeddings.dimension.count`, `gen_ai.response.model` e **`gen_ai.usage.input_tokens`** (quando o provedor informa).
- O **texto de entrada nunca é registrado**, nem com `EnableSensitiveData`. Essa opção só adiciona as `AdditionalProperties`.

Os spans são filhos de `Activity.Current`. Basta criar o span raiz da pergunta antes de chamar o gerador de embeddings e o chat client para que tudo caia no mesmo trace.

**Cuidado com a ordem no pipeline:** `UseOpenTelemetry()` mede o que está **abaixo** dele. Se o fallback Gemini → Groq for um `IChatClient` decorador, colocar o OpenTelemetry abaixo do fallback (um por provedor) registra cada tentativa com o modelo certo. Colocá-lo acima registra só a chamada lógica.

## 4. Como anexar ao trace os trechos recuperados e seus scores

Nenhuma biblioteca faz isso por nós: a busca híbrida é código próprio (EF Core + pgvector + tsvector). O caminho é criar um span de recuperação com a própria `ActivitySource`.

**O que diz a convenção GenAI.** As convenções GenAI saíram do repositório principal e agora ficam em <https://github.com/open-telemetry/semantic-conventions-genai> (a página antiga em opentelemetry.io só aponta para lá). Primeira release: v0.1.0, de 2026-11-21. O span `gen_ai.retrieval` (`docs/gen-ai/registry/spans/gen_ai.retrieval.md`, status **Development**) define:

- Nome `retrieval`, kind `INTERNAL`, `gen_ai.operation.name = retrieval`.
- `gen_ai.retrieval.top_k` (Recommended).
- `gen_ai.retrieval.query.text` (Opt-In, pode conter dado sensível).
- `gen_ai.retrieval.documents` (Opt-In): lista de objetos `{ "id": string, "score": number }`, com propriedades extras permitidas pelo schema `model/gen-ai/gen-ai-retrieval-documents.json`.
- `gen_ai.data_source.id`.

O span `gen_ai.retrieval.client` está marcado como **obsoleto**.

**O que o Langfuse faz com isso.** O `ObservationTypeMapper.ts` não mapeia `retrieval`, e o processador não lê `gen_ai.retrieval.*`. Um span só com a convenção GenAI aparece como span genérico, com os atributos em metadados. Para aparecer como **retriever**, com os trechos legíveis, o span precisa trazer os atributos do Langfuse.

Proposta (esboço, não testado), seguindo as duas convenções ao mesmo tempo:

```csharp
using var activity = ConsultaDocTelemetry.Source.StartActivity("retrieval", ActivityKind.Internal);
activity?.SetTag("gen_ai.operation.name", "retrieval");
activity?.SetTag("gen_ai.retrieval.top_k", topK);
activity?.SetTag("langfuse.observation.type", "retriever");
activity?.SetTag("langfuse.observation.input", JsonSerializer.Serialize(new { pergunta, escopo }));
// ... busca híbrida ...
activity?.SetTag("langfuse.observation.output", JsonSerializer.Serialize(
    trechos.Select(t => new { id = t.ChunkId, documento = t.Documento, pagina = t.Pagina,
                              scoreVetorial = t.ScoreCosseno, scoreTexto = t.ScoreFts, scoreFinal = t.Score,
                              texto = t.Texto })));
activity?.SetTag("langfuse.observation.metadata.trechos_encontrados", trechos.Count);
```

Observações:

- Os **scores de similaridade** vão na saída ou nos metadados do span. Não use a API de *Scores* do Langfuse: ela serve para avaliações de qualidade, e cada score conta como uma unidade.
- `gen_ai.retrieval.documents` deveria ser gravado como `AnyValue` estruturado. O `Activity` do .NET só aceita tags primitivas ou arrays, então na prática a lista vai serializada em JSON. Para o Langfuse isso é suficiente.
- O span raiz da pergunta deve trazer `langfuse.trace.name = "pergunta"`, a pergunta em `langfuse.observation.input` e a resposta com as citações em `langfuse.observation.output`. Também vale adicionar metadados de escopo (`langfuse.trace.metadata.escopo`) e de "não consta" (`langfuse.trace.metadata.sem_resposta`).
- Os textos são de documentos públicos de exemplo (visão geral, "Privacidade"), então gravar o texto dos trechos não cria risco extra. Para economizar banda, dá para gravar só id, documento, página e score, e deixar o texto completo apenas no prompt (`gen_ai.input.messages`).

## 5. Alternativas gratuitas se o Langfuse não servir

| Opção | Custo e limites (fonte, 2026-12-23) | Prós | Contras |
| --- | --- | --- | --- |
| **Aspire Dashboard** (standalone, `mcr.microsoft.com/aspire/dashboard`) | Grátis e local. OTLP gRPC na porta 4317 e HTTP na 4318, UI na 18888. Dados **em memória** por padrão, descartados ao passar dos limites (<https://aspire.dev/dashboard/standalone/>) | Já faz parte da pilha (Aspire opcional). Tem visualizador GenAI que mostra mensagens, tokens e tool calls dos spans `gen_ai.*` (<https://aspire.dev/whats-new/aspire-9-5/>, <https://aspire.dev/whats-new/aspire-13-1/>) | "Designed for development and short-term diagnostics", segundo a própria página. Não serve para a demo pública no Render |
| **Grafana Cloud Free** (Tempo) | Sem cartão. 50 GB de traces por mês, retenção de 14 dias, 3 usuários (<https://grafana.com/pricing/>) | Recebe OTLP padrão e cobre também métricas e logs | Não é feito para LLM: tokens e trechos aparecem como atributos brutos, sem visão de geração e custo |
| **Langfuse self-hosted** | Código aberto, mas exige Web, Worker, PostgreSQL, Redis/Valkey, ClickHouse e storage S3 (<https://langfuse.com/self-hosting>) | Sem limite de unidades | Não cabe nos planos gratuitos de hospedagem da pilha (Render, Neon) |
| **Sem ferramenta externa** | Grátis | Gravar tokens, latência e ids dos trechos numa tabela do próprio Postgres (Neon) e exibir na interface | Mais código. Não é um trace de verdade |

Recomendação: **Langfuse Cloud Hobby (região EU) em produção e Aspire Dashboard no desenvolvimento local**. A mesma instrumentação OpenTelemetry serve aos dois, e só a configuração do exportador muda. As outras opções só entram se o Langfuse mudar o plano gratuito.

## Pontos em aberto

- **`langfuse-project-id`:** a doc o mostra junto com o Bearer, mas não diz se é obrigatório. Com Basic auth (pk:sk) o projeto sai da própria chave. Confirmar na implementação qual formato usar: o Basic é o mais seguro de funcionar, já que o código aceita os dois.
- **Tokens com Gemini e Groq pelo formato da OpenAI:** o `OpenTelemetryChatClient` só grava tokens se `ChatResponse.Usage` vier preenchido. Isso depende de o endpoint compatível com a OpenAI de cada provedor devolver `usage` (inclusive em streaming). Não foi verificado aqui. Vale um teste rápido na fatia de implementação.
- **Embeddings:** o mesmo vale para `Usage.InputTokenCount` no endpoint de embeddings do Gemini.
- **Mudanças de convenção:** tanto o Microsoft.Extensions.AI (v1.41, "Experimental") quanto o repositório semantic-conventions-genai (v0.1.0, Development) avisam que os nomes podem mudar. O Langfuse mantém compatibilidade com nomes antigos (`prompt_tokens`, `gen_ai.prompt`), o que reduz o risco.
- **Tamanho dos atributos:** não foi verificado se há limite de tamanho por atributo no Langfuse ou no exportador .NET para prompts longos com muitos trechos.
- **O que acontece entre 50 mil e 250 mil unidades:** o código só avisa por e-mail. A página de preços não promete essa folga, que pode mudar a qualquer momento. O planejamento deve contar com 50 mil.
