# Pesquisa: hospedagem gratuita sem cartão (Neon, Render, front estático)

Issue: #3. Fontes consultadas em 2026-12-23, nas páginas oficiais de cada serviço. Os números mudam; confira de novo antes do deploy.

## Resumo

- **Neon serve, com uma correção:** continua gratuito e sem cartão, tem pgvector 0.8.7, mas **suspende o compute após 5 minutos sem uso** (não dá para desligar no plano Free). A `docs/visao-geral.md` diz "sem pausa por inatividade", o que está errado. O despertar leva "algumas centenas de milissegundos", então o impacto é pequeno.
- **Render serve, com ressalvas:** web service Free aceita Docker, tem **512 MB de RAM e 0,1 CPU**, dorme após **15 minutos** sem tráfego de entrada e leva **cerca de 1 minuto** para acordar. O disco é efêmero e o serviço pode reiniciar a qualquer momento: a fila em memória (`Channel`) e qualquer arquivo em disco se perdem. Risco: o Render às vezes pede cartão "para verificação antifraude" em contas específicas.
- **Front: Cloudflare Pages.** Gratuito, sem cartão, requisições estáticas ilimitadas. O **Azure Static Web Apps quebra o custo zero sem cartão**: exige uma assinatura Azure, e a conta gratuita do Azure pede cartão de crédito ou débito (exceção: Azure for Students, que exige e-mail acadêmico).
- **Alternativa ao Render sem cartão:** Railway Free (US$ 5 de uso por mês, 0,5 GB de RAM, 1 vCPU, sem cartão). Hugging Face Spaces, Koyeb e Northflank deixaram de ser opção (pago ou exigem cartão).

## Neon (PostgreSQL + pgvector)

| Item | Plano Free | Fonte |
| --- | --- | --- |
| Preço e cartão | US$ 0/mês, permanente, "no credit card required" | [neon.com/pricing](https://neon.com/pricing) |
| pgvector | 0.8.7 em todas as versões listadas (Postgres 14 a 19); `CREATE EXTENSION vector;` | [neon.com/docs/extensions/pg-extensions](https://neon.com/docs/extensions/pg-extensions) |
| Armazenamento | 1 GB por projeto; 20 GB somando todos os projetos | [neon.com/docs/introduction/plans](https://neon.com/docs/introduction/plans) |
| Compute | 100 CU-horas por projeto por mês; autoscaling até 2 CU (8 GB de RAM) | [neon.com/pricing](https://neon.com/pricing) |
| Tráfego de saída | 5 GB por projeto por mês | [neon.com/pricing](https://neon.com/pricing) |
| Projetos / branches | até 100 projetos; 10 branches por projeto | [neon.com/pricing](https://neon.com/pricing) |
| Suspensão por inatividade | após 5 minutos; fixo no Free, não pode ser desligado | [neon.com/docs/introduction/scale-to-zero](https://neon.com/docs/introduction/scale-to-zero) |
| Tempo para acordar | "within a few hundred milliseconds" | [neon.com/docs/introduction/scale-to-zero](https://neon.com/docs/introduction/scale-to-zero) |
| Conexões | 0,25 CU: `max_connections` = 112 (cerca de 105 utilizáveis); 2 CU: 901. Pooler PgBouncer aceita até 10.000 clientes | [neon.com/docs/connect/connection-pooling](https://neon.com/docs/connect/connection-pooling) |

**O que acontece ao estourar limites** ([plans](https://neon.com/docs/introduction/plans)):

- Armazenamento: inserts, updates e criação de índice falham; deletes e `DROP` continuam funcionando. Nada é apagado.
- CU-horas: o compute do projeto é suspenso até o próximo ciclo; conexões falham com SQLSTATE `53000`.
- Tráfego de saída: o compute é suspenso até o próximo ciclo.

**Implicações para o ConsultaDoc:**

- **100 CU-horas** equivalem a 400 horas por mês em 0,25 CU, ou só 50 horas se o autoscaling subir até 2 CU. Com suspensão após 5 minutos, uma demo pouco usada cabe com folga. Limitar o autoscaling máximo a um valor baixo protege a cota.
- **1 GB por projeto é o limite que mais aperta.** Ele inclui trechos, vetores, índices de vetor e de texto e, se o PDF original for guardado no banco, os próprios PDFs. Um vetor `float4` ocupa cerca de 4 bytes por dimensão (768 dimensões ≈ 3 KB; 3.072 dimensões ≈ 12 KB por trecho, antes do índice). A escolha da dimensão do embedding e de onde guardar o PDF original pesa aqui.
- **Pooler em modo transação:** `SET` de sessão, `LISTEN/NOTIFY`, `PREPARE` em SQL e advisory locks de sessão não funcionam pela URL com pooler. Prepared statements no nível do protocolo (Npgsql) funcionam, até 1.000 por conexão. Migrações do EF Core devem usar a conexão direta.

## Render (API .NET em Docker)

| Item | Web service Free | Fonte |
| --- | --- | --- |
| Cartão | Não exigido pelo plano; o Render diz "No credit card is required" (artigo de 23/04/2026). Ver risco abaixo | [render.com/articles/platforms-with-a-real-free-tier-for-developers-in-2026](https://render.com/articles/platforms-with-a-real-free-tier-for-developers-in-2026) |
| Docker | Docker está entre os runtimes aceitos no plano Free | mesmo artigo; [render.com/docs/docker](https://render.com/docs/docker) |
| Memória e CPU | 512 MB de RAM, 0,1 CPU | [render.com/docs/free](https://render.com/docs/free), [render.com/pricing](https://render.com/pricing) |
| Hibernação | após 15 minutos sem tráfego de entrada (HTTP ou mensagens WebSocket) | [render.com/docs/free](https://render.com/docs/free) |
| Tempo para acordar | "about one minute" | [render.com/docs/free](https://render.com/docs/free) |
| Horas por mês | 750 horas de instância Free por workspace; sem acúmulo; serviço dormindo não consome. Ao esgotar, os serviços Free ficam suspensos até o mês seguinte | [render.com/docs/free](https://render.com/docs/free) |
| Disco | efêmero: alterações se perdem em redeploy, reinício ou hibernação; sem disco persistente no Free | [render.com/docs/free](https://render.com/docs/free) |
| Reinício | "Render may restart a Free web service at any time" | [render.com/docs/free](https://render.com/docs/free) |
| Banda de saída | 5 GB por mês no workspace Hobby; sem forma de pagamento cadastrada, o excedente suspende os serviços até o mês seguinte | [render.com/docs/outbound-bandwidth](https://render.com/docs/outbound-bandwidth), [render.com/pricing](https://render.com/pricing) |
| Build | 500 minutos de pipeline por mês | [render.com/pricing](https://render.com/pricing) |
| Domínio | subdomínio `onrender.com`; 2 domínios próprios no Hobby | artigo de 2026 acima |
| Outras restrições | 1 instância só; sem shell; sem jobs avulsos; portas de saída 25, 465 e 587 bloqueadas; `/robots.txt` responde "disallow all" enquanto dorme | [render.com/docs/free](https://render.com/docs/free) |

**O .NET 10 cabe em 512 MB?** Sim, para uma API enxuta, mas sem folga para picos grandes. Pela documentação do GC ([learn.microsoft.com, configurações do GC](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/garbage-collector), atualizada em 09/02/2026):

- Em container com limite de memória, o GC trata o limite do container como a memória total e, por padrão, limita o heap a **75%** dele (≈ 384 MB em 512 MB).
- O DATAS (ajuste dinâmico do heap ao tamanho do app) é padrão desde o .NET 9 e reduz o consumo do Server GC.
- Ajustes disponíveis se faltar memória: `DOTNET_gcServer=0` (Workstation GC), `DOTNET_GCConserveMemory` (1 a 9) e `DOTNET_GCHeapHardLimitPercent`.
- Com 0,1 CPU, o arranque e a extração de PDFs grandes são lentos. Limitar tamanho e número de páginas do PDF (já previsto no escopo) é necessário também por causa disso.

**Disco efêmero e trabalho em memória:** sim, perde. Consequências:

- O PDF original não pode ficar no disco do container. Precisa ir para o banco (pesando no 1 GB do Neon) ou para outro armazenamento.
- A fila `BackgroundService + Channel` some num reinício ou hibernação. Documentos em "Processando" ficam presos. O status precisa estar no banco e a API deve retomar ou marcar como Erro os pendentes ao iniciar.
- A hibernação conta só tráfego de **entrada**. Uma ingestão longa sem requisições chegando pode ser interrompida após 15 minutos.

**Risco do cartão no Render:** o plano não exige cartão, mas há relatos no fórum da comunidade de pedido de cartão ao criar web service, com resposta do suporte de que isso pode ocorrer "para verificação" antifraude em algumas contas (fonte secundária: resultados de busca do fórum community.render.com; não foi possível abrir as páginas). Não há data oficial nem política pública sobre isso.

## Front estático: Cloudflare Pages × Azure Static Web Apps

| Item | Cloudflare Pages (Free) | Azure Static Web Apps (Free) |
| --- | --- | --- |
| Cartão | Não exigido (conta Cloudflare gratuita) | **Exige assinatura Azure.** A conta gratuita do Azure pede cartão de crédito ou débito não pré-pago para verificação de identidade ([azure-account](https://azure.microsoft.com/en-us/pricing/purchase-options/azure-account)). Exceção: Azure for Students, sem cartão, com e-mail acadêmico ([free-services](https://azure.microsoft.com/en-us/pricing/free-services)) |
| Banda / requisições | Requisições a arquivos estáticos "free and unlimited" ([pages/functions/pricing](https://developers.cloudflare.com/pages/functions/pricing/)) | 100 GB por mês; sem excedente no Free ([quotas](https://learn.microsoft.com/en-us/azure/static-web-apps/quotas)) |
| Tamanho | até 20.000 arquivos; 25 MiB por arquivo ([pages/platform/limits](https://developers.cloudflare.com/pages/platform/limits/)) | 250 MB por ambiente, 500 MB no total, 15.000 arquivos ([quotas](https://learn.microsoft.com/en-us/azure/static-web-apps/quotas)) |
| Builds | 500 por mês; 1 por vez | via GitHub Actions (cota do GitHub) |
| Domínio | `*.pages.dev`; até 100 domínios próprios por projeto | `*.azurestaticapps.net`; 2 domínios próprios por app ([plans](https://learn.microsoft.com/en-us/azure/static-web-apps/plans)) |
| Ambientes de preview | por branch | 3 por app |

**Conclusão:** Cloudflare Pages. O Azure Static Web Apps só é custo zero sem cartão para quem tem Azure for Students.

Observação: a Cloudflare publica um guia de migração de Pages para Workers com Static Assets e diz que Workers "has a broader set of features", mas não declara o Pages descontinuado ([migrate-from-pages](https://developers.cloudflare.com/workers/static-assets/migration-guides/migrate-from-pages/)). No Workers, requisições a assets estáticos também são "free and unlimited" ([billing-and-limitations](https://developers.cloudflare.com/workers/static-assets/billing-and-limitations/)). Qualquer um dos dois serve para o Blazor WebAssembly.

## Alternativas ao Render que rodam .NET em container

| Serviço | Situação em dezembro de 2026 | Fonte |
| --- | --- | --- |
| **Railway (Free)** | **Serve.** US$ 5 de uso por mês, sem cartão; por serviço: 0,5 GB de RAM, 1 vCPU, 1 GB de disco efêmero, imagem até 4 GB; dorme após 5 a 10 minutos sem tráfego de saída. RAM custa US$ 10/GB/mês, então 0,5 GB sempre ligado consumiria os US$ 5 inteiros: depende de dormir. Conta não verificada tem saída de rede restrita; verificação é via GitHub | [docs.railway.com/reference/pricing/free-trial](https://docs.railway.com/reference/pricing/free-trial), [plans](https://docs.railway.com/reference/pricing/plans) |
| Back4app Containers | Sem cartão, Docker, mas só 256 MB de RAM e 0,25 CPU: apertado para .NET | [back4app.com/pricing/container-as-a-service](https://www.back4app.com/pricing/container-as-a-service) |
| Hugging Face Spaces | **Não serve mais:** Spaces Docker exigem plano pago (PRO) para criar | [huggingface.co/docs/hub/spaces-overview](https://huggingface.co/docs/hub/spaces-overview) |
| Koyeb | **Não serve:** a página de preços não lista instância de compute gratuita, só Postgres | [koyeb.com/pricing](https://www.koyeb.com/pricing) |
| Northflank Sandbox | **Exige cartão** ("A valid payment method is required") | [northflank.com/pricing](https://northflank.com/pricing) |

## Incertezas em aberto

- **Neon:** a documentação não define o que conta como "atividade". Não está claro se conexões ociosas no pool do Npgsql impedem a suspensão (e consomem CU-horas). Testar na prática ou reduzir o tempo de vida de conexões ociosas.
- **Neon:** não há informação sobre exclusão de conta ou projeto inativo por longos períodos.
- **Render:** o pedido de cartão para "verificação" pode acontecer em algumas contas; só se sabe ao criar o serviço.
- **Render:** a documentação do Free não dá limites de tempo de build, tamanho de imagem ou memória de build para Docker.
- **Railway:** a página do Free não diz explicitamente se aceita deploy por Dockerfile; o consumo real dos US$ 5 depende de quanto o serviço fica acordado.
