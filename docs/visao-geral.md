# ConsultaDoc — Objetivos e tecnologias

> Documento de partida do planejamento. Decisões tomadas depois prevalecem sobre ele: veja o mapa `wayfinder:map` nas issues e o `GLOSSARY.md`.

## Visão geral

O **ConsultaDoc** é uma base de conhecimento pessoal: o usuário envia arquivos PDF e faz perguntas sobre eles em linguagem natural. O sistema é construído com **RAG (Retrieval-Augmented Generation)** em **C#/.NET** e tem **custo zero** de operação.

O sistema encontra os trechos relevantes em todos os documentos, numa coleção ou num documento escolhido, e responde só com base neles. Cada resposta indica o documento, a página e o trecho de onde a informação saiu. Funciona com qualquer PDF com texto: manuais, contratos, regulamentos, apostilas, artigos e editais.

O problema resolvido é comum: informações importantes ficam espalhadas em PDFs longos. O Ctrl+F só acha a palavra exata e não junta informações de páginas diferentes, e uma IA comum pode inventar respostas. A busca por significado, com citação da fonte, encontra a resposta em segundos e permite conferi-la.

## Objetivos

### Objetivo geral

Desenvolver uma aplicação web que funcione como base de conhecimento a partir de PDFs e responda perguntas sobre eles de forma confiável, com citação da fonte, usando apenas serviços gratuitos.

### Objetivos específicos

1. Permitir o envio de documentos PDF e extrair o texto de cada página.
2. Organizar os documentos em coleções por assunto.
3. Dividir o texto em trechos (chunks) e gerar um embedding (vetor) para cada um.
4. Armazenar os trechos e vetores num banco PostgreSQL com a extensão pgvector.
5. Fazer busca híbrida: por significado (similaridade de cosseno) e por palavra-chave (full-text search do PostgreSQL).
6. Permitir perguntas sobre todos os documentos, sobre uma coleção ou sobre um documento específico.
7. Gerar a resposta com um LLM usando somente os trechos encontrados como contexto.
8. Exibir junto com cada resposta as citações: documento, página e trecho original.
9. Responder "a informação não consta nos documentos" quando nenhum trecho for relevante, em vez de inventar.
10. Processar documentos em segundo plano, sem travar a requisição do usuário.
11. Trocar de provedor de IA apenas por configuração, com fallback automático quando a cota gratuita acabar.
12. Publicar uma demonstração online, protegida por limite de uso.

### Objetivos de portfólio

- Demonstrar domínio de IA aplicada (RAG, embeddings, busca vetorial e híbrida, engenharia de prompt) num tema atual.
- Mostrar arquitetura em camadas e código desacoplado em .NET moderno.
- Comprovar qualidade com testes unitários e de integração com banco real.
- Exibir observabilidade: tokens, latência e trechos usados em cada resposta.
- Entregar um produto genérico e reaproveitável, útil para qualquer tipo de documento.

## Escopo

A primeira versão cobre o ciclo completo de alimentar a base com PDFs, organizá-los e fazer perguntas sobre eles, para um único usuário e sem cadastro.

### Funcionalidades incluídas

- Upload de PDF com limite de tamanho e de páginas, protegido por chave de administrador na demo pública.
- Status do documento: Processando, Pronto ou Erro.
- Lista dos documentos enviados, com opção de excluir.
- Coleções para agrupar documentos por assunto.
- Perguntas sobre todos os documentos, sobre uma coleção ou sobre um documento escolhido.
- Busca híbrida, que combina significado e palavra-chave.
- Resposta com citações clicáveis que mostram documento, página e trecho.
- Resposta "não consta nos documentos" quando a busca não encontra trechos relevantes.
- Limite de perguntas por IP na demonstração pública.
- Documentos de exemplo já carregados, para que visitantes façam perguntas sem enviar arquivos.

### Fora do escopo nesta versão

- Login e várias contas de usuário.
- PDFs escaneados (imagem), que exigiriam OCR.
- Outros formatos, como Word, planilhas e páginas web.
- Histórico de conversas salvo entre sessões.
- Aplicativo mobile.

## Tecnologias

Todo o projeto usa C#/.NET e ferramentas gratuitas ou com plano gratuito, sem cartão de crédito.

| Etapa | Tecnologia | Por que foi escolhida |
| --- | --- | --- |
| Plataforma | .NET 10 (LTS) | Versão com suporte longo |
| API | ASP.NET Core Minimal API | Enxuta, com rate limiting nativo |
| Interface | Blazor WebAssembly | Front-end em C#, publicado como site estático |
| Abstração de IA | Microsoft.Extensions.AI (IChatClient, IEmbeddingGenerator) | Padrão oficial do .NET, independente de provedor |
| Cliente de IA | Microsoft.Extensions.AI.OpenAI | Gemini e Groq aceitam o formato da API da OpenAI |
| LLM principal | Google Gemini API (plano gratuito) | Cota gratuita e contexto grande |
| LLM reserva | Groq (plano gratuito) | Fallback rápido quando a cota do Gemini acaba |
| Embeddings | Modelo de embedding do Gemini | Mesma chave de API do LLM |
| Extração de PDF | UglyToad.PdfPig | Open source (Apache 2.0), extrai texto por página |
| Divisão em trechos | Implementação própria | Tamanho fixo com sobreposição, guardando documento e página |
| Banco de dados | PostgreSQL + pgvector | Guarda texto e vetores no mesmo banco |
| Busca por significado | pgvector (similaridade de cosseno) | Encontra trechos com o mesmo sentido da pergunta |
| Busca por palavra-chave | Full-text search do PostgreSQL (tsvector) | Encontra termos exatos, como siglas, códigos e números de artigo |
| Acesso a dados | EF Core + Npgsql + Pgvector.EntityFrameworkCore | Busca vetorial escrita em LINQ |
| Processamento assíncrono | BackgroundService + Channel | Ingestão sem travar a requisição |
| Proteção do upload | Chave de administrador no cabeçalho da requisição | Só o dono alimenta a base da demo pública |
| Testes | xUnit + Testcontainers (imagem pgvector) | Testes de integração com banco real |
| Observabilidade | OpenTelemetry + Langfuse | Registra tokens, latência e trechos usados |
| Ambiente local | .NET Aspire (opcional) | Sobe API, banco e front com um comando |
| Hospedagem do banco | Neon (plano gratuito) | Postgres com pgvector, sem pausa por inatividade |
| Hospedagem da API | Render (plano gratuito, via Docker) | Suporta .NET por container |
| Hospedagem do front | Cloudflare Pages ou Azure Static Web Apps | Gratuitos para sites estáticos |
| Segredos | User Secrets (local) e variáveis de ambiente (produção) | Chaves de API fora do repositório |
| Versionamento | Git + GitHub | Código público para o portfólio |

## Arquitetura e fluxo

O sistema tem dois fluxos que se encontram no banco: a **ingestão** grava os trechos uma vez por PDF, e cada **pergunta** busca nesses trechos antes de chamar o LLM.

```
INGESTÃO (uma vez por PDF)                    PERGUNTA (a cada consulta)

Upload do PDF (Blazor → POST /documents)      Pergunta do usuário (Blazor → POST /ask)
        ▼                                             ▼
Extração do texto (PdfPig, por página)        Embedding da pergunta (mesmo modelo)
        ▼                                             ▼
Divisão em trechos (tamanho fixo +            Busca híbrida (significado + palavra-chave)
sobreposição)                    ──▶ PostgreSQL + pgvector (Neon) ──▶
        ▼                                             ▼
Geração de embeddings (Gemini,                Geração da resposta (Gemini, fallback Groq)
BackgroundService)                                    ▼
                                              Resposta com citações (documento, página, trecho)
```

A solução é dividida em camadas, com projetos separados de testes:

```
ConsultaDoc.sln
├── src/
│   ├── ConsultaDoc.Api            → endpoints, rate limiting e proteção do upload
│   ├── ConsultaDoc.Application    → casos de uso: Ingerir e Perguntar
│   ├── ConsultaDoc.Domain         → Document, Collection, Chunk, Answer, Citation
│   ├── ConsultaDoc.Infrastructure → EF Core + pgvector, full-text search, PdfPig, clientes de IA
│   └── ConsultaDoc.Web            → Blazor WebAssembly
└── tests/
    ├── ConsultaDoc.UnitTests
    └── ConsultaDoc.IntegrationTests
```

## Restrições de custo zero

- **Cotas:** os planos gratuitos limitam requisições por minuto e por dia, e essas regras mudam. As cotas atuais são conferidas na página de cada serviço antes da implementação.
- **Chaves de API:** nunca ficam no front-end nem no repositório. Toda chamada ao LLM passa pela API.
- **Proteção da demo:** o upload exige a chave de administrador, as perguntas têm rate limiting por IP e o PDF tem limite de tamanho, para que visitantes não esgotem a cota.
- **Privacidade:** no plano gratuito do Gemini, o Google pode usar os dados enviados para melhorar seus produtos. A demo usa apenas documentos públicos de exemplo, nada pessoal ou sigiloso.
- **Hospedagem que dorme:** a API no Render hiberna sem uso, e a primeira requisição demora. A interface mostra um aviso de "acordando o servidor".
- **Troca de provedor:** a camada de IA é configurável, para trocar de serviço sem reescrever código se um plano gratuito mudar.

## Critérios de sucesso

- [ ] Um PDF é enviado, processado e fica com status Pronto.
- [ ] Perguntas recebem respostas corretas, com documento, página e trecho citados.
- [ ] Uma pergunta sobre todos os documentos combina trechos de arquivos diferentes na resposta.
- [ ] Termos exatos, como siglas e números de artigo, são encontrados pela busca híbrida.
- [ ] Perguntas sem resposta nos documentos recebem "não consta nos documentos".
- [ ] Trocar Gemini por Groq exige apenas mudar a configuração.
- [ ] Os testes unitários e de integração passam no GitHub Actions.
- [ ] A demo está online, com rate limiting, upload protegido e documentos de exemplo carregados.
- [ ] O README traz descrição, arquitetura, como rodar localmente, GIF de demonstração e link da demo.
- [ ] O custo mensal de operação é R$ 0.
