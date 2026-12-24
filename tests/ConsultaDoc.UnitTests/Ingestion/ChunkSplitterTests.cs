using ConsultaDoc.Application.Ingestion;

namespace ConsultaDoc.UnitTests.Ingestion;

/// <summary>Divisão em trechos: até 1.500 caracteres, sobreposição de até 225, cada trecho numa só página.</summary>
public sealed class ChunkSplitterTests
{
    private static readonly ChunkingOptions Padrao = new();

    private static List<ChunkDraft> Dividir(params string[] paginas) =>
        [.. paginas.SelectMany((texto, i) => ChunkSplitter.Split(new PageText(i + 1, texto), Padrao))];

    /// <summary>Uma frase com exatamente esse tamanho, começando em maiúscula e terminando em ponto.</summary>
    private static string Frase(int tamanho, char letra = 'a')
    {
        var palavras = string.Concat(Enumerable.Repeat(new string(letra, 7) + " ", tamanho / 8 + 1));
        return char.ToUpperInvariant(letra) + palavras[1..(tamanho - 2)] + letra + ".";
    }

    [Fact]
    public void Pagina_que_cabe_no_maximo_vira_um_trecho()
    {
        var texto = Frase(1500);

        var trecho = Assert.Single(Dividir(texto));

        Assert.Equal(new ChunkDraft(1, 0, texto), trecho);
    }

    [Fact]
    public void Nenhum_trecho_cruza_paginas_e_a_ordem_recomeca_em_cada_uma()
    {
        var trechos = Dividir(
            Frase(1000, 'a') + "\n\n" + Frase(1000, 'b'),
            Frase(100, 'c'));

        Assert.Equal([(1, 0), (1, 1), (2, 0)], trechos.Select(t => (t.Page, t.Order)));
        Assert.DoesNotContain("ccc", trechos[1].Text);
        Assert.Equal(Frase(100, 'c'), trechos[2].Text);
    }

    [Fact]
    public void Prefere_cortar_entre_paragrafos()
    {
        var primeiro = Frase(300, 'a') + " " + Frase(600, 'b');
        var segundo = Frase(300, 'c') + " " + Frase(600, 'd');

        var trechos = Dividir(primeiro + "\n\n" + segundo);

        Assert.Equal([primeiro, segundo], trechos.Select(t => t.Text));
    }

    [Fact]
    public void Sem_paragrafo_corta_entre_frases_e_repete_a_ultima_frase_inteira()
    {
        var trechos = Dividir($"{Frase(1200, 'a')} {Frase(200, 'b')} {Frase(900, 'c')}");

        Assert.Equal(
            [$"{Frase(1200, 'a')} {Frase(200, 'b')}", $"{Frase(200, 'b')} {Frase(900, 'c')}"],
            trechos.Select(t => t.Text));
    }

    [Fact]
    public void Frase_maior_que_a_sobreposicao_maxima_nao_se_repete()
    {
        var trechos = Dividir($"{Frase(1100, 'a')} {Frase(226, 'b')} {Frase(900, 'c')}");

        Assert.Equal(
            [$"{Frase(1100, 'a')} {Frase(226, 'b')}", Frase(900, 'c')],
            trechos.Select(t => t.Text));
    }

    [Fact]
    public void Sem_frase_corta_entre_palavras()
    {
        var texto = Frase(2600);

        var trechos = Dividir(texto);

        Assert.All(trechos, t => Assert.InRange(t.Text.Length, 1, 1500));
        Assert.Equal(texto, string.Join(" ", trechos.Select(t => t.Text)));
    }

    [Fact]
    public void Abreviacao_seguida_de_numero_nao_termina_frase()
    {
        // O ponto de "art. 5" cai antes do limite, mas o corte bom é o fim da frase anterior.
        var trechos = Dividir($"{Frase(1300, 'a')} Conforme o art. 5 {Frase(900, 'b')}");

        Assert.Equal(Frase(1300, 'a'), trechos[0].Text);
        Assert.StartsWith("Conforme o art. 5", trechos[1].Text);
    }

    [Theory]
    [InlineData(374, 1)]
    [InlineData(375, 2)]
    public void Resto_de_pagina_com_menos_de_375_caracteres_se_junta_ao_trecho_anterior(int resto, int trechosEsperados)
    {
        var trechos = Dividir(Frase(1400, 'a') + "\n\n" + Frase(resto, 'b'));

        Assert.Equal(trechosEsperados, trechos.Count);
        Assert.EndsWith(Frase(resto, 'b'), trechos[^1].Text);
    }

    [Theory]
    [InlineData(49, 0)]
    [InlineData(50, 1)]
    public void Pagina_com_menos_de_50_caracteres_nao_gera_trecho(int tamanho, int trechosEsperados) =>
        Assert.Equal(trechosEsperados, Dividir(Frase(tamanho)).Count);

    [Fact]
    public void Palavra_maior_que_o_maximo_nao_trava_a_divisao()
    {
        var trechos = Dividir(new string('x', 4000));

        Assert.Equal(4000, trechos.Sum(t => t.Text.Length));
    }

    [Fact]
    public void Os_parametros_vem_da_configuracao()
    {
        var opcoes = new ChunkingOptions { TamanhoMaximo = 100, SobreposicaoMaxima = 0, MinimoDoResto = 10, MinimoDaPagina = 5 };

        var trechos = ChunkSplitter.Split(new PageText(7, $"{Frase(80, 'a')} {Frase(80, 'b')}"), opcoes);

        Assert.Equal([new ChunkDraft(7, 0, Frase(80, 'a')), new ChunkDraft(7, 1, Frase(80, 'b'))], trechos);
    }
}
