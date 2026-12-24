using ConsultaDoc.Application.Ingestion;

namespace ConsultaDoc.UnitTests.Ingestion;

/// <summary>A mesma regra vale para o trecho e para a pergunta: o que importa é os dois lados darem o mesmo termo.</summary>
public sealed class TermNormalizerTests
{
    [Theory]
    [InlineData("Conforme o art. 5", "conforme o artigo 5")]
    [InlineData("Art. 5", "artigo 5")]
    [InlineData("ART.5", "artigo 5")]
    [InlineData("art 5", "artigo 5")]
    [InlineData("os arts. 5 e 6", "os artigo 5 e 6")]
    public void Art_e_arts_viram_artigo(string texto, string normalizado) =>
        Assert.Equal(normalizado, TermNormalizer.Normalize(texto));

    [Theory]
    [InlineData("a arte 5")]
    [InlineData("o smart 5")]
    [InlineData("state of the art")]
    public void Nao_confunde_outras_palavras_com_art(string texto) =>
        Assert.Equal(texto.ToLowerInvariant(), TermNormalizer.Normalize(texto));

    [Theory]
    [InlineData("artigo 5º", "artigo 5")]
    [InlineData("a 3ª turma", "a 3 turma")]
    [InlineData("§ 2º", "§ 2")]
    [InlineData("Lei nº 8.666", "lei 8.666")]
    [InlineData("Lei Nº8.666", "lei 8.666")]
    [InlineData("Lei n.º 8.666", "lei 8.666")]
    [InlineData("Lei n° 8.666", "lei 8.666")]
    public void Os_ordinais_e_o_nº_saem(string texto, string normalizado) =>
        Assert.Equal(normalizado, TermNormalizer.Normalize(texto));

    // A limpeza do PDF (NFKC) já trocou "º" por "o" e "ª" por "a" no texto do trecho.
    [Theory]
    [InlineData("art. 5º", "artigo 5")]
    [InlineData("a 3ª turma", "a 3 turma")]
    [InlineData("Lei nº 8.666", "lei 8.666")]
    public void O_trecho_ja_limpo_da_o_mesmo_que_a_pergunta(string texto, string normalizado) =>
        Assert.Equal(normalizado, TermNormalizer.Normalize(PageTextCleaner.Clean(texto)));

    [Theory]
    [InlineData("NR-12", "nr12")]
    [InlineData("NR 12", "nr12")]
    [InlineData("NR12", "nr12")]
    [InlineData("nr-12", "nr12")]
    [InlineData("nr 12", "nr12")]
    [InlineData("NR\u201112", "nr12")] // hífen que não quebra a linha
    [InlineData("NR\u201312", "nr12")] // travessão curto
    [InlineData("a norma NR-\n12 vale", "a norma nr12 vale")]
    [InlineData("ISO 9001 e GPT-4o", "iso9001 e gpt4o")]
    [InlineData("a NR-12A", "a nr12a")]
    [InlineData("a NR - 12", "a nr12")]
    [InlineData("NR-10/NR-12", "nr10 nr12")] // com a barra, o full-text leria um nome de arquivo
    public void Sigla_e_numero_viram_um_termo_so(string texto, string normalizado) =>
        Assert.Equal(normalizado, TermNormalizer.Normalize(texto));

    [Theory]
    [InlineData("O que é a iso 9001?", "o que é a iso 9001? iso9001")]
    [InlineData("O que é a ISO 9001?", "o que é a iso9001?")]
    [InlineData("O que é RAG?", "o que é rag?")]
    public void A_pergunta_ganha_a_forma_junta_da_sigla_em_minusculas(string pergunta, string normalizada) =>
        Assert.Equal(normalizada, TermNormalizer.NormalizeQuestion(pergunta));

    [Theory]
    [InlineData("O que a NR-12 e o GPT-4o exigem no artigo 5 de 2024?", "nr12 gpt4o")]
    [InlineData("o que diz a iso 9001?", "iso9001")]
    [InlineData("O que é RAG?", "")]
    public void Os_codigos_misturam_letras_e_numeros(string pergunta, string codigos) =>
        Assert.Equal(codigos, string.Join(' ', TermNormalizer.FindCodes(TermNormalizer.NormalizeQuestion(pergunta))));

    [Theory]
    [InlineData("em 2024")]
    [InlineData("EM 2024")]
    [InlineData("a Lei 8.666")]
    [InlineData("a iso 9001")]
    [InlineData("A LEI 8.666")]
    [InlineData("página 12")]
    [InlineData("de 5 a 10")]
    [InlineData("guarda-chuva")]
    [InlineData("custa - 12 reais")]
    public void Palavra_comum_nao_se_junta_ao_numero(string texto) =>
        Assert.Equal(texto.ToLowerInvariant(), TermNormalizer.Normalize(texto));
}
