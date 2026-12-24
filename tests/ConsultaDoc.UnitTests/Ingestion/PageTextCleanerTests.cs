using ConsultaDoc.Application.Ingestion;

namespace ConsultaDoc.UnitTests.Ingestion;

/// <summary>Limpeza do texto extraído de uma página: NFKC, hifenização de fim de linha e espaços.</summary>
public sealed class PageTextCleanerTests
{
    [Fact]
    public void Desfaz_ligaduras_e_junta_acentos_separados() =>
        Assert.Equal("eficiência fina", PageTextCleaner.Clean("e\uFB01cie\u0302ncia \uFB01na"));

    [Theory]
    [InlineData("a informa-\nção consta", "a informação consta")]
    [InlineData("a informa- \n  ção consta", "a informação consta")]
    [InlineData("a informa-\r\nção consta", "a informação consta")]
    public void Junta_a_palavra_hifenizada_no_fim_da_linha(string bruto, string limpo) =>
        Assert.Equal(limpo, PageTextCleaner.Clean(bruto));

    [Theory]
    [InlineData("a norma NR-\n12 vale", "a norma NR-\n12 vale")]
    [InlineData("eixo Rio-\nSão Paulo", "eixo Rio-\nSão Paulo")]
    [InlineData("guarda-chuva", "guarda-chuva")]
    public void Mantem_o_hifen_quando_a_linha_seguinte_nao_comeca_com_minuscula(string bruto, string limpo) =>
        Assert.Equal(limpo, PageTextCleaner.Clean(bruto));

    [Fact]
    public void Une_espacos_e_linhas_em_branco_repetidos() =>
        Assert.Equal("Um título\n\nO texto\nsegue aqui.",
            PageTextCleaner.Clean("  Um \t título  \n \n\n\n  O   texto\u00A0 \nsegue aqui. \n\n"));

    [Fact]
    public void Remove_caracteres_que_o_banco_nao_aceita() =>
        Assert.Equal("texto legível", PageTextCleaner.Clean("tex\0to\uD800 legível\u0007"));
}
