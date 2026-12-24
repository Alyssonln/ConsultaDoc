# ConsultaDoc

Base de conhecimento pessoal: o dono alimenta a base com PDFs e qualquer visitante faz perguntas sobre eles, recebendo respostas com citação da fonte.

## Base

**Documento** (`Document`):
Um arquivo PDF com texto enviado à base, com seu status de processamento. O PDF original é guardado.
_Evite_: arquivo, fonte

**Status do documento**:
A situação de um documento na base: Processando (fora da busca, com progresso), Pronto (pesquisável) ou Erro (com o motivo). Um documento Pronto vetorizado com outro modelo de embedding aparece como Precisa reprocessar.
_Evite_: estado, situação

**Reprocessar**:
Refazer a divisão em trechos e os vetores de um documento a partir do PDF guardado, por ação do Administrador.
_Evite_: reindexar, reimportar

**Coleção** (`Collection`):
Um agrupamento de documentos por assunto. Um documento pertence a no máximo uma coleção; excluir a coleção deixa seus documentos sem coleção.
_Evite_: pasta, tag, categoria

**Trecho** (`Chunk`):
Um pedaço contíguo do texto de um documento, com a página de onde saiu, que é a unidade de busca.
_Evite_: fragmento, passagem, chunk (em texto para humanos)

**Sobreposição**:
O texto repetido entre o fim de um trecho e o início do seguinte, na mesma página, para que nenhuma frase perca o contexto.
_Evite_: overlap, janela

## Pergunta

**Pergunta**:
Uma consulta independente em linguagem natural, sem contexto de perguntas anteriores, feita sobre exatamente um escopo.
_Evite_: chat, conversa, mensagem

**Escopo**:
O alvo de uma pergunta: todos os documentos, uma coleção ou um documento.
_Evite_: filtro, contexto

**Busca híbrida**:
A procura dos trechos de uma pergunta por significado (proximidade dos vetores) e por palavra-chave (termos em comum), com as duas ordens fundidas numa só.
_Evite_: busca semântica, busca textual

**Pergunta sugerida** (`SuggestedQuestion`):
Uma pergunta pronta, mantida pelo Administrador, oferecida ao Visitante na tela inicial para mostrar o que a base sabe responder.
_Evite_: exemplo, atalho, FAQ

**Resposta** (`Answer`):
O texto gerado a partir apenas dos trechos encontrados, acompanhado das citações, ou a declaração de que a informação não consta nos documentos ou de que o escopo não tem documentos prontos.

**Citação** (`Citation`):
A referência de uma resposta a um trecho: documento, página e texto original do trecho.
_Evite_: fonte, referência

## Papéis

**Administrador**:
O dono da base, o único que pode enviar e excluir documentos e criar, editar ou excluir coleções, e que mantém as perguntas sugeridas.
_Evite_: admin, dono, usuário

**Visitante**:
Quem usa a demo pública sem a chave de administrador: só consulta a base e faz perguntas.
_Evite_: usuário, convidado
