using ConsultaDoc.Application.Questions;

namespace ConsultaDoc.UnitTests.Questions;

/// <summary>A validação dos marcadores [n] que o LLM escreveu e a renumeração pela primeira aparição.</summary>
public sealed class CitationMarkersTests
{
    private static void Verificar(string original, string texto, params int[] citados)
    {
        var resultado = CitationMarkers.Resolve(original, sourceCount: 8);

        Assert.Equal(texto, resultado.Text);
        Assert.Equal(citados, resultado.CitedSources);
    }

    [Fact]
    public void Renumera_pela_ordem_da_primeira_aparicao() =>
        Verificar("O prazo é de 30 dias [3]. A multa é de 2% [7].", "O prazo é de 30 dias [1]. A multa é de 2% [2].", 3, 7);

    [Fact]
    public void Um_marcador_repetido_mantem_o_numero() =>
        Verificar("Um [5]. Dois [2]. Três [5].", "Um [1]. Dois [2]. Três [1].", 5, 2);

    [Theory]
    [InlineData("O prazo é de 30 dias [9].", "O prazo é de 30 dias.")]
    [InlineData("O prazo [0] é de 30 dias.", "O prazo é de 30 dias.")]
    [InlineData("[12] O prazo é de 30 dias.", "O prazo é de 30 dias.")]
    [InlineData("Prazos:\n\n- [12] 30 dias\n- 60 dias [99999999999]", "Prazos:\n\n- 30 dias\n- 60 dias")]
    public void Remove_marcador_fora_do_intervalo_sem_deixar_espaco_sobrando(string original, string texto) =>
        Verificar(original, texto);

    [Fact]
    public void Marcador_invalido_nao_gasta_numero() =>
        Verificar("Um [9]. Dois [8][10]. Três [1].", "Um. Dois [1]. Três [2].", 8, 1);

    [Fact]
    public void Com_menos_trechos_enviados_o_intervalo_diminui()
    {
        var resultado = CitationMarkers.Resolve("Um [2]. Dois [3].", sourceCount: 2);

        Assert.Equal("Um [1]. Dois.", resultado.Text);
        Assert.Equal([2], resultado.CitedSources);
    }

    [Fact]
    public void Varios_numeros_no_mesmo_marcador_viram_marcadores_separados() =>
        Verificar("O prazo é de 30 dias [4, 9, 2].", "O prazo é de 30 dias [1][2].", 4, 2);

    [Theory]
    [InlineData("O prazo é de 30 dias.")]
    [InlineData("Use a lista [a] e o vetor [].")]
    public void Resposta_sem_marcador_fica_igual_e_sem_citacoes(string original) =>
        Verificar(original, original);
}
