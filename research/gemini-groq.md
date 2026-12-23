# Gemini e Groq: cotas, modelos e compatibilidade OpenAI

> Pesquisa da issue #2. Fontes consultadas em **2026-12-23**. Os planos gratuitos mudam com frequência: confira de novo antes de implementar.
> Notação: **[fonte]** = afirmação lida na fonte primária citada; **[não verificado]** = não confirmado em fonte primária.

## Resumo para decisão

| Tema | Gemini (free tier) | Groq (Free plan) |
| --- | --- | --- |
| Cartão de crédito | Não exigido: contas novas começam no Free Tier e billing só é exigido para o pago | Não exigido para o Free; método de pagamento só para subir ao Developer |
| Modelo de chat sugerido | `gemini-3.8-flash` (estável) ou `gemini-3.5-flash-lite` (estável) | `openai/gpt-oss-120b` (produção) |
| Contexto do chat | 1.048.576 tokens de entrada, 65.536 de saída | 131.072 tokens de contexto, 65.536 de saída |
| Cota do chat | **Não publicada na documentação**; só visível no painel do AI Studio (com login) | 10 RPM, 100 RPD, 8K TPM, 200K TPD |
| Embeddings | `gemini-embedding-001` (texto, 2.048 tokens) ou `gemini-embedding-2` (multimodal, 8.192 tokens); 3.072 dims por padrão, 128 a 3.072 | **Não oferece** (nenhum modelo de embedding listado) |
| Endpoint OpenAI | `https://generativelanguage.googleapis.com/v1beta/openai/` (beta) | `https://api.groq.com/openai/v1` |
| Uso dos dados (free) | **Usados para melhorar produtos** do Google, com revisão humana | Não retidos por padrão; logs de até 30 dias só para confiabilidade/abuso; ZDR opcional |
| Cota esgotada | HTTP 429 `RESOURCE_EXHAUSTED`; cabeçalho `Retry-After` não documentado | HTTP 429 + cabeçalho `retry-after` (segundos) + `x-ratelimit-*` |

Achados que mexem na stack:

1. **Embedding de 3.072 dimensões não cabe em índice pgvector do tipo `vector`** (HNSW/IVFFlat indexam até 2.000 dims). Use `output_dimensionality`/`dimensions` = 768 ou 1536 (recomendados pelo Google), ou guarde como `halfvec` (até 4.000 dims).
2. **O Groq não tem embeddings.** O fallback cobre só o chat. Se a cota de embeddings do Gemini acabar, a ingestão para (o que é aceitável: fica na fila do BackgroundService e tenta depois). Trocar o modelo de embedding exige reindexar tudo, então não existe "fallback" de embedding sem reprocessar.
3. **Cota do Groq free é apertada para RAG:** 8K tokens por minuto em `gpt-oss-120b`. Um prompt com ~6 trechos de ~500 tokens mais a resposta já gasta 4K a 5K tokens: na prática **1 a 2 perguntas por minuto e 100 por dia** no reserva.
4. **Os modelos Llama do Groq (`llama-3.3-70b-versatile`, `llama-3.1-8b-instant`) foram desativados para free/developer em 2026-08-16.** Não usá-los.
5. **Microsoft.Extensions.AI já tem fallback pronto:** `OrderedFailoverChatClient` (experimental, `MEAI001`). Não é preciso Polly nem middleware próprio para o failover básico.
6. **Termos do Gemini free:** "Do not submit sensitive, confidential, or personal information". Confirma a decisão da demo de usar só documentos públicos. No EEE/Suíça/Reino Unido, apps para usuários finais só com o plano pago.

## 1. Gemini (Google AI Studio / Gemini Developer API)

As URLs `ai.google.dev/gemini-api/docs/*` agora redirecionam (301) para `aistudio.google.com/docs/*`.

### 1.1 Plano gratuito e cartão

- Contas novas começam no Free Tier e recebem projeto e chave de API automaticamente; subir para o pago "means linking a billing account". Não há exigência de cartão no free. [fonte](https://aistudio.google.com/docs/billing)
- Elegibilidade do Free: "Active project or free trial; some projects need verification". Tier 1 exige billing + pré-pagamento mínimo (geralmente US$ 5). [fonte](https://aistudio.google.com/docs/rate-limits)
- O free está disponível em "many regions" (ver lista de regiões). [fonte](https://aistudio.google.com/docs/billing)

### 1.2 Modelos de chat com free tier

Da página de preços (coluna "Free of charge" no Standard), todos com "Used to improve our products: Yes" no free e "No" no pago [fonte](https://aistudio.google.com/docs/pricing):

`gemini-helium`, `gemini-4-hydrogen`, `gemini-3.8-flash`, `gemini-3.6-flash`, `gemini-3.5-flash-lite`, `gemini-3.1-flash-lite`, `gemini-3-flash-preview`, `gemini-2.5-flash-lite`.

Sem free tier: `gemini-4-carbon`, `gemini-4-neon`, `gemini-3.1-pro-preview` e os modelos de imagem/vídeo.

Detalhes dos candidatos:

| Modelo | Entrada | Saída | Status | Atualização | Fonte |
| --- | --- | --- | --- | --- | --- |
| `gemini-3.8-flash` | 1.048.576 | 65.536 | Estável; structured outputs, function calling, thinking (low/medium/high; `minimal` dá erro) | set/2026 | [fonte](https://aistudio.google.com/docs/models/gemini-3.8-flash) |
| `gemini-3.5-flash-lite` | 1.048.576 | 65.536 | Estável; structured outputs, function calling, thinking; context caching não disponível no free | jul/2026 | [fonte](https://aistudio.google.com/docs/models/gemini-3.5-flash-lite) |
| `gemini-helium` | 1.048.576 (janela única entrada+saída) | 65.536 por padrão | Estável; free sem Grounding, Batch e Flex | dez/2026 | [fonte](https://aistudio.google.com/docs/models/gemini-helium) |
| `gemini-2.5-flash-lite` | — | — | "access limited to past users" | — | [fonte](https://aistudio.google.com/docs/models) |

Pela compatibilidade OpenAI, o raciocínio (thinking) **não pode ser desligado** nos modelos Gemini 3 e 4; dá para reduzir com `reasoning_effort` [fonte](https://aistudio.google.com/docs/openai). Os tokens de raciocínio aumentam latência e consumo de cota.

### 1.3 Cotas do free tier

- **A documentação não publica RPM/TPM/RPD do free para os modelos de texto nem para os de embedding.** A página diz: "Rate limits depend on a variety of factors (such as your usage tier) and can be viewed in Google AI Studio" e "Specified rate limits are not guaranteed". As tabelas com números do free existem só para modelos especiais (Transcribe, Live, Decision). [fonte](https://aistudio.google.com/docs/rate-limits) (também em `ai.google.dev/gemini-api/docs/rate-limits.md.txt`)
- Os números reais ficam no painel https://aistudio.google.com/rate-limit, que exige login.
- Limites aplicados **por projeto**, não por chave. RPD zera à meia-noite do horário do Pacífico. [fonte](https://aistudio.google.com/docs/rate-limits)
- Fontes secundárias (não primárias) citam cerca de 5 RPM no free para `gemini-3.8-flash` [não verificado] ([activepieces, dez/2026](https://www.activepieces.com/blog/gemini-api-rate-limits-for-every-tier-in-2026.md)).

**Ação:** com a chave criada, o dono do projeto anota os números do painel do AI Studio para o modelo de chat e o de embedding escolhidos, e guarda esses valores na configuração do rate limiting por IP.

### 1.4 Modelos de embedding

Ambos têm free tier ("Free of charge" no Standard; Batch não disponível no free; dados usados para melhorar produtos no free) [fonte](https://aistudio.google.com/docs/pricing). Detalhes [fonte](https://aistudio.google.com/docs/embeddings):

| | `gemini-embedding-001` | `gemini-embedding-2` |
| --- | --- | --- |
| Entrada | Só texto | Texto, imagem, vídeo, áudio, PDF |
| Limite de tokens de entrada | **2.048** | **8.192** |
| Dimensões padrão | 3.072 | 3.072 |
| `output_dimensionality` | 128 a 3.072 (recomendados 768, 1536, 3072) | 128 a 3.072 (recomendados 768, 1536, 3072) |
| Normalização em dimensões menores | **Manual** (normalizar o vetor se ≠ 3.072) | Automática |
| Tipo de tarefa | Campo `task_type` (`RETRIEVAL_DOCUMENT`, `RETRIEVAL_QUERY`...) | Sem `task_type`: a tarefa vai no texto, ex. `task: search result \| query: {conteúdo}` |
| Preço pago (referência) | US$ 0,15 / 1M tokens | US$ 0,20 / 1M tokens (texto) |

Observações para o ConsultaDoc:

- Pelo endpoint OpenAI não existe campo `task_type`. Com `gemini-embedding-001` via OpenAI, a assimetria documento/pergunta se perde [não verificado se há `extra_body` para isso]. Com `gemini-embedding-2`, a tarefa vai no próprio texto, o que funciona por qualquer endpoint.
- O tamanho do trecho (chunk) precisa ficar abaixo do limite de entrada: 2.048 tokens no 001, 8.192 no 2.
- **pgvector:** índices HNSW/IVFFlat aceitam `vector` até 2.000 dimensões e `halfvec` até 4.000 [fonte](https://github.com/pgvector/pgvector#readme). Então 3.072 dims exige `halfvec` ou redução para 768/1536.

### 1.5 Endpoint compatível com OpenAI

Base URL `https://generativelanguage.googleapis.com/v1beta/openai/`. "Support for the OpenAI libraries is still in beta while we extend feature support." [fonte](https://aistudio.google.com/docs/openai)

| Recurso | Situação | Observação |
| --- | --- | --- |
| Chat completions | Sim | |
| Streaming | Sim (`stream=True`) | |
| Embeddings | Sim (`gemini-embedding-2` ou `gemini-embedding-001`) | Exemplos só com `input` e `model`; `dimensions` e `encoding_format` **não documentados** |
| Saída estruturada | Sim, via `beta.chat.completions.parse` (Pydantic/Zod), que envia `response_format` do tipo `json_schema` | Não há menção explícita a `strict` |
| Function calling | Sim (`tools`, `tool_choice`) | |
| Parâmetros não suportados | Não há lista; em imagem, parâmetros desconhecidos são "silently ignored" | |

Ponto a testar: o SDK `OpenAI` .NET 2.15.0 sempre pede embeddings com `encoding_format = base64` ([EmbeddingClient.cs](https://github.com/openai/openai-dotnet/blob/OpenAI_2.15.0/OpenAI/src/Custom/Embeddings/EmbeddingClient.cs), linhas 265/285/312). A doc do Gemini não diz se aceita base64, nem se respeita `dimensions` [não verificado]. Teste de fumaça obrigatório no primeiro spike; se falhar, usar o endpoint nativo do Gemini (`embedContent`) com um `IEmbeddingGenerator` próprio ou o pacote oficial do Google.

### 1.6 Erros de cota

- 429 `RESOURCE_EXHAUSTED` e 503 `UNAVAILABLE` são transitórios: tentar de novo com backoff exponencial e jitter. Não repetir 400, 402 e 403. [fonte](https://aistudio.google.com/docs/troubleshooting)
- A tabela de erros HTTP mostra dois códigos 429: `rate_limit_exceeded` (esperar e tentar de novo) e `quota_exceeded` (esperar o reset da cota). [fonte](https://aistudio.google.com/docs/api-errors)
- A documentação **não menciona** cabeçalho `Retry-After` nem `RetryInfo/retryDelay` [não verificado no tráfego real]. Não dependa dele: trate qualquer 429 como "trocar de provedor".

### 1.7 Termos de uso dos dados (Unpaid Services)

Termos em vigor desde 23/03/2026 [fonte](https://aistudio.google.com/docs/terms):

- O Google usa prompts e respostas para "provide, improve, and develop" produtos e tecnologias de ML.
- Revisores humanos podem ler e anotar entradas e saídas. Os dados são desvinculados da conta, da chave e do projeto antes da revisão.
- "Do not submit sensitive, confidential, or personal information to the Unpaid Services."
- No EEE, Suíça e Reino Unido valem os termos do pago para todos, e só é permitido oferecer API Clients a usuários com Paid Services.
- Idade mínima de 18 anos. Uso só em regiões disponíveis.
- Pago: prompts não são usados para melhorar produtos, apenas logados por tempo limitado para abuso e exigências legais.

## 2. Groq

### 2.1 Plano gratuito e cartão

- Free plan sem cartão. Para subir ao Developer "you'll need to provide a valid payment method (credit card, US bank account, or SEPA debit account)". [fonte](https://console.groq.com/docs/billing-faqs)
- A ausência de cartão no cadastro do Free é afirmada pela comunidade da Groq ([fórum](https://community.groq.com/t/is-there-a-free-tier-and-what-are-its-limits/790)). A página primária só fala do upgrade.

### 2.2 Modelos e cotas do Free plan

Cotas do Free plan, extraídas da tabela "Free Plan Limits" (dados `freeRows` do HTML), com limites **por organização** e tokens em cache não contados [fonte](https://console.groq.com/docs/rate-limits):

| Modelo | RPM | RPD | TPM | TPD | Contexto / saída máx. ([modelos](https://console.groq.com/docs/models)) | Status |
| --- | --- | --- | --- | --- | --- | --- |
| `openai/gpt-oss-120b` | 10 | 100 | 8K | 200K | 131.072 / 65.536 | Produção |
| `openai/gpt-oss-20b` | 10 | 100 | 8K | 200K | 131.072 / 65.536 | Produção |
| `qwen/qwen3.8-27b` | 10 | 100 | 8K | 200K | 131.072 / 16.384 | Preview |
| `openai/gpt-oss-safeguard-20b` | 3 | 100 | 2K | 200K | 131.072 / 65.536 | Preview |

Também na tabela: Llama Prompt Guard, Orpheus (TTS) e Whisper (áudio), que não interessam aqui. Para comparar, o Developer plan dá 1K RPM, 500K RPD e 250K TPM ao `gpt-oss-120b`.

- `meta-models/muse-spark-open` e `minimaxai/minimax-m2.7` aparecem como preview em Models, mas **não estão** na tabela do Free [não verificado se funcionam no free].
- `llama-3.1-8b-instant` e `llama-3.3-70b-versatile` foram desativados em **2026-08-16** "for free and developer-tier usage". Substitutos recomendados: `gpt-oss-20b` e `gpt-oss-120b`/`qwen`. [fonte](https://console.groq.com/docs/deprecations) (A página Models ainda os lista como produção, o que vale para enterprise.)
- Modelos preview "should not be used in production environments as they may be discontinued at short notice" [fonte](https://console.groq.com/docs/models). Prefira `gpt-oss-120b`.
- **Consequência prática:** com 8K TPM, uma requisição grande consome o minuto inteiro. Mantenha o contexto do RAG em poucos trechos (~3K a 4K tokens) quando o Groq estiver ativo.

### 2.3 Embeddings

**O Groq não oferece embeddings utilizáveis.** A página Models não lista nenhum modelo de embedding, e a tabela de cotas do Free também não. O guia `/docs/guides/embeddings` retorna 404 (testado em 2026-12-23). O schema OpenAPI da [API reference](https://console.groq.com/docs/api-reference) ainda descreve `POST /openai/v1/embeddings` com `nomic-embed-text-v1_5`, mas como resíduo, sem modelo disponível. Conclusão: embeddings só pelo Gemini.

### 2.4 Endpoint compatível com OpenAI

Base URL `https://api.groq.com/openai/v1`. Campos que causam **400**: `logprobs`, `logit_bias`, `top_logprobs`, `messages[].name`, e `n` precisa ser 1. `temperature: 0` vira `1e-8`. [fonte](https://console.groq.com/docs/openai)

| Recurso | Situação | Fonte |
| --- | --- | --- |
| Chat completions | Sim | [api-reference](https://console.groq.com/docs/api-reference) |
| Streaming | Sim (chunks de chat completion) | [api-reference](https://console.groq.com/docs/api-reference) |
| Saída estruturada `json_schema` | Sim. `strict: true` (decodificação restrita) em `gpt-oss-20b`, `gpt-oss-120b`, `qwen3.8-27b`, `muse-spark-open`. `strict: false` (best-effort, pode dar 400) nesses mais `gpt-oss-safeguard-20b` | [structured-outputs](https://console.groq.com/docs/structured-outputs) |
| Limitação importante | "Streaming and tool use are not currently supported with Structured Outputs." Strict exige todos os campos em `required` e `additionalProperties: false` | idem |
| `json_object` | Todos os modelos (sem validação de schema; o prompt precisa pedir JSON) | idem |
| Embeddings | Não (ver 2.3) | |

**Decisão de design que decorre disso:** não dá para ter resposta estruturada (JSON com citações) **e** streaming ao mesmo tempo no Groq. Escolha um: (a) resposta estruturada sem streaming; ou (b) streaming de texto com marcadores de citação, ex. `[1]`, interpretados pela aplicação.

### 2.5 Erros e cabeçalhos de cota

[fonte](https://console.groq.com/docs/rate-limits), [erros](https://console.groq.com/docs/errors)

- Cota excedida: **HTTP 429**.
- `retry-after`: segundos a esperar, enviado só junto do 429.
- Sempre presentes: `x-ratelimit-limit-requests` (RPD), `x-ratelimit-limit-tokens` (TPM), `x-ratelimit-remaining-requests`, `x-ratelimit-remaining-tokens`, `x-ratelimit-reset-requests`, `x-ratelimit-reset-tokens`.
- Outros: 413 (corpo grande demais), 498 (capacidade do Flex esgotada; só no pago), 503 (sobrecarga). O corpo é `{"error": {"message", "type"}}`; `error.code` não está documentado.

### 2.6 Dados

[fonte](https://console.groq.com/docs/your-data)

- "By default, Groq does not retain customer data for inference requests."
- Pode registrar temporariamente entradas e saídas para resolver erros de confiabilidade ou investigar abuso, por até 30 dias. Isso pode ser desligado em Data Controls.
- Zero Data Retention (ZDR) está disponível para todos os clientes nas configurações e desliga batch e fine-tuning.
- Os dados ficam em buckets do GCP nos EUA.
- A página não fala de treino com dados do cliente [não verificado].

## 3. Microsoft.Extensions.AI

### 3.1 Versões (NuGet, 2026-12-23)

- `Microsoft.Extensions.AI.OpenAI` **11.1.0** (estável, publicado em 2026-12-08). Depende de `Microsoft.Extensions.AI.Abstractions` 11.1.0 e `OpenAI` 2.15.0. Descrição: "Implementation of generative AI abstractions for OpenAI-compatible endpoints." [nuget](https://www.nuget.org/packages/Microsoft.Extensions.AI.OpenAI/11.1.0)
- `Microsoft.Extensions.AI` 11.1.0, `Microsoft.Extensions.Http.Resilience` 11.1.0. Release `v11.1.0` do repositório dotnet/extensions saiu em 2026-12-09. [releases](https://github.com/dotnet/extensions/releases)

### 3.2 Uso com Gemini e Groq

Os dois usam o mesmo padrão: `new OpenAIClient(new ApiKeyCredential(key), new OpenAIClientOptions { Endpoint = new Uri(baseUrl) })`, e depois `.GetChatClient(model).AsIChatClient()` e `.GetEmbeddingClient(model).AsIEmbeddingGenerator()`. Cuidado: a URL do Gemini termina em `/openai/` e a barra final importa na composição de rotas [não verificado; testar].

- **Saída estruturada:** `GetResponseAsync<T>()` vira `response_format` `json_schema`. O schema passa sempre pela transformação "strict" (`DisallowAdditionalProperties = true`, `RequireAllProperties = true`). A flag `strict` só é enviada se `ChatOptions.AdditionalProperties["strict"] = true`. [OpenAIChatClient.cs](https://github.com/dotnet/extensions/blob/v11.1.0/src/Libraries/Microsoft.Extensions.AI.OpenAI/OpenAIChatClient.cs) (linhas 684-703), [OpenAIClientExtensions.cs](https://github.com/dotnet/extensions/blob/v11.1.0/src/Libraries/Microsoft.Extensions.AI.OpenAI/OpenAIClientExtensions.cs) (linhas 35-56). Isso já atende às exigências do modo strict do Groq.
- **Embeddings:** `EmbeddingGenerationOptions.Dimensions` (ou `defaultModelDimensions`) é enviado como `dimensions` [OpenAIEmbeddingGenerator.cs](https://github.com/dotnet/extensions/blob/v11.1.0/src/Libraries/Microsoft.Extensions.AI.OpenAI/OpenAIEmbeddingGenerator.cs). Falta confirmar se o Gemini respeita esse campo (ver 1.5).
- O SDK OpenAI .NET (System.ClientModel) já repete sozinho requisições com 429/5xx antes de lançar `ClientResultException` [não verificado na versão 2.15.0]. Para o failover ser rápido, reduza as tentativas internas (`OpenAIClientOptions.RetryPolicy`) [não verificado].

### 3.3 Fallback entre IChatClient: já existe

Desde ago/2026 (PR "Add extensible chat client routing" #7662), o pacote `Microsoft.Extensions.AI` traz a pasta `ChatRouting` com [fonte, tag v11.1.0](https://github.com/dotnet/extensions/tree/v11.1.0/src/Libraries/Microsoft.Extensions.AI/ChatRouting):

- `FailoverChatClient` (abstrata), derivada de `RoutingChatClient`, com `MaximumAttemptsPerRequest` e o gancho `OnRoutingUpdateAsync(context, attempt, isTerminal, ct)`.
- **`OrderedFailoverChatClient(IReadOnlyList<IChatClient> clients, bool leaveOpen = false)`**: "The clients are tried in order. An invocation failure before streaming output is exposed advances to the next client. Cancellation and failures after streaming output is exposed are propagated without failover. [...] When every client has failed, the final failure is rethrown."
- `SemanticRoutingChatClient` (roteamento por conteúdo, não necessário aqui).
- Tudo marcado `[Experimental("MEAI001")]`: exige `<NoWarn>MEAI001</NoWarn>` ou `#pragma`, e a API pode mudar.
- Faz failover em **qualquer** exceção não cancelada, não só em 429. Para trocar só em cota/5xx, derive de `FailoverChatClient`, ou envolva o cliente primário num middleware (`ChatClientBuilder.Use(...)`) que converte apenas os erros desejados.
- Em streaming, o failover só acontece antes do primeiro chunk. É o comportamento certo para o ConsultaDoc.
- **Não existe equivalente para `IEmbeddingGenerator`** (a pasta `Embeddings` tem só Caching, Logging, OpenTelemetry e ConfigureOptions). Isso não atrapalha, já que o Groq não tem embeddings.

Alternativas: Polly ou `Microsoft.Extensions.Http.Resilience` atuam no `HttpClient` (retry, circuit breaker) e servem para retry no mesmo provedor, não para trocar de provedor. Um middleware próprio com `ChatClientBuilder.Use` / `DelegatingChatClient` continua possível, mas não é mais necessário.

**Recomendação:** `OrderedFailoverChatClient([gemini, groq])`, com o cliente Gemini usando poucas tentativas internas. Opcionalmente, um circuit breaker simples ("Gemini deu 429 → pular por N minutos") implementado no `OnRoutingUpdateAsync` de uma subclasse de `FailoverChatClient`.

## 4. Incertezas em aberto

1. **Cotas do Gemini free (RPM/TPM/RPD) para chat e embedding:** não publicadas. É preciso ler o painel do AI Studio logado.
2. **Gemini via OpenAI:** falta confirmar `encoding_format=base64` (padrão do SDK .NET), o parâmetro `dimensions` e o `strict` do `json_schema`. Fazer um teste de fumaça.
3. **Gemini 429:** falta confirmar se o `Retry-After` ou o `retryDelay` chega pelo endpoint OpenAI.
4. **Groq:** falta confirmar se `muse-spark-open`/`minimax-m2.7` funcionam no Free, e se o Groq treina com dados do cliente (a página de dados não diz).
5. **Repetição automática do SDK OpenAI .NET 2.15.0 diante de 429:** quantas tentativas faz e se respeita o `retry-after`.
