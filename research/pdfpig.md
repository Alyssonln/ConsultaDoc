# Pesquisa: extração de texto com PdfPig e detecção de PDF sem texto

> Ticket: [#6](https://github.com/Alyssonln/ConsultaDoc/issues/6). Pesquisa feita em 2026-12-23 contra fontes primárias: repositório, wiki, issues e código do [UglyToad/PdfPig](https://github.com/UglyToad/PdfPig), e o pacote no [NuGet](https://www.nuget.org/packages/PdfPig/). Nenhum PDF da internet foi baixado ou executado; os números de tempo e memória vêm de um PDF sintético gerado pelo próprio PdfPig (veja a seção 5).

## Resumo para decisão

- O **PdfPig continua viável** para o ConsultaDoc: licença Apache-2.0, mantido ativamente (último push em 2026-12-23), versão estável **0.1.16** (2026-08-22) e builds noturnas `0.1.17-alpha-*`. O pacote traz alvos `net8.0`/`net9.0`, que rodam no .NET 10.
- **Não use `page.Text`**. O próprio README diz que a ordem do conteúdo interno "raramente" é a ordem de leitura. Use `ContentOrderTextExtractor` (rápido, segue a ordem do arquivo) ou o pipeline de layout `NearestNeighbourWordExtractor` + `DocstrumBoundingBoxes` + `UnsupervisedReadingOrderDetector` (lida com duas colunas, cerca de 3 vezes mais lento).
- **Não há hifenização, remoção de cabeçalho e rodapé automática na extração, nem extração de tabelas**. A hifenização e a normalização Unicode ficam por nossa conta. Para cabeçalhos e rodapés existe o `DecorationTextBlockClassifier`, que exige mais de duas páginas e foi lento no teste sintético.
- **Não existe API para detectar PDF escaneado** (issue [#738](https://github.com/UglyToad/PdfPig/issues/738) fechada sem API; sem OCR, [#623](https://github.com/UglyToad/PdfPig/issues/623)). A detecção é uma heurística nossa: letras por página, cobertura de imagens e proporção de caracteres "estranhos".
- **Senha**: `PdfDocument.Open` lança `PdfDocumentEncryptedException` quando há senha de usuário. PDFs só com senha de proprietário (restrição de cópia ou impressão) abrem normalmente, porque a senha vazia é sempre testada.
- **Memória e tempo**: 300 páginas em cerca de 4 s com `ContentOrderTextExtractor` e cerca de 13 s com o pipeline de layout, com pico de 61 a 72 MiB de working set no teste sintético. Cabe no limite de 512 MB, desde que o PDF seja aberto a partir de um `Stream` seekable (arquivo em disco), processado página a página, e com limite de tamanho e de páginas no upload.
- **Risco de segurança, não de stack**: a 0.1.16 tem falhas conhecidas com PDFs maliciosos: `StackOverflowException` incapturável em `PdfDocument.Open` ([#1526](https://github.com/UglyToad/PdfPig/issues/1526)) e "bombas" de descompressão sem limite ([#1435](https://github.com/UglyToad/PdfPig/issues/1435), aberta). Isso derruba o processo da API. Como só o **Administrador** envia PDFs, o risco é aceitável; ainda assim convém fixar a versão, limitar o tamanho do upload e considerar a build noturna que já corrige as recursões.

Nenhuma descoberta quebra a stack.

## 1. Estado do pacote

| Item | Valor | Fonte |
| --- | --- | --- |
| Pacote NuGet | `PdfPig` | [nuget.org/packages/PdfPig](https://www.nuget.org/packages/PdfPig/) |
| Última estável | 0.1.16, publicada em 2026-08-22 | [releases](https://github.com/UglyToad/PdfPig/releases/tag/v0.1.16) |
| Anteriores | 0.1.15 (2026-06-25), 0.1.14 (2026-03-22), 0.1.13 (2025-12-23) | [releases](https://github.com/UglyToad/PdfPig/releases) |
| Pré-lançamentos | `0.1.17-alpha-AAAAMMDDhhmm-hash`, quase diários (último: 0.1.17-alpha-202612210020-7f8a4) | [índice NuGet](https://api.nuget.org/v3-flatcontainer/pdfpig/index.json) |
| Alvos do pacote 0.1.16 | net462, net471, netstandard2.0, netstandard2.1, net6.0, net8.0, net9.0, sem dependências nos alvos `net*` | [nuspec 0.1.16](https://api.nuget.org/v3-flatcontainer/pdfpig/0.1.16/pdfpig.nuspec) |
| Licença | Apache-2.0 | [nuspec](https://api.nuget.org/v3-flatcontainer/pdfpig/0.1.16/pdfpig.nuspec) |
| Estabilidade da API | "While the version is below 1.0.0 minor versions will change the public API without warning" | [README](https://github.com/UglyToad/PdfPig#installation) |

Consequência: fixar a versão exata no `.csproj` e tratar cada atualização de versão menor como possível quebra de API.

## 2. Qualidade da extração por página

### 2.1 Como extrair: `page.Text` x extratores

O README orienta não usar `page.Text`, que preserva a ordem interna do conteúdo, "rarely ever the text in the order you want", e recomenda `ContentOrderTextExtractor` ou alternativas "if indexing the text, e.g. for RAG/LLMs" ([README](https://github.com/UglyToad/PdfPig#page)).

Há dois caminhos úteis:

1. **`ContentOrderTextExtractor.GetText(page, options)`** ([código](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig.DocumentLayoutAnalysis/TextExtractor/ContentOrderTextExtractor.cs)). Percorre `page.Letters` **na ordem em que aparecem no arquivo** e só decide onde inserir espaços e quebras de linha (pela distância entre as linhas de base e pelo tamanho da fonte). Opções:
   - `SeparateParagraphsWithDoubleNewline`: linha em branco quando o salto vertical passa de 1,7 vez o tamanho da fonte. Útil para dividir em trechos por parágrafo.
   - `ReplaceWhitespaceWithSpace`: troca `\t`, `\v` e `\f` por espaço.
   - `NegativeGapAsWhitespace`: para tabelas com células de várias linhas, em que as palavras saem fora da ordem horizontal.
   
   Não faz análise de layout. Se o gerador do PDF gravou as colunas na ordem certa, o texto sai certo; se gravou linha a linha atravessando as colunas, sai misturado.

2. **Pipeline de análise de layout** ([wiki Document Layout Analysis](https://github.com/UglyToad/PdfPig/wiki/Document-Layout-Analysis); exemplo no [README](https://github.com/UglyToad/PdfPig#advanced-document-extraction)):
   - Palavras: `NearestNeighbourWordExtractor` (suporta texto horizontal, girado e curvo; esquerda-direita e direita-esquerda).
   - Blocos: `DocstrumBoundingBoxes` (de baixo para cima; a wiki marca uma coluna, várias colunas, layout em L e texto girado como suportados) ou `RecursiveXYCut` (de cima para baixo; várias colunas sim, layout em L não). O `DefaultPageSegmenter` devolve um único bloco com a página toda e não serve para colunas.
   - Ordem de leitura: `UnsupervisedReadingOrderDetector` (relações espaciais de Aiello et al.). A wiki avisa que blocos de decoração (cabeçalho e número de página) podem sair fora de ordem em PDFs do Word e indica o classificador de decoração. Também existe o `RenderingReadingOrderDetector` (pela ordem de desenho).

### 2.2 Duas colunas

- Com `page.GetWords()` ou `page.Text`, um PDF de duas colunas pode ser lido como uma coluna só. Na issue [#721](https://github.com/UglyToad/PdfPig/issues/721), o mantenedor responde que o PDF não tem noção de parágrafo ou linha, que toda biblioteca usa heurísticas, e indica os segmentadores de página. O autor da issue confirma que `RecursiveXYCut` e `DocstrumBoundingBoxes` resolveram seus documentos.
- Recomendação: usar `DocstrumBoundingBoxes` + `UnsupervisedReadingOrderDetector` como padrão, montando o texto da página pela ordem dos blocos (`TextBlock.ReadingOrder`). O custo é cerca de 3 vezes o tempo do `ContentOrderTextExtractor` (seção 5).
- Incerteza: nenhum dos algoritmos é garantido. Vale testar com os PDFs de exemplo da demo antes de fixar o padrão.

### 2.3 Hifenização no fim da linha

- O PdfPig **não trata hifenização**: nada sobre isso na wiki de layout, no `ContentOrderTextExtractor` ou nas issues (a busca por "hyphen" só encontra [#289](https://github.com/UglyToad/PdfPig/issues/289), sobre um hífen lido como "±").
- Recomendação: pós-processar o texto da página. Juntar `letra + "-" + quebra de linha + letra minúscula` numa só palavra (por exemplo `contra-\nto` vira `contrato`). Em português há palavras compostas com hífen que podem cair no fim da linha (`guarda-\nchuva`); a regra simples as junta errado (`guardachuva`). Para busca híbrida o prejuízo é pequeno, mas a citação deve mostrar o trecho original da página.

### 2.4 Cabeçalhos e rodapés repetidos

- `DecorationTextBlockClassifier.Get(...)` ([código](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig.DocumentLayoutAnalysis/DecorationTextBlockClassifier.cs)) marca como decoração os blocos parecidos em conteúdo e posição com os das páginas vizinhas (`n = 5` páginas, `similarityThreshold = 0.25`, distância de edição normalizada; método da seção 5.1 de Klampfl et al.). A wiki avisa: "The document should contain more than 2 pages to work."
- Ele precisa dos blocos de **todas** as páginas ao mesmo tempo, o que vai contra o processamento página a página.
- No teste sintético (300 páginas, blocos grandes), a chamada não terminou em vários minutos (seção 5); a distância de edição sobre blocos longos parece ser o gargalo.
- Recomendação: não usar o classificador no MVP. Uma heurística mais barata: descartar linhas curtas no topo e no rodapé da página que se repetem (ignorando dígitos) em mais de metade das páginas. Ou simplesmente manter cabeçalhos e rodapés; eles pouco atrapalham a busca e a citação continua correta.

### 2.5 Tabelas

- Não há extração de tabelas. A wiki de layout não trata de tabelas; o único recurso é a opção `NegativeGapAsWhitespace` do `ContentOrderTextExtractor` para palavras fora de ordem em células ([código](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig.DocumentLayoutAnalysis/TextExtractor/ContentOrderTextExtractor.cs)). Já houve números de colunas diferentes colados num só número ([#1141](https://github.com/UglyToad/PdfPig/issues/1141), fechada).
- Consequência: tabelas viram texto corrido, célula após célula. É aceitável para o escopo (perguntas sobre texto), mas respostas que dependem da estrutura de uma tabela serão fracas.

### 2.6 Acentuação

- O texto vem dos mapeamentos Unicode das fontes (`ToUnicode`/CMaps), portanto PDFs bem gerados em português saem com acentos corretos.
- Casos conhecidos que dão errado:
  - **Diacríticos combinantes separados**: `a` + `´` em vez de `á` ([#439](https://github.com/UglyToad/PdfPig/issues/439)). Uma regressão nas versões 0.1.14 e 0.1.15 deixou de juntar a marca quando ela é desenhada por outro operador `Tj` ([#1402](https://github.com/UglyToad/PdfPig/issues/1402)); a correção ("Combine a diacritic drawn by its own show text operation within the same text object") está no `master`, **depois** da 0.1.16.
  - **Mapeamento errado no próprio PDF**: o PDF exibe certo mas o texto extraído é lixo (`M##gihind`, [#1331](https://github.com/UglyToad/PdfPig/issues/1331); [#1370](https://github.com/UglyToad/PdfPig/issues/1370), aberta). O mantenedor explica que o arquivo é válido, que o mapeamento está errado na origem e que a biblioteca não tem como saber, então **nenhuma exceção é lançada**.
  - **Codificação errada** (por exemplo windows-1251 x 1252), sem detecção automática ([#956](https://github.com/UglyToad/PdfPig/issues/956), aberta).
  - **Ligaduras** (`ﬁ`, `ﬂ`) podem vir como um único caractere Unicode ou falhar ([#714](https://github.com/UglyToad/PdfPig/issues/714), [#945](https://github.com/UglyToad/PdfPig/issues/945), fechadas).
- Recomendação: normalizar o texto com `string.Normalize(NormalizationForm.FormKC)`, que junta o diacrítico combinante à letra e desfaz ligaduras; e medir a proporção de caracteres suspeitos para detectar lixo (seção 3).
- `ParsingOptions.UseActualText` (desde a 0.1.15) usa o texto de substituição `/ActualText` quando o PDF o declara ([ParsingOptions.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/ParsingOptions.cs)). Vale ativar.

## 3. Detectar PDF sem texto, protegido ou corrompido

### 3.1 Escaneado (sem camada de texto) ou parcialmente escaneado

Não há API pronta ([#738](https://github.com/UglyToad/PdfPig/issues/738)). O autor dessa issue relata que PDFs escaneados ora devolvem texto vazio, ora só caracteres Unicode estranhos. OCR não é suportado ([#623](https://github.com/UglyToad/PdfPig/issues/623)).

Heurística proposta, com os dados que o PdfPig expõe por página ([README: Letter, Images](https://github.com/UglyToad/PdfPig#letter)):

1. `page.Letters.Count` (ou o tamanho do texto extraído sem espaços): página "sem texto" se ficar abaixo de um mínimo (por exemplo 20 caracteres).
2. `page.GetImages()`: se a página não tem texto e tem uma imagem que cobre a maior parte da área da página (`image.Bounds` em relação a `page.Width × page.Height`), é uma página escaneada. Atenção: obter imagens pode carregar os bytes delas na memória ([#1171](https://github.com/UglyToad/PdfPig/issues/1171)); só chamar quando a página já parecer sem texto.
3. Proporção de caracteres "suspeitos" no texto (U+FFFD, área de uso privado, controles, `#` em excesso, poucas letras latinas): alta proporção indica mapeamento quebrado ([#1331](https://github.com/UglyToad/PdfPig/issues/1331), [#1370](https://github.com/UglyToad/PdfPig/issues/1370)). Tratar como página sem texto.

Regra de documento sugerida:

- **Rejeitar** (status Erro, com mensagem "PDF sem texto: parece escaneado") se nenhuma página tiver texto, ou se a fração de páginas com texto ficar abaixo de um limite (por exemplo 50%).
- **Aceitar parcialmente escaneado** acima desse limite, indexando só as páginas com texto e registrando quantas foram ignoradas. Assim a citação de página continua certa.
- PDFs escaneados que já passaram por OCR têm uma camada de texto invisível (modo de renderização 3, exposto em `Letter.RenderingMode`). O PdfPig extrai esse texto normalmente, então eles passam pela regra; a qualidade depende do OCR original.

### 3.2 Protegido por senha

- `PdfDocument.Open` sempre testa a senha vazia além das fornecidas ([PdfDocumentFactory.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/Parser/PdfDocumentFactory.cs)). Com senha de usuário desconhecida, o `EncryptionHandler` lança `PdfDocumentEncryptedException` com a mensagem "none of the provided passwords were the user or owner password" ([EncryptionHandler.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/Encryption/EncryptionHandler.cs)).
- PDFs com apenas senha de proprietário (restrições de cópia ou impressão) abrem e têm o texto extraído. `document.IsEncrypted` indica que há criptografia ([PdfDocument.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/PdfDocument.cs)).
- Erros ao ler uma página de documento criptografado também viram `PdfDocumentEncryptedException` (`GetPage`, mesmo arquivo).
- Regra: capturar `PdfDocumentEncryptedException` e marcar o documento como Erro, "PDF protegido por senha". Não pedir senha (fora do escopo).

### 3.3 Corrompido

- O parser é leniente por padrão (`ParsingOptions.UseLenientParsing = true`) e tenta reconstruir a tabela de referências cruzadas por força bruta ([ParsingOptions.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/ParsingOptions.cs); release [0.1.16](https://github.com/UglyToad/PdfPig/releases/tag/v0.1.16)). Muitos PDFs levemente danificados abrem.
- Quando não abre, lança `PdfDocumentFormatException` (em `UglyToad.PdfPig.Core`), e eventualmente outras exceções (fontes inválidas, dados comprimidos corrompidos). `ParsingOptions.SkipMissingFonts = true` evita a exceção quando falta uma fonte, ao custo de perder as letras dela.
- Regra: no worker, envolver `Open` e cada `GetPage` num `try/catch (Exception)` que marca Erro; a falha de uma página pode ser tratada como "página sem texto" em vez de derrubar o documento inteiro.
- **Falhas que não dá para capturar** (só com PDFs maliciosos):
  - `StackOverflowException` em `PdfDocument.Open` com árvore de páginas muito aninhada; `MaxStackDepth` não protege esse caminho na 0.1.16 ([#1526](https://github.com/UglyToad/PdfPig/issues/1526)) e o mesmo com form XObjects aninhados ([#1527](https://github.com/UglyToad/PdfPig/issues/1527)). Ambas corrigidas no `master` em 2026-11-29, sem versão estável.
  - Recursão sem limite em `AcroForm` e conteúdo opcional: CVE-2026-135173 e CVE-2026-150677 ([VulnCheck](https://www.vulncheck.com/advisories/pdfpig-through-0.1.16-uncontrolled-recursion-via-getoptionalcontentsrecursively)), corrigidas no commit `d1d74b1`, presente nas noturnas desde `0.1.17-alpha-202610251509-cda75` ([#1577](https://github.com/UglyToad/PdfPig/issues/1577)). Esses caminhos só rodam com `TryGetForm` e `Page.GetOptionalContents()`, que a extração de texto não precisa chamar.
  - Bombas de descompressão (Flate, LZW, Brotli sem limite de saída) podem alocar até cerca de 2 GB ([#1435](https://github.com/UglyToad/PdfPig/issues/1435), aberta). No limite de 512 MB isso é um `OutOfMemoryException` ou o processo morto pelo host.
  - Mitigação: o upload é só do Administrador; limitar tamanho de arquivo e de páginas; considerar a build noturna `0.1.17-alpha` mais recente (152 commits depois da 0.1.16, vários limitando recursão). O mantenedor considera as pré-versões "quite stable" (comentário de 2026-08-19 em [#1390](https://github.com/UglyToad/PdfPig/issues/1390)). Se a demo um dia aceitar upload de visitantes, isolar a extração num processo separado.

## 4. Recursos do PdfPig que ajudam (resumo)

| Recurso | Para quê | Observação |
| --- | --- | --- |
| `ContentOrderTextExtractor` | Texto por página, rápido | Segue a ordem do arquivo; opções de parágrafo e tabelas |
| `NearestNeighbourWordExtractor` | Palavras a partir das letras | Melhor que o extrator padrão em texto girado |
| `DocstrumBoundingBoxes` / `RecursiveXYCut` | Segmentar a página em blocos | Resolve duas colunas |
| `UnsupervisedReadingOrderDetector` | Ordem de leitura dos blocos | Decorações podem sair fora de ordem |
| `DecorationTextBlockClassifier` | Cabeçalhos, rodapés, números de página | Mais de 2 páginas; lento com blocos grandes |
| `ParsingOptions.UseActualText` | Texto de substituição declarado no PDF | Desde a 0.1.15 |
| `ParsingOptions.SkipMissingFonts` | Não falhar com fonte ausente | Perde as letras dessa fonte |
| `GetPage(n, CancellationToken)` / `GetPages(token)` | Cancelar processamento longo | Verifica o token a cada página |
| `Letter.RenderingMode`, `page.GetImages()` | Heurística de escaneado | `GetImages` carrega bytes das imagens |

Fontes: [README](https://github.com/UglyToad/PdfPig), [wiki](https://github.com/UglyToad/PdfPig/wiki/Document-Layout-Analysis), [PdfDocument.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/PdfDocument.cs), [ParsingOptions.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/ParsingOptions.cs).

## 5. Memória e tempo para algumas centenas de páginas

### 5.1 O que o código diz

- `PdfDocument.Open(string path)` faz `File.ReadAllBytes`: **o arquivo inteiro vai para a memória**. `Open(Stream)` usa o stream diretamente se ele for seekable; se não for, copia tudo para um `MemoryStream` ([PdfDocumentFactory.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/Parser/PdfDocumentFactory.cs)). O `PdfDocument` não fecha o stream recebido.
  - Recomendação: salvar o upload em disco e abrir com `File.OpenRead(...)` (`FileStream`, seekable). Não passar o stream da requisição HTTP diretamente.
- As páginas são lidas sob demanda: cada `GetPage` monta um `Page` novo ([Pages.cs](https://github.com/UglyToad/PdfPig/blob/master/src/UglyToad.PdfPig/Content/Pages.cs)). Objetos que não são streams ficam em cache no nível do documento; streams não, para não guardar os bytes ([#1403](https://github.com/UglyToad/PdfPig/issues/1403), aberta: cada resolução de um stream o lê de novo, o que custa CPU, não memória retida).
- Relatos de memória alta são de PDFs com muitos gráficos vetoriais (exportação do AutoCAD: 4 a 6 GB para um arquivo de 15 MB, [#980](https://github.com/UglyToad/PdfPig/issues/980), aberta) e imagens em alta resolução ([#1171](https://github.com/UglyToad/PdfPig/issues/1171), aberta). O PdfPig processa todas as operações da página, não só o texto; ainda não existe uma opção "só texto" (proposta de `PdfParsingCapabilities` em [#980](https://github.com/UglyToad/PdfPig/issues/980)). O mantenedor indica uma page factory só de texto no projeto Caly como contorno.
- Antiga queixa de memória acumulando entre páginas ([#371](https://github.com/UglyToad/PdfPig/issues/371), fechada). O contorno relatado foi reabrir o documento em lotes de páginas.
- Uma página patológica levou 212 s na 0.1.15 ([#1390](https://github.com/UglyToad/PdfPig/issues/1390)); corrigido na 0.1.16 (cache de recursos). Há suporte a `CancellationToken` em `GetPage` e `GetPages`.

### 5.2 Medição sintética

PDF gerado com o `PdfDocumentBuilder` do próprio PdfPig 0.1.16: 300 páginas A4, duas colunas de 55 linhas, cabeçalho e rodapé, apenas texto em Helvetica, 753 KiB. Aberto com `File.OpenRead` e percorrido com `GetPages()`. .NET 8, Release, GC de estação, Windows x64.

| Modo | Tempo (300 páginas) | Pico de working set | Memória gerenciada no fim |
| --- | --- | --- | --- |
| `ContentOrderTextExtractor.GetText` | 4,3 s | 61 MiB | 5 MiB |
| `NearestNeighbour` + `Docstrum` + `UnsupervisedReadingOrder` | 13,4 s | 72 MiB | 6 MiB |
| O anterior + `DecorationTextBlockClassifier` com todas as páginas | não terminou em mais de 5 min | – | – |

Limites da medição: PDF só de texto, fonte padrão, sem imagens nem gráficos vetoriais e sem acentos (o construtor do PdfPig só escreve ASCII com fontes padrão). PDFs reais com imagens e gráficos consomem mais. Os números indicam a ordem de grandeza, não o pior caso. A CPU do Render gratuito é menor que a de um desktop, então espere tempos maiores.

### 5.3 Consequências para o ConsultaDoc

- Um PDF de texto com algumas centenas de páginas cabe com folga em 512 MB, processado página a página, gravando os trechos à medida que são gerados.
- O que pode estourar a memória são PDFs com imagens enormes, muitos gráficos vetoriais ou bombas de descompressão. Limitar o tamanho do arquivo (por exemplo 20 MB) e o número de páginas no upload; processar um documento por vez no worker; usar o `CancellationToken` com tempo máximo por documento.

## Incertezas em aberto

- Qualidade real em PDFs em português (contratos, editais, apostilas) não foi medida aqui; testar com os documentos de exemplo da demo e comparar `ContentOrderTextExtractor` com o pipeline Docstrum.
- Tempo e memória com PDFs reais com imagens no Render gratuito.
- Limiares da heurística de escaneado (caracteres mínimos por página, fração de páginas com texto, proporção de caracteres suspeitos) precisam ser calibrados.
- Data da próxima versão estável (0.1.17) com as correções de recursão e diacríticos: indefinida ([#1577](https://github.com/UglyToad/PdfPig/issues/1577)). Decidir entre 0.1.16 estável e uma `0.1.17-alpha` fixada.
- Desempenho do `DecorationTextBlockClassifier` com blocos de tamanho real: só testado com blocos grandes e sintéticos.
