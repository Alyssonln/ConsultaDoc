# Armazenamento gratuito dos PDFs originais e abertura na página citada

> Pesquisa da issue #4. Fontes consultadas em 2026-12-23; as datas entre parênteses são a última atualização indicada pela própria página, quando havia.
> Restrição do projeto: só planos gratuitos **sem cartão de crédito**. API no Render free (Docker), banco no Neon free, front Blazor WebAssembly estático.

## Resumo

- **Cloudflare R2 está fora**: exige assinatura R2 pelo checkout e, segundo o changelog da Cloudflare, perfil de cobrança com meio de pagamento cadastrado.
- **Disco do Render free está fora**: sistema de arquivos efêmero e sem disco persistente no plano gratuito.
- **Melhor candidato: Neon Object Storage**, que fica no mesmo projeto do banco: 5 GB grátis por projeto, compatível com S3 (SigV4, path-style), URLs pré-assinadas de GET por até 7 dias e CORS liberado por padrão nos buckets criados pelas ferramentas da Neon. O ponto fraco: o tráfego de saída de 5 GB/mês por projeto é **compartilhado** com o Postgres.
- **Alternativa mais simples: `bytea` no próprio Postgres do Neon**, mas consome o 1 GB de armazenamento Postgres do projeto, que também guarda trechos e vetores.
- **Reserva externa: Backblaze B2**: 10 GB grátis, cadastro sem cartão, egress grátis até 3x o volume armazenado.
- **Supabase Storage é fraco** para este caso: 1 GB, 5 GB de egress e projeto pausado após 1 semana sem atividade.
- **Abrir na página citada**: o caminho confiável em todos os navegadores, celular incluído, é **PDF.js embutido** (`pdfjs-dist`) chamado por JS interop. O fragmento `#page=N` no visualizador nativo serve só como atalho em "abrir em nova aba": funciona em Chrome/Edge/Firefox de desktop e no Safari de macOS, mas o suporte no iOS e no Chrome Android não está garantido.

## 1. Onde guardar os PDFs

### Comparação

| Opção | Cartão? | Armazenamento grátis | Tráfego grátis | API / .NET | Acesso do navegador |
| --- | --- | --- | --- | --- | --- |
| Cloudflare R2 | **Sim** (assinatura + meio de pagamento) | 10 GB-mês | Egress grátis; 1 mi Class A, 10 mi Class B/mês | S3; exemplo oficial com `AWSSDK.S3` | URL pré-assinada |
| Backblaze B2 | Não | 10 GB | 3x o volume armazenado/mês; depois US$ 0,01/GB | S3 compatível (`AWSSDK.S3` apontando para o endpoint) | URL pré-assinada |
| Supabase Storage | Página não diz | 1 GB; upload máx. 50 MB | 5 GB egress | S3 compatível (SigV4), sem `PutBucketCors` | URL pré-assinada ou URL assinada da API Supabase |
| Neon Object Storage | Não (plano Free "no credit card required") | 5 GB por projeto | 5 GB/mês por projeto, **compartilhado com Postgres** | Subconjunto da API S3, SigV4, path-style | URL pré-assinada GET/PUT até 7 dias |
| `bytea` no Postgres do Neon | Não | Dentro de 1 GB/projeto (com trechos e vetores) | Os mesmos 5 GB/mês do projeto | EF Core / Npgsql, `byte[]` | Servido pela API |
| Disco do Render free | — | **Efêmero** | 5 GB/mês de banda do workspace | — | — |

### Detalhes e fontes

**Cloudflare R2**
- Plano gratuito: 10 GB-mês, 1 milhão de operações Class A, 10 milhões de Class B, egress grátis; vale só para a classe Standard. Fonte: <https://developers.cloudflare.com/r2/pricing/> (2026-12-15).
- Para começar é preciso "Complete the checkout flow to add an R2 subscription". Fonte: <https://developers.cloudflare.com/r2/get-started/> (2026-11-12).
- O changelog de 2026-11-25 diz que a conta precisa de "an existing billing profile with a payment method on file". O texto aparece numa nota geral sobre ativar assinaturas pela CLI/MCP, logo após o item do R2. Fonte: <https://developers.cloudflare.com/changelog/post/2026-11-25-activate-pay-as-you-go-cli-mcp/>.
- **Conclusão: quebra a regra "sem cartão".**
- Para registro: o exemplo oficial em .NET usa `AWSSDK.S3` com `ServiceURL = https://<ACCOUNT_ID>.r2.cloudflarestorage.com` e, no `PutObjectRequest`, `DisablePayloadSigning = true` e `DisableDefaultChecksumValidation = true`, porque o R2 não aceita o Streaming SigV4. Fonte: <https://developers.cloudflare.com/r2/examples/aws/aws-sdk-net/> (2026-04-21).

**Backblaze B2**
- "First 10GB storage is always free". O egress é grátis até 3x o volume médio armazenado no mês, e depois custa US$ 0,01/GB. As chamadas Class D têm 2.500 grátis por dia. Fonte: <https://www.backblaze.com/cloud-storage/pricing>.
- Página de cadastro: "No credit card required." Fonte: <https://www.backblaze.com/sign-up/cloud-storage>.
- Os caps de uso são opcionais. Sem eles, "unlimited charges can accrue", mas sem cartão cadastrado não há como cobrar. Fonte: <https://www.backblaze.com/docs/cloud-storage-data-caps-and-alerts> (2026-05-22).

**Supabase Storage**
- Plano Free: 1 GB de arquivos, 5 GB de egress, upload de até 50 MB. "Free projects are paused after 1 week of inactivity." Fonte: <https://supabase.com/pricing>.
- É compatível com S3 e aceita URL pré-assinada (SigV4), mas os endpoints de CORS do bucket não estão implementados. Fonte: <https://supabase.com/docs/guides/storage/s3/compatibility>.
- A pausa por inatividade conflita com uma demo de portfólio pouco acessada.

**Neon Object Storage** (novo; a documentação não indica se é GA ou beta)
- Plano Free: 1 GB de Postgres por projeto (20 GB no total da conta), Object Storage com cota própria de 5 GB por projeto e 5 GB/mês de transferência pública por projeto, "shared by Postgres, Object Storage, and Functions". Se a transferência estourar, o compute é suspenso e as requisições HTTP retornam 402 até o próximo ciclo. Fontes: <https://neon.com/pricing> e <https://neon.com/docs/introduction/plans>.
- A página de preços diz "no credit card required". Fonte: <https://neon.com/pricing>.
- Visão geral: "implements a subset of the S3 API". Há 4 regiões AWS (us-east-1, us-east-2, eu-central-1, ap-southeast-1). Os objetos ficam só na região do projeto, sem cache de borda. Cada branch do Neon tem sua própria visão do storage. Fonte: <https://neon.com/docs/storage/overview> (2026-12-17).
- Compatibilidade S3: "path-style addressing only" e "SigV4 only". `GetObject` aceita `Range`; `PutObject` aceita `Content-Type` e `Content-Disposition`. Os buckets criados pela CLI ou por `neon.ts` vêm com uma regra CORS que libera todas as origens; os criados por `CreateBucket` vêm sem regra e precisam de `PutBucketCors`. Fonte: <https://neon.com/docs/storage/s3-compatibility> (2026-11-30).
- URLs pré-assinadas de GET e PUT valem "for up to 7 days". Upload em uma requisição vai até 5 GiB. Fonte: <https://neon.com/docs/storage/objects> (2026-12-07).
- A documentação não cita .NET. Em tese, `AWSSDK.S3` funciona com `ServiceURL` do endpoint, `ForcePathStyle = true` e SigV4, mas **isso não foi testado**.

**`bytea` no Postgres (Neon)**
- O limite de um campo é 1 GB. Fonte: <https://www.postgresql.org/docs/current/limits.html> (PostgreSQL 19).
- O problema é a cota: 1 GB por branch no Neon Free, dividido com trechos, vetores e índices. Ao atingir o limite, as escritas falham. Fonte: <https://neon.com/docs/introduction/plans>.
- O PDF teria de ser servido pela API (`GET /documents/{id}/file`), o que gasta os 5 GB de banda do Render além dos 5 GB de transferência do Neon.

**Disco do host (Render free)**
- "Free web services have an ephemeral filesystem". "Paid services can preserve local filesystem changes by attaching a persistent disk, but Free web services cannot." O serviço adormece após 15 min sem tráfego. Fonte: <https://render.com/docs/free>.
- A banda de saída inclusa no workspace Hobby é de 5 GB/mês. Sem meio de pagamento, o Render suspende os serviços Free quando ela acaba. Fontes: <https://render.com/pricing> e <https://render.com/docs/free>.
- **Conclusão: descartado.** Os PDFs se perderiam a cada deploy ou ao adormecer.

### URL assinada ou PDF servido pela API?

- **URL pré-assinada (recomendado com Neon Object Storage ou B2):** a API gera uma URL de GET de curta duração (por exemplo, 1 h) e o navegador baixa direto do storage. Isso não gasta a banda do Render nem acorda a API além da chamada que gera a URL. O bucket precisa de CORS para a origem do front, porque o PDF.js baixa o arquivo via `fetch`.
- **Servido pela API:** é necessário no caso de `bytea`. É simples, mas o PDF passa pelo Render: soma banda, e o cold start de cerca de 1 min atrasa a abertura.

## 2. Abrir o PDF na página citada a partir do Blazor WASM

### Fragmento `#page=N` (visualizador nativo)

- O RFC 8118 define `#page=<n>`, `#nameddest=` e `#search=` para `application/pdf`, mas em linguagem descritiva ("may be used"): o suporte não é obrigatório. Fonte: <https://www.rfc-editor.org/rfc/rfc8118.html>, seção 3.
- `navigator.pdfViewerEnabled` indica se o navegador exibe PDF inline. Quando é falso, "the PDF is downloaded and may then be handled by some external application". Fonte: <https://developer.mozilla.org/en-US/docs/Web/API/Navigator/pdfViewerEnabled> (2024-07-26).
- **Chrome Android:** hoje abre PDF de um site no próprio navegador, exige Android 12+ e, em aba anônima, oferece download em vez de abrir. A página do Google não fala de `#page=` nem de iframe. Fonte: <https://support.google.com/chrome/answer/16215622>. **O suporte a `#page` no Android não foi confirmado.**
- **Safari/WebKit:** um commit de fevereiro de 2024 do novo "Unified PDF" passou a aceitar `#page=` (bug 269180). Um comentário no bug 177582 diz que funcionava no macOS mas não no iOS/iPadOS. Fontes: <https://bugs.webkit.org/show_bug.cgi?id=177582> e <https://lists.webkit.org/pipermail/webkit-changes/2024-February/297526.html>. **O comportamento atual no iOS não foi confirmado.**
- Chrome, Edge e Firefox de desktop seguem `#page=N`; o visualizador do Firefox é o próprio PDF.js (ver abaixo).

### PDF.js embutido (recomendado)

- Versão atual: `v6.5.438` (2026-11-01), segundo a API de releases do GitHub `mozilla/pdf.js`.
- O visualizador pronto aceita no hash `page`, `zoom`, `nameddest`, `pagemode` e também `search` com `phrase=true`, que permite destacar o texto do trecho citado. Fontes: <https://github.com/mozilla/pdf.js/wiki/Viewer-options> e o código `web/pdf_link_service.js`, commit `26341dc`: <https://github.com/mozilla/pdf.js/blob/26341dcdbd048398a517a66cc2c716ec16b1df9f/web/pdf_link_service.js#L365-L380>.
- **Cuidado com a origem:** o visualizador pronto (`web/viewer.html?file=...`) recusa arquivos de outra origem com "file origin does not match viewer's", por causa de `validateFileURL` em `web/app.js`. A wiki também avisa: "must be on the same server". Como o PDF fica no storage ou na API, e o front no Cloudflare Pages, o `?file=` com URL de outro domínio **não funciona** sem alterar o visualizador. Há duas saídas:
  1. usar a biblioteca `pdfjs-dist` (`getDocument({ url })`) com um visualizador mínimo próprio via JS interop, o que exige CORS no storage ou na API;
  2. baixar os bytes no Blazor ou em JS e abrir com `getDocument({ data })`.
- Por renderizar em canvas dentro da própria página, o PDF.js não depende do visualizador nativo e se comporta igual no celular: o modal abre já na página citada, com o trecho destacado por `search`.

### Recomendação de abertura

1. Na citação, abrir um modal com PDF.js (`pdfjs-dist` servido no `wwwroot` do Blazor) carregando a URL pré-assinada e indo para `page = N`, com a busca do texto do trecho.
2. Oferecer também um link "abrir em nova aba" com `URL#page=N`, aceitando que no iOS ou no Android ele pode abrir na página 1 ou baixar o arquivo.

## Incertezas em aberto

- O status do Neon Object Storage (GA, beta ou preview) não aparece na documentação; é um recurso novo. Também falta testar o `AWSSDK.S3` contra ele (path-style, checksums e `DisablePayloadSigning`, como no R2).
- Não está confirmado se o B2 sem cartão tem caps diários padrão. Materiais antigos citam 1 GB/dia de download grátis, e a página de preços atual não.
- O suporte a `#page=N` no Chrome Android (visualizador nativo novo) e no Safari iOS atual não foi confirmado.
- A página de preços do Supabase não diz se o plano Free exige cartão; isso não foi verificado porque a opção já é fraca pelos outros motivos.
