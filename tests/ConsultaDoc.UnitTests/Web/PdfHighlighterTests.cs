using ConsultaDoc.Web.Pdf;

namespace ConsultaDoc.UnitTests.Web;

/// <summary>Onde o trecho citado está no texto da página, como o PDF.js o entrega: em pedaços soltos.</summary>
public sealed class PdfHighlighterTests
{
    private static string[] Destacar(string trecho, params string[] pagina) =>
        [.. PdfHighlighter.Find(pagina, trecho).Select(r => pagina[r.Item][r.Start..r.End])];

    [Fact]
    public void Destaca_o_trecho_dentro_de_um_pedaco_maior() =>
        Assert.Equal(["O backup diário roda sempre à noite"],
            Destacar("O backup diário roda sempre à noite.", "Antes disso. O backup diário roda sempre à noite. Depois, nada."));

    [Fact]
    public void O_trecho_continua_de_um_pedaco_para_o_outro() =>
        Assert.Equal(["O backup diário roda", "sempre à noite"],
            Destacar("O backup diário roda sempre à noite.", "Capítulo 1", "O backup diário roda", "", "sempre à noite.", "Capítulo 2"));

    [Fact]
    public void Ignora_a_hifenizacao_que_a_ingestao_juntou() =>
        Assert.Equal(["reiniciado a cada atuali", "zação de segurança"],
            Destacar("reiniciado a cada atualização de segurança", "reiniciado a cada atuali-", "zação de segurança"));

    // A ingestão normaliza o texto; a página pode trazer o acento separado da letra, e traz "º" e "ª" como estão.
    [Fact]
    public void Acha_o_trecho_com_acentos_decompostos_e_ordinais_na_pagina() =>
        Assert.Equal(["configurac\u0327a\u0303o do 1º servic\u0327o"],
            Destacar("configuração do 1o serviço", "A configurac\u0327a\u0303o do 1º servic\u0327o."));

    [Fact]
    public void Acha_os_blocos_mesmo_em_outra_ordem_na_pagina() =>
        Assert.Equal(["A segunda coluna descreve o restauro", "A primeira coluna explica o servidor"],
            Destacar("A primeira coluna explica o servidor\n\nA segunda coluna descreve o restauro",
                "A segunda coluna descreve o restauro", "Rodapé da página", "A primeira coluna explica o servidor"));

    [Fact]
    public void Palavras_soltas_em_comum_nao_sao_destacadas() =>
        Assert.Empty(Destacar("O backup diário roda sempre à noite.", "O backup", "diário", "é importante, sempre."));

    [Fact]
    public void Trecho_curto_e_destacado_inteiro() =>
        Assert.Equal(["Fim do manual"], Destacar("Fim do manual.", "Este é o fim. Fim do manual."));

    [Theory]
    [InlineData("")]
    [InlineData("—")]
    public void Trecho_sem_letras_nao_destaca_nada(string trecho) => Assert.Empty(Destacar(trecho, "Página — com texto"));
}
