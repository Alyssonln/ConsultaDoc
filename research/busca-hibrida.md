# Pesquisa: busca híbrida no PostgreSQL com EF Core (fusão, português e índices)

Issue: #5. Pesquisa feita em 2026-12-23. Todas as afirmações foram conferidas nas fontes primárias citadas (documentação oficial, README e código-fonte). As datas entre parênteses são as da versão consultada.

Não havia Postgres local nem Docker na máquina da pesquisa. Por isso, a tokenização de "art. 5º" e "NR-12" foi deduzida da leitura do código-fonte do parser do PostgreSQL, sem execução. Ela está marcada como **a confirmar** e deve virar um teste de integração (ver o fim do documento).

## Resumo para decisão

1. **Fusão: use RRF com k = 60 e 20 a 50 candidatos de cada lado.** Os scores dos dois lados não são comparáveis, então a soma ponderada exigiria normalizar por consulta. O README do pgvector recomenda RRF e o exemplo oficial usa k = 60 e 20 candidatos por lado.
2. **A versão do pgvector diverge entre Neon e Docker.** O Neon oferece o pgvector **0.8.7** (com PG 14 a 19; o padrão de projetos novos é o PG 18). Já a tag `pgvector/pgvector:pg18` do Docker aponta para o **1.0.0**, lançado em 2026-12-08, que muda padrões: busca iterativa HNSW ligada por padrão e `probes = sqrt(lists)` no IVFFlat. **Fixe a imagem do Testcontainers em `pgvector/pgvector:0.8.7-pg18`.**
3. **Filtro de escopo com HNSW perde resultados no 0.8.7.** O filtro é aplicado *depois* do índice: com `ef_search = 40` e um filtro que casa 10% das linhas, vêm em média 4 linhas. A busca iterativa (`hnsw.iterative_scan`) existe desde a 0.8.0, mas fica **desligada por padrão antes da 1.0**. Ligue-a explicitamente com `SET LOCAL hnsw.iterative_scan = strict_order` na transação da consulta.
4. **A consulta híbrida inteira não cabe numa única consulta LINQ.** O EF Core 10 não traduz funções de janela (`RANK()`) nem `FULL OUTER JOIN`. Há duas saídas: SQL cru via `Database.SqlQuery<T>`, numa ida ao banco, ou duas consultas LINQ (vetor e texto) com a fusão RRF em C#. Cada lado isolado cabe em LINQ.
5. **O português com `unaccent` exige uma configuração própria**, por exemplo `pt_unaccent`, copiada de `portuguese`. A função `unaccent()` é `STABLE` e não serve em coluna gerada nem em índice. Já `to_tsvector(regconfig, text)` é `IMMUTABLE` e pode usar a configuração.
6. **Siglas e números de artigo são frágeis no full-text** (a confirmar por teste). "5º" vira o lexema `5º` e não casa com "5"; "art." vira `art` e não casa com "artigo" (`artig`). "NR-12" provavelmente vira `nr` + `-12`, que não casa com "NR 12" nem com "NR12". Ou o texto é normalizado na ingestão e na pergunta, ou se aceita que o lado vetorial cubra essas variações.
7. **`websearch_to_tsquery` é a função certa para a entrada do usuário, porque nunca gera erro de sintaxe.** Porém ela junta os termos com AND. Numa pergunta em linguagem natural, isso quase não retorna trechos. Para busca híbrida, converta para OR.
8. **Limite de dimensões do índice: `vector` indexa até 2.000 dimensões.** O padrão do Gemini é 3.072. Use `output_dimensionality` 768 ou 1536, ou o tipo `halfvec`, que indexa até 4.000. Esse limite vale igual no Neon.
9. **Neon gratuito: 1 GB de armazenamento por projeto ou branch.** Cada `vector(768)` ocupa 3.080 bytes e cada `vector(1536)` ocupa 6.152 bytes, sem contar o índice HNSW.

Nenhum achado quebra a stack. O ponto que mais exige ação é o item 2: Neon e Testcontainers rodam versões diferentes do pgvector se a imagem não for fixada.

---

## 1. Como combinar os rankings: RRF × soma ponderada

**Fatos das fontes**

- O README do pgvector, na seção "Hybrid Search", diz: "Use together with Postgres full-text search for hybrid search" e "You can use Reciprocal Rank Fusion or a cross-encoder to combine results." Fonte: <https://github.com/pgvector/pgvector#hybrid-search> (master, versão 1.0.0).
- O exemplo oficial de RRF (pgvector-python `examples/hybrid_search/rrf.py` e pgvector-dotnet `examples/Hybrid/Program.cs`) faz o seguinte:
  - Usa dois CTEs, cada um com `RANK() OVER (ORDER BY ...)` e `LIMIT 20`.
  - Junta os dois com `FULL OUTER JOIN` por id.
  - Calcula o score como `COALESCE(1.0/(k + rank_sem), 0) + COALESCE(1.0/(k + rank_kw), 0)`, com `k = 60` e `LIMIT 5` no resultado final.
  - Fontes: <https://github.com/pgvector/pgvector-python/blob/master/examples/hybrid_search/rrf.py> e <https://github.com/pgvector/pgvector-dotnet/blob/master/examples/Hybrid/Program.cs>.
- A Elastic implementa RRF com a fórmula `score += 1.0 / (k + rank)`, ranks a partir de 1, `rank_constant` padrão de **60** e `rank_window_size` padrão igual ao `size`. Fonte: <https://www.elastic.co/docs/reference/elasticsearch/rest-apis/reciprocal-rank-fusion>. A página cita o artigo original: Cormack, Clarke e Büttcher, SIGIR 2009, doi:10.1145/1571941.1572114, <https://plg.uwaterloo.ca/~gvcormac/cormacksigir09-rrf.pdf>. Não consegui extrair o texto do PDF nesta sessão. O valor 60 tem origem atribuída ao artigo, mas está confirmado aqui como padrão da Elastic e do exemplo do pgvector.
- A documentação do PostgreSQL diz que as funções de ranking "do not use any global information" e que a normalização 32 (`rank/(rank+1)`) é "just a cosmetic change". Fonte: <https://www.postgresql.org/docs/current/textsearch-controls.html> (documentação do PG 19). O `ts_rank` não tem escala fixa. A distância de cosseno (`<=>`) vai de 0 a 2.

**Conclusão**

- A soma ponderada exige normalizar os dois scores a cada consulta, por exemplo com min-max dentro dos candidatos, e calibrar o peso. O `ts_rank` não tem escala global, então o peso não se transfere entre perguntas.
- O RRF usa apenas posições, não tem nada a calibrar e é o caminho recomendado pelo próprio pgvector.
- Valores iniciais: **k = 60**, **20 a 50 candidatos de cada lado** (o exemplo oficial usa 20) e **5 a 8 trechos finais** para o LLM.
- Um trecho que aparece só num dos lados recebe só um termo da soma. Isso é desejável: preserva casamentos exatos de sigla que o vetor não acha.
- Use `ROW_NUMBER()` em vez de `RANK()` se quiser evitar empates. As duas funções são válidas.

## 2. Full-text em português

### Configuração `portuguese` e `unaccent`

- Toda configuração Snowball, inclusive `portuguese`, mapeia `email, url, url_path, host, file, version, sfloat, float, int, uint, numword, hword_numpart, numhword` para o dicionário **`simple`**, sem stemming. As palavras (`asciiword`, `hword_asciipart`, `asciihword`, `word`...) vão para o stemmer da língua, `portuguese_stem`. Fonte: <https://github.com/postgres/postgres/blob/master/src/backend/snowball/snowball.sql.in>.
- A documentação do `unaccent` mostra o padrão: `CREATE TEXT SEARCH CONFIGURATION fr (COPY = french); ALTER ... ALTER MAPPING FOR hword, hword_part, word WITH unaccent, french_stem;`. O `unaccent` é um dicionário *filtrante* que passa a saída adiante. A extensão é "trusted" e pode ser instalada por quem tem `CREATE` no banco. Fonte: <https://www.postgresql.org/docs/current/unaccent.html>.
  - Para o português, mapeie também `asciiword`, `asciihword` e `hword_asciipart`, e não só `word`, `hword` e `hword_part`. Palavras só ASCII não têm acento, então o efeito prático é nulo nelas. Mapeá-las deixa a configuração uniforme e inofensiva.
- **Volatilidade:**
  - `unaccent(text)` e `unaccent(regdictionary, text)` são **`STABLE`**. Fonte: <https://github.com/postgres/postgres/blob/master/contrib/unaccent/unaccent--1.1.sql>. Por isso, `to_tsvector('portuguese', unaccent(texto))` **não** pode ir numa coluna gerada nem num índice de expressão.
  - `to_tsvector(regconfig, text)` é `IMMUTABLE`, ao contrário da versão sem `regconfig`, marcada `provolatile => 's'`. Fonte: <https://github.com/postgres/postgres/blob/master/src/include/catalog/pg_proc.dat>.
  - Portanto, a forma correta é **criar a configuração `pt_unaccent` com o dicionário `unaccent` na cadeia** e usar `to_tsvector('pt_unaccent', texto)` na coluna gerada.
  - Ressalva: alterar a configuração depois não recalcula a coluna. É preciso forçar a regravação.
- As regras do `unaccent` convertem `º` em `o` e `ª` em `a` (linhas `º	o` e `ª	a` de `unaccent.rules`). Fonte: <https://github.com/postgres/postgres/blob/master/contrib/unaccent/unaccent.rules>. Mas o mapeamento acima só aplica `unaccent` a tokens do tipo palavra. Em `numword` ("5º") ele só atua se `numword` também for mapeado para `unaccent, simple`.

### Como siglas, códigos e artigos são tokenizados (a confirmar por teste)

Dedução a partir das tabelas de estado do parser padrão (`src/backend/tsearch/wparser_def.c`, master, <https://github.com/postgres/postgres/blob/master/src/backend/tsearch/wparser_def.c>) e da lista de tipos de token (<https://www.postgresql.org/docs/current/textsearch-parsers.html>):

| Texto | Tokens prováveis | Lexemas com `portuguese` | Observação |
| --- | --- | --- | --- |
| `art.` | `asciiword` "art" + `blank` "." | `art` | "artigo" vira `artig`, então **não casa** com `art`. |
| `5º` | `numword` "5º" (dígito seguido de letra) | `5º` (dicionário `simple`, sem stem) | "5" (`uint`) **não casa** com `5º`. "5o" vira `5o`, outro lexema. |
| `NR-12` | `asciiword` "nr" + `int` "-12" | `nr`, `-12` | Após o hífen, só dígitos não formam palavra hifenizada: o estado `InHyphenDigitLookahead` exige letra. Sobra `-` + dígitos, um inteiro com sinal. A consulta "NR-12" é tokenizada igual e casa. "NR 12" gera `12` e **não casa** com `-12`. "NR12" vira `numword` `nr12` e **não casa**. |
| `NR-12A` | `numhword` "nr-12a" + partes | `nr-12a`, `nr`, `12a` | Palavra hifenizada com letras e dígitos, como no exemplo `foo-bar-beta1` da documentação. |

Outros pontos:

- O que conta como "letra" depende de `lc_ctype` do banco, segundo a documentação do parser. Em locale C com codificação multibyte, *todo* caractere não ASCII conta como letra (comentário em `wparser_def.c`). Assim, `º` (U+00BA, categoria Unicode "Lo") é letra nas configurações comuns. **Confirme no Neon com `SHOW lc_ctype` e `ts_debug`**, porque o locale do Neon não foi verificado nesta pesquisa.
- Implicação prática: para referências normativas, o full-text puro é frágil. Há três opções, em ordem de custo:
  - (a) aceitar, porque o lado vetorial do RRF tende a cobrir "artigo 5" e "art. 5º";
  - (b) normalizar o texto na ingestão e na pergunta com algumas regras em C#: `art.` → `artigo`, `nº`/`5º` → `5`, `NR-12`/`NR 12` → `nr12`. A normalização vale só para o texto indexado; o trecho original é guardado para a citação;
  - (c) adicionar `pg_trgm`, que existe no Neon na versão 1.6, para semelhança de caracteres. A opção (b) é a mais barata com bom ganho.

### Quando usar `websearch_to_tsquery`

- A documentação diz que ela "will never raise syntax errors, which makes it possible to use raw user-supplied input for search". Ela aceita aspas (frase), `or` e `-` (negação). `to_tsquery` gera erro de sintaxe com texto livre. `plainto_tsquery` e `phraseto_tsquery` descartam a pontuação. Fonte: <https://www.postgresql.org/docs/current/textsearch-controls.html>.
- **Use `websearch_to_tsquery` para a pergunta do visitante.**
- Cuidado: o texto sem aspas vira termos ligados com `&` (AND). Numa pergunta longa como "qual o prazo previsto no art. 5º da NR-12?", sobram vários lexemas obrigatórios (as stopwords caem) e quase nenhum trecho casa com todos.
  - Para a busca híbrida, converta para OR. Uma forma comum é `replace(websearch_to_tsquery('pt_unaccent', $1)::text, ' & ', ' | ')::tsquery`. Outra é montar `to_tsquery` com `|` a partir de lexemas já extraídos.
  - Ordene por `ts_rank_cd`, que favorece trechos com mais termos próximos.
  - Essa conversão é uma prática, não uma recomendação da documentação. Valide com perguntas reais.
- `ts_rank_cd` (densidade de cobertura) leva em conta a proximidade dos termos e é o que os exemplos do pgvector usam. `ts_rank` considera só a frequência. Fonte: mesma página.

## 3. Cabe em LINQ ou exige SQL cru?

**O que existe em LINQ**

- **Vetor:** o Pgvector.EntityFrameworkCore oferece `CosineDistance`, `L2Distance`, `MaxInnerProduct`, `L1Distance`, `HammingDistance` e `JaccardDistance`, configurados com `UseNpgsql(..., o => o.UseVector())`. O índice HNSW é declarado com `HasIndex(...).HasMethod("hnsw").HasOperators("vector_cosine_ops").HasStorageParameter("m", 16)...`. Fonte: <https://github.com/pgvector/pgvector-dotnet#entity-framework-core>. A última versão no NuGet é a **0.3.0** (consultada em 2026-12-23), que suporta EF Core 9, 10 e 11.
- **Full-text:**
  - O Npgsql EF oferece `HasGeneratedTsVectorColumn(p => p.SearchVector, "<config>", p => new { p.Texto })` com `.HasIndex(...).HasMethod("GIN")`. É açúcar sobre `HasComputedColumnSql`.
  - Funções disponíveis: `EF.Functions.WebSearchToTsQuery("<config>", q)`, `PlainToTsQuery`, `ToTsQuery`, `.Matches(tsquery)` (`@@`), `.Rank(q)` (`ts_rank`) e `.RankCoverDensity(q)` (`ts_rank_cd`).
  - Fonte: <https://www.npgsql.org/efcore/mapping/full-text-search.html>. O Npgsql.EntityFrameworkCore.PostgreSQL mais recente no NuGet é o 11.0.0; para .NET 10 / EF Core 10 (LTS), use a linha 10.x.
- O nome da configuração (`"pt_unaccent"`) é só uma string. A configuração precisa existir antes da migração que cria a coluna. Crie-a com `migrationBuilder.Sql(...)` numa migração anterior e declare `HasPostgresExtension("unaccent")` e `HasPostgresExtension("vector")`.

**O que não cabe em LINQ**

- O EF Core 10 não traduz funções de janela. A issue "Support SQL window functions" (dotnet/efcore#12747) estava **aberta, no Backlog**, em 2026-12-23: <https://github.com/dotnet/efcore/issues/12747>.
- O EF Core 10 acrescentou `LeftJoin` e `RightJoin`, mas não há `FULL OUTER JOIN`. Fonte: <https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew>, atualizada em 2026-08-05.
- O EF Core 10 tem `EF.Functions.Rrf` **apenas para o Azure Cosmos DB**, não para o PostgreSQL (mesma fonte).

**Opções**

| Opção | Idas ao banco | Prós | Contras |
| --- | --- | --- | --- |
| A. Duas consultas LINQ (top-N vetor e top-N texto) e RRF em C# | 2 | Tudo tipado, testável sem SQL | Duas idas ao banco, mas latência baixa num banco de uma região. Precisam de transação se usarem `SET LOCAL`. |
| B. Um SQL cru com os CTEs do exemplo oficial, via `context.Database.SqlQuery<ResultadoHibrido>($"...")` com o `Vector` como parâmetro | 1 | Uma ida, idêntico ao exemplo do pgvector | SQL em string, validado só pelo teste de integração |

Qualquer uma serve. A **B** é a mais direta para reproduzir o exemplo oficial. A **A** mantém a fusão como código C# puro, fácil de testar com unidade. Nas duas, o filtro de escopo vai **dentro** de cada lado, antes do `LIMIT`.

## 4. Índices

### HNSW × IVFFlat e operador de cosseno

Fonte: <https://github.com/pgvector/pgvector#indexing> (README master, versão 1.0.0, e tag v0.8.7).

- Sem índice, o pgvector faz busca exata, "which provides perfect recall". Com índice, a busca é aproximada.
- **HNSW** "has better query performance than IVFFlat (in terms of speed-recall tradeoff), but has slower build times and uses more memory". Ele pode ser criado com a tabela vazia.
  - Parâmetros padrão: `m = 16`, `ef_construction = 64` e `hnsw.ef_search = 40`.
- **IVFFlat** exige dados na tabela antes do índice. Valores iniciais de `lists`: `rows/1000` até 1 milhão de linhas e `sqrt(rows)` acima disso.
  - No 1.0, `probes` passou a ser `sqrt(lists)` por padrão. Antes era 1.
  - Para uma base que começa vazia e cresce aos poucos, o IVFFlat é ruim.
- **Cosseno:** o operador `<=>` dá a distância de cosseno e a similaridade é `1 - (a <=> b)`.
  - A classe de operadores do índice é `vector_cosine_ops`, ou `halfvec_cosine_ops` para `halfvec`.
  - O índice só é usado com `ORDER BY ... <=> ... LIMIT n`.
  - Vetores nulos ou zerados não entram no índice.
- **Limites de dimensão para índice:** `vector` até **2.000**, `halfvec` até **4.000** (armazenamento até 16.000). O Neon documenta os mesmos limites em <https://neon.com/docs/extensions/pgvector> (atualizado em 2026-12-09).
  - O embedding do Gemini tem padrão de **3.072** dimensões, com `output_dimensionality` de 128 a 3.072; os valores recomendados são 768, 1536 e 3072. Fonte: <https://aistudio.google.com/docs/embeddings>, consultado em 2026-12-23.
  - O `gemini-embedding-001` exige normalização manual fora de 3.072. O `gemini-embedding-2` normaliza automaticamente.
  - Para cosseno, a norma não altera a distância. A normalização só importa se um dia trocar o operador por produto interno.
- **Recomendação:** use HNSW com `vector_cosine_ops`, com `vector(768)` ou `vector(1536)`. Se quiser as 3.072 dimensões, use `halfvec(3072)`.
- **Tamanho:** cada `vector` ocupa `4 × dimensões + 8` bytes, segundo o README. São 3.080 bytes com 768 dimensões e 6.152 bytes com 1536. Com o limite de 1 GB do Neon gratuito, 768 dimensões dão bem mais folga. O README não documenta o tamanho do índice HNSW.

### Índice GIN

- Use GIN na coluna `tsvector` gerada (`HasMethod("GIN")`). O GiST é a alternativa citada pelo Npgsql, mas o GIN é o padrão para busca por texto. Fonte: <https://www.npgsql.org/efcore/mapping/full-text-search.html>.
- O lado de texto da consulta híbrida usa `WHERE search_vector @@ query`, que usa o GIN, e ordena por `ts_rank_cd` só os trechos que casaram.

### Filtros por documento e coleção junto com o índice vetorial

- No README da tag v0.8.7 (<https://github.com/pgvector/pgvector/tree/v0.8.7#filtering>): "With approximate indexes, filtering is applied *after* the index is scanned. If a condition matches 10% of rows, with HNSW and the default `hnsw.ef_search` of 40, only 4 rows will match on average."
  - **Sim, a pós-filtragem perde resultados** se nada for feito.
- **Buscas iterativas**, desde a 0.8.0: "automatically scan more of the index until enough results are found (or it reaches `hnsw.max_scan_tuples` or `ivfflat.max_probes`)".
  - `strict_order` mantém a ordem exata. `relaxed_order` dá recall melhor, mas pode trazer resultados levemente fora de ordem; para corrigir, use um CTE `MATERIALIZED` e `ORDER BY distance + 0` no PG 17+.
  - O limite padrão é `hnsw.max_scan_tuples = 20000`.
- **Padrão por versão:**
  - **0.8.x (Neon): desligada.**
  - **1.0.0 (Docker `pg18`): ligada como `strict_order`.** O código-fonte confirma: `int hnsw_iterative_scan = HNSW_ITERATIVE_SCAN_STRICT;` em `src/hnsw.c` (master). O CHANGELOG da 1.0.0, de 2026-12-08, diz "Enabled iterative index scans by default for HNSW". Fonte: <https://github.com/pgvector/pgvector/blob/master/CHANGELOG.md>.
- Outras estratégias do README, para quando o filtro casa poucas linhas:
  - índice B-tree na coluna de filtro (`document_id`, `collection_id`), que pode levar o planejador a uma busca **exata** sobre poucas linhas. Segundo o README, "Exact indexes work well for conditions that match a low percentage of rows";
  - índices parciais, quando há poucos valores distintos;
  - particionamento, quando há muitos valores.
  - Para o ConsultaDoc, coleções e documentos são criados pelo administrador em tempo de execução, então índices parciais por coleção não servem. B-tree mais busca iterativa é o suficiente.
- **Recomendação:**
  - Execute a consulta numa transação com `SET LOCAL hnsw.iterative_scan = strict_order;` e, se o escopo for pequeno, também `SET LOCAL hnsw.ef_search = 100;`. Assim o comportamento fica igual no Neon (0.8.7) e no Docker (1.0).
  - O `SET LOCAL` também funciona com o pooler do Neon (PgBouncer em modo transação). Já um parâmetro na connection string pode não sobreviver ao pooler; isso não foi verificado.
  - Crie índices B-tree em `document_id` e `collection_id`.
  - Não use filtro por distância no `WHERE` junto com `ORDER BY ... LIMIT`. Se precisar de um limiar de relevância para responder "não consta nos documentos", use um CTE `MATERIALIZED` e aplique o limiar fora dele. É a recomendação do README, ainda mais importante na 1.0.

## 5. Disponibilidade no Neon gratuito e no Testcontainers

**Neon**

Fonte: <https://neon.com/docs/extensions/pg-extensions>, atualizada em 2026-12-22.

- `vector` **0.8.7** em PG 14 a 19, `unaccent` 1.1 e `pg_trgm` 1.6.
- "`pgvector` is available on every Neon plan with no add-on or paid tier required." Fonte: <https://neon.com/docs/extensions/pgvector>.
- O Neon aceita PG 14 a 19, e o padrão de projetos novos é o **PG 18**. Fonte: <https://neon.com/docs/postgresql/postgres-version-policy>, atualizada em 2026-12-22.
- Limites do plano gratuito, segundo <https://neon.com/docs/introduction/plans> (atualizada em 2026-12-19):
  - 1 GB por projeto ou branch;
  - 100 CU-horas por mês;
  - autoscaling até 2 CU;
  - suspensão após 5 minutos ocioso, sem opção de desligar.
- O `maintenance_work_mem` padrão do Neon depende do tamanho da compute. Ele afeta o tempo de construção do HNSW, mas não impede a construção.

**Testcontainers / Docker**

- As tags `pgvector/pgvector:pgNN` apontam para o **1.0.0** desde 2026-12-08. As tags `0.8.7-pg18`, `0.8.7-pg17` etc. existem e foram publicadas em 2026-11-12. Fontes: Docker Hub API, consultada em 2026-12-23, e a seção Docker do README.
- A imagem é a oficial `postgres` com o pgvector acrescentado, então traz os módulos contrib, `unaccent` incluído. Isso foi inferido do README ("This adds pgvector to the Postgres image") e não testado.
- O Testcontainers.PostgreSql (última versão 4.17.0 no NuGet) recebe a imagem no construtor: `new PostgreSqlBuilder("pgvector/pgvector:0.8.7-pg18")`. Fonte: <https://dotnet.testcontainers.org/modules/postgres/>.
- **Recomendação:** fixe `pgvector/pgvector:0.8.7-pg18` para igualar o Neon. Quando o Neon passar ao 1.0, atualize os dois juntos.
- **Locale:** a imagem `postgres` usa `en_US.utf8` por padrão, e o locale do Neon não foi verificado. Um teste de tokenização (abaixo) detecta qualquer diferença.

## Pontos em aberto

- Tokenização real de "art. 5º", "NR-12", "NR 12" e "§ 2º" na configuração `pt_unaccent`, no Neon e no container. Teste sugerido:
  ```sql
  SELECT * FROM ts_debug('pt_unaccent', 'art. 5º da NR-12, § 2º');
  SELECT to_tsvector('pt_unaccent', 'art. 5º da NR-12') @@ websearch_to_tsquery('pt_unaccent', 'NR 12');
  ```
- Se as regras de normalização de siglas e artigos (opção b da seção 2) compensam, medido com algumas perguntas reais sobre os PDFs de exemplo.
- O valor de k e o número de candidatos só devem ser ajustados com um conjunto de avaliação. Sem ele, mantenha 60 e 20 a 50.
- O tamanho do índice HNSW por linha não está documentado. Meça com `pg_relation_size` depois de carregar os documentos de exemplo, para checar o limite de 1 GB.
- Não verifiquei se `ALTER DATABASE ... SET hnsw.iterative_scan` é permitido ao papel padrão do Neon. O `SET LOCAL` não depende disso.
