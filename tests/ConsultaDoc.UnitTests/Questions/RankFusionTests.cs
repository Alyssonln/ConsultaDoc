using ConsultaDoc.Application.Questions;

namespace ConsultaDoc.UnitTests.Questions;

/// <summary>Fusão RRF e limite por documento. Um trecho é "A1": o documento e a página.</summary>
public sealed class RankFusionTests
{
    private static List<FoundChunk> Trechos(string nomes) => [.. nomes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(nome => new FoundChunk(Id(nome), Id(nome[..1]), nome[..1], int.Parse(nome[1..]), nome))];

    private static Guid Id(string nome) => new(nome.PadRight(16).Select(c => (byte)c).ToArray());

    private static string Fundir(string significado, string palavraChave, int trechos = 8, int porDocumento = 5) =>
        string.Join(' ', RankFusion.Fuse(Trechos(significado), Trechos(palavraChave),
            new SearchOptions { TrechosPorPergunta = trechos, MaximoPorDocumento = porDocumento }).Select(c => c.Text));

    [Fact]
    public void Quem_aparece_nos_dois_lados_passa_na_frente() =>
        // C1: 1/63 + 1/62 = 0,0320; A1 e D1: 1/61 = 0,0164.
        Assert.Equal("C1 A1 D1 B1", Fundir("A1 B1 C1", "D1 C1"));

    [Fact]
    public void O_k_decide_entre_uma_posicao_otima_e_duas_medianas()
    {
        // k=60: B1 = 2/63 ganha de A1 = 1/61. k=0: A1 = 1 ganha de B1 = 2/3.
        Assert.Equal("B1", Primeiro(k: 60));
        Assert.Equal("A1", Primeiro(k: 0));

        static string Primeiro(int k) => RankFusion.Fuse(
            Trechos("A1 C1 B1"), Trechos("D1 E1 B1"), new SearchOptions { KDoRrf = k })[0].Text;
    }

    [Fact]
    public void No_empate_vem_primeiro_o_mais_proximo_por_significado()
    {
        Assert.Equal("A1 B1", Fundir("A1 B1", "B1 A1"));
        Assert.Equal("A1 B1 C1 D1", Fundir("A1 C1", "B1 D1"));
    }

    [Fact]
    public void Funciona_com_um_lado_vazio()
    {
        Assert.Equal("A1 B1", Fundir("A1 B1", ""));
        Assert.Equal("A1 B1", Fundir("", "A1 B1"));
        Assert.Equal("", Fundir("", ""));
    }

    [Fact]
    public void As_vagas_alem_do_limite_vao_para_o_proximo_documento() =>
        Assert.Equal("A1 A2 A3 A4 A5 B1 C1 B2", Fundir("A1 A2 A3 A4 A5 A6 A7 A8 B1 C1 B2 B3", ""));

    [Fact]
    public void O_limite_vale_mesmo_se_sobram_vagas() =>
        Assert.Equal("A1 A2 A3 A4 A5 B1", Fundir("A1 A2 A3 A4 A5 A6 A7 A8 B1", ""));

    [Fact]
    public void Com_um_so_documento_com_candidatos_o_limite_nao_se_aplica() =>
        Assert.Equal("A1 A2 A3 A4 A5 A6 A7 A8", Fundir("A1 A2 A3 A4 A5 A6 A7 A8 A9", "A1"));

    [Fact]
    public void Os_limites_vem_da_configuracao() =>
        Assert.Equal("A1 B1 C1", Fundir("A1 A2 B1 B2 C1 D1", "", trechos: 3, porDocumento: 1));
}
