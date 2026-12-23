# PDFs de .NET e IA da demo

Pesquisa da issue [#19](https://github.com/Alyssonln/ConsultaDoc/issues/19), com os critérios decididos em [#15](https://github.com/Alyssonln/ConsultaDoc/issues/15) e os limites de upload de [#13](https://github.com/Alyssonln/ConsultaDoc/issues/13) (até 20 MB e 300 páginas por PDF).

Verificado em **23/12/2026**. Cada PDF foi baixado para uma pasta temporária fora do repositório, só para medir. As páginas foram contadas com `pdftotext` (Poppler), uma quebra de página por página. Nenhum PDF foi versionado.

## Resumo

Nenhum PDF oficial de .NET cumpre **todos** os critérios ao mesmo tempo:

- O único PDF oficial que cobre `Microsoft.Extensions.AI` e `IChatClient` é a exportação do Microsoft Learn da seção **AI for .NET developers**. A licença é limpa (CC BY 4.0), mas ele tem **356 páginas**, acima do limite de 300.
- Os e-books de arquitetura .NET (ASP.NET Core, Blazor, nuvem) têm até 193 páginas, mas o próprio PDF diz **"All rights reserved"**, em conflito com a licença CC BY 4.0 do repositório `dotnet/docs`, onde está o texto-fonte.
- Os artigos do arXiv marcados CC BY 4.0 cumprem tudo.

Por isso a lista recomendada depende de **duas decisões do Administrador** (ver [Decisões em aberto](#decisões-em-aberto)).

## Lista recomendada

| # | Título | Coleção | URL do PDF | Licença (prova) | Páginas | Tamanho | Idioma |
|---|---|---|---|---|---|---|---|
| 1 | AI for .NET developers (exportação do Microsoft Learn) | .NET | <https://learn.microsoft.com/pdf?url=https%3A%2F%2Flearn.microsoft.com%2Fen-us%2Fdotnet%2Fai%2Ftoc.json> | CC BY 4.0 ([LICENSE do `dotnet/docs`](https://github.com/dotnet/docs/blob/main/LICENSE); fonte em [`docs/ai`](https://github.com/dotnet/docs/tree/main/docs/ai)) | **356** ⚠ | 16,4 MiB | Inglês |
| 2 | Architecting Modern Web Applications with ASP.NET Core and Azure (v8.0) | .NET | <https://github.com/dotnet-architecture/eBooks/raw/main/current/architecting-modern-web-apps-azure/Architecting-Modern-Web-Applications-with-ASP.NET-Core-and-Azure.pdf> | ⚠ Conflito: texto-fonte em [`docs/architecture/modern-web-apps-azure`](https://github.com/dotnet/docs/tree/main/docs/architecture/modern-web-apps-azure) sob a [CC BY 4.0 do repositório](https://github.com/dotnet/docs/blob/main/LICENSE), mas o PDF e a página [`index.md`](https://github.com/dotnet/docs/blob/main/docs/architecture/modern-web-apps-azure/index.md) dizem "All rights reserved" | 118 | 3,0 MiB | Inglês |
| 3 | Searching for Best Practices in Retrieval-Augmented Generation (Wang et al., v1) | IA aplicada | <https://arxiv.org/pdf/2407.01219v1> | CC BY 4.0 ([página do arXiv](https://arxiv.org/abs/2407.01219v1)) | 22 | 0,9 MiB | Inglês |
| 4 | Retrieval-Augmented Generation for Natural Language Processing: A Survey (Wu et al., v4) | IA aplicada | <https://arxiv.org/pdf/2407.13193v4> | CC BY 4.0 ([página do arXiv](https://arxiv.org/abs/2407.13193v4)) | 67 | 1,4 MiB | Inglês |
| 5 | Large Language Models: A Survey (Minaee et al., v4) | IA aplicada | <https://arxiv.org/pdf/2402.06196v4> | CC BY 4.0 ([página do arXiv](https://arxiv.org/abs/2402.06196v4)) | 44 | 4,4 MiB | Inglês |

**Total:** 5 documentos, **607 páginas** (cerca de 600), 26 MiB. Todos são PDFs com texto (de 79 mil a 480 mil caracteres extraídos), nenhum escaneado.

Observações:

- **URLs do arXiv com versão fixa** (`v1`, `v4`): no arXiv a licença vale por versão; fixar a versão garante que o PDF baixado é o que tem a licença conferida.
- **O PDF do Learn é gerado na hora** a partir da documentação atual. O número de páginas muda com o tempo; o valor acima é de 23/12/2026. Existe também a versão em português (`pt-br` no lugar de `en-us`), com **370 páginas** e 16,2 MiB; é tradução automática da Microsoft e também passa do limite.
- **Atribuição no README** (exigida pela CC BY): título, autores, licença e link da fonte de cada documento. Para os itens 1 e 2, "Microsoft Corporation e colaboradores do `dotnet/docs`".

### O que cada documento cobre

- **1. AI for .NET developers:** `Microsoft.Extensions.AI`, `IChatClient` (133 ocorrências), `IEmbeddingGenerator`, bibliotecas de dados vetoriais e de ingestão (`Microsoft.Extensions.DataIngestion`), artigo conceitual de RAG, quickstart "Build a .NET AI vector search app", embeddings, tokens, chamada de funções, MCP, Semantic Kernel, Agent Framework. Cita `pgvector`, PostgreSQL e HNSW.
- **2. ASP.NET Core and Azure:** ASP.NET Core, Razor Pages, Blazor WebAssembly, EF Core (52 ocorrências, `DbContext`), padrão Repository e Specification, testes, Docker, Azure, SignalR.
- **3. Best Practices in RAG:** experimentos com tamanho de trecho (175 e 512 tokens, sobreposição de 20), modelos de embedding, bancos vetoriais (Milvus), busca híbrida (BM25 + densa), HyDE, reescrita e decomposição de consulta, reranking (monoT5, monoBERT, RankLLaMA). Recomenda **busca híbrida com HyDE** como padrão.
- **4. RAG for NLP: A Survey:** visão geral de RAG (recuperador, fusão, geração, treinamento), índices ANN com **HNSW** e IVF-PQ explicados, métricas de similaridade, desafios de escala.
- **5. LLMs: A Survey:** famílias de LLM (GPT, LLaMA, PaLM, Gemini), arquitetura transformer, treinamento, alinhamento, prompting, RAG e uso de ferramentas, avaliação.

### Como o conjunto atende aos critérios

- **Perguntas que cruzam as coleções:** o item 1 mostra o "como" em .NET (`IEmbeddingGenerator`, armazenamento vetorial, ingestão), e os itens 3 e 4 trazem o "porquê" e as boas práticas de RAG.
- **Siglas e termos exatos:** RAG (1, 3, 4, 5), HNSW (1, 4), EF Core e `DbContext` (2), `IChatClient` e `IEmbeddingGenerator` (1), BM25 e HyDE (3), LLM (todos).
- **Perguntas sem resposta:** conferido por busca de texto nos cinco PDFs (ver abaixo).

## Perguntas sugeridas (tela inicial)

1. **Como implementar RAG em .NET?** Cruza as coleções: item 1 (artigo de RAG, quickstart de busca vetorial, `IEmbeddingGenerator`) com os itens 3 e 4.
2. **O que é a interface IChatClient e para que ela serve?** Termo exato, item 1.
3. **O que é HNSW e por que ele é usado na busca vetorial?** Sigla, itens 4 e 1.
4. **Como o EF Core é usado com o padrão Repository em uma aplicação ASP.NET Core?** Termo exato, item 2.

Reserva, se alguma acima for trocada: *"Qual estratégia de busca é recomendada para RAG: busca híbrida, HyDE ou reescrita de consulta?"* (item 3).

## Perguntas de "não consta"

Escolhidas para parecer do tema, de modo que a busca encontre trechos vizinhos, mas sem a resposta. Contagem de ocorrências nos cinco PDFs:

1. **Como criar um índice IVFFlat no pgvector?** `pgvector` aparece 3 vezes (item 1), `IVFFlat` nenhuma.
2. **O que a LGPD exige para guardar dados pessoais em uma aplicação ASP.NET Core?** `LGPD` e `GDPR`: nenhuma ocorrência.
3. **Como migrar um sistema COBOL para .NET?** `COBOL`: nenhuma ocorrência.

## Decisões em aberto

1. **Item 1 passa do limite de 300 páginas (356).** O upload seria recusado pela regra de [#13](https://github.com/Alyssonln/ConsultaDoc/issues/13). Opções:
   - subir o limite para **400 páginas** (o PDF tem 16,4 MiB, abaixo dos 20 MB; pela conta de #13, cerca de 830 trechos e 42 requisições de embedding, perto de 11 minutos de ingestão);
   - ou ficar sem um documento oficial de `IChatClient`/`Microsoft.Extensions.AI`, e a coleção .NET perde a ponte com a coleção de IA. Não existe PDF oficial menor: o Learn só exporta o TOC inteiro (um artigo isolado retorna erro 400) e não há e-book da Microsoft sobre IA em .NET.
2. **Item 2 tem licença conflitante.** O texto-fonte está no `dotnet/docs`, cujo `LICENSE` é CC BY 4.0, mas o próprio e-book traz *"All rights reserved. No part of the contents of this book may be reproduced..."*. O repositório que hospeda o PDF (`dotnet-architecture/eBooks`) não tem licença. Como a demo **guarda e serve o PDF original**, a leitura conservadora é que o PDF não pode ser redistribuído. Opções:
   - aceitar o risco, com base no `LICENSE` do repositório-fonte, e atribuir no README;
   - ou tirar o item 2. O conjunto fica com 4 documentos e 489 páginas. EF Core continua aparecendo no item 1 só de passagem (2 ocorrências), então a pergunta sugerida 4 deve ser trocada pela reserva.

O mesmo conflito vale para todos os e-books de arquitetura .NET (Blazor, Cloud Native, Microservices).

## Candidatos descartados

| Candidato | Motivo |
|---|---|
| Blazor for ASP.NET Web Forms Developers (e-book, 100 p., 1,0 MiB) | Mesmo conflito de licença do item 2 ("All rights reserved"); e somado ao conjunto passaria de 600 páginas. O item 2 já cobre Blazor e EF Core. |
| Architecting Cloud-Native .NET Apps for Azure (e-book, 193 p., 6,8 MiB) | Mesmo conflito de licença; foco em Kubernetes e Azure, pouco útil para as perguntas da demo. |
| .NET Microservices: Architecture for Containerized .NET Applications (e-book) | Mesmo conflito de licença; foco em microsserviços (não medido). |
| AI for .NET developers em português (Learn `pt-br`, 370 p.) | Passa de 300 páginas; tradução automática. |
| Outras exportações do Learn: Agent Framework (1.079 p.), Semantic Kernel (758 p.), EF (2.836 p.), .NET + Azure (316 p.), ML.NET (489 p.) | Todas passam de 300 páginas. EF Core e ASP.NET Core não têm exportação de PDF (erro 404/400). |
| Retrieval-Augmented Generation for Large Language Models: A Survey (Gao et al., 2312.10997) | arXiv com licença não exclusiva (não é CC BY). |
| Retrieval-Augmented Generation for Knowledge-Intensive NLP Tasks (Lewis et al., 2005.11401) | Licença não exclusiva do arXiv. |
| Efficient and robust ANN search using HNSW graphs (Malkov e Yashunin, 1603.09320) | Licença não exclusiva do arXiv. HNSW fica coberto pelo item 4. |
| Attention Is All You Need (1706.03762) | Licença não exclusiva do arXiv. |
| Sentence-BERT (1908.10084) | CC BY-SA 4.0, não CC BY (o compartilhamento pela mesma licença não está entre as aceitas). |
| A Comprehensive Survey of RAG (2410.12837) | CC BY-NC-ND 4.0. |
| FlashRAG (2405.13576) e LightRAG (2410.05779) | CC BY-NC-SA 4.0. |
| Survey of Vector Database Management Systems (2310.14021), When LLMs Meet Vector Databases (2402.01763), Foundations of Vector Retrieval (2401.09350), A Survey of LLMs (2303.18223), outros surveys de RAG (2405.06211, 2404.10981, 2402.19473, 2409.14924, 2501.09136), DPR (2004.04906), Lost in the Middle (2307.03172), HyDE (2212.10496) | Licença não exclusiva do arXiv. |
| Seven Failure Points When Engineering a RAG System (2401.05856, CC BY, 6 p.) | Válido, mas curto; o item 3 cobre o mesmo assunto com mais profundidade. Bom substituto se o item 2 sair. |
| Self-RAG (2310.11511, CC BY, 30 p.) | Válido, mas focado em um método específico de treinamento. |
| Text Embeddings by Weakly-Supervised Contrastive Pre-training, E5 (2212.03533, CC BY, 17 p.) e Text and Code Embeddings by Contrastive Pre-Training (2201.10005, CC BY, 13 p.) | Válidos, mas técnicos demais para a demo; embeddings já aparecem nos itens 1, 3 e 4. |
| A Comprehensive Overview of Large Language Models (2307.06435, CC BY, 47 p.) | Válido, mas redundante com o item 5. |
| Graph RAG (2404.16130, CC BY) e Survey of Graph RAG (2501.13958, CC BY) | Válidos, mas sobre uma variante (grafos) fora do foco da demo. |

## Fontes

- Licença do `dotnet/docs`: <https://github.com/dotnet/docs/blob/main/LICENSE> (CC BY 4.0) e <https://github.com/dotnet/docs/blob/main/LICENSE-CODE> (MIT, para o código).
- Páginas-fonte dos e-books, com o aviso "All rights reserved" e os links de download: `docs/architecture/*/index.md` no `dotnet/docs`.
- Páginas de download que apontam para os PDFs no `dotnet-architecture/eBooks`: <https://dotnet.microsoft.com/en-us/download/e-book/aspnet/pdf>, <https://dotnet.microsoft.com/en-us/download/e-book/blazor-for-web-forms-devs/pdf>, <https://dotnet.microsoft.com/en-us/download/e-book/cloud-native-azure/pdf>.
- Repositório dos PDFs (sem arquivo de licença): <https://github.com/dotnet-architecture/eBooks>.
- Sumário da seção de IA do Learn: <https://learn.microsoft.com/en-us/dotnet/ai/toc.json>.
- Licença de cada artigo: a página `arxiv.org/abs/<id>` (link "License" no lado direito).
