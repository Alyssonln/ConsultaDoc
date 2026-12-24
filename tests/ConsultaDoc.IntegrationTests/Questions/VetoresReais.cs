using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ConsultaDoc.IntegrationTests.Questions;

/// <summary>
/// Um documento e uma pergunta com os vetores do gemini-embedding-2, gravados uma vez em <c>vetores-reais.json</c>.
/// Todas as páginas falam de normas parecidas com a da pergunta; a certa cita a sigla de passagem, em outro assunto.
/// </summary>
internal static class VetoresReais
{
    public const string Titulo = "Manual da oficina";
    public const string Pergunta = "O que a NR-12 exige?";
    public const string TrechoCerto = "maquina de cafe";

    public static readonly string[][] Paginas =
    [
        ["A NR-10 exige medidas de controle do risco eletrico em toda instalacao.", "O trabalhador autorizado precisa de treinamento de seguranca."],
        ["A NR-35 exige planejamento e supervisao em todo trabalho em altura.", "O cinto de seguranca e obrigatorio acima de dois metros."],
        ["A NR-33 exige permissao de entrada para os espacos confinados.", "Um vigia acompanha o trabalho do lado de fora."],
        ["A NR-6 exige que a empresa forneca o equipamento de protecao individual.", "O empregado deve usar, guardar e conservar o equipamento."],
        ["A NR-23 exige saidas de emergencia sinalizadas e desobstruidas.", "Os extintores passam por inspecao todos os meses."],
        ["A NR-17 exige a avaliacao ergonomica dos postos de trabalho.", "A altura da bancada precisa ser ajustavel."],
        ["A NR-5 exige a constituicao de uma comissao de prevencao de acidentes.", "Os membros sao eleitos e recebem treinamento."],
        ["A NR-7 exige um programa de controle medico de saude ocupacional.", "Os exames sao feitos na admissao e a cada ano."],
        ["A NR-20 exige cuidados com liquidos inflamaveis e combustiveis.", "O tanque precisa de bacia de contencao e aterramento."],
        ["A NR-18 exige protecao coletiva nas obras e canteiros.", "Os andaimes sao conferidos antes de cada turno."],
        ["A NR-13 exige inspecao periodica de caldeiras e vasos de pressao.", "O prontuario de cada vaso fica no arquivo tecnico."],
        ["A NR-11 exige cuidado no transporte e na movimentacao de cargas.", "O operador da empilhadeira leva um cartao de identificacao."],
        ["A copa abre das sete as dezoito horas e cada setor traz o proprio copo.", "A maquina de cafe foi trocada em maio, ja conforme a NR 12, e aceita moedas.",
         "O cardapio da semana fica no mural, ao lado da geladeira.", "Aos sabados a copa fecha ao meio-dia e a limpeza troca as toalhas."],
    ];

    private static string Arquivo([CallerFilePath] string aqui = "") => Path.Combine(Path.GetDirectoryName(aqui)!, "vetores-reais.json");

    public static bool Gravados => File.Exists(Arquivo());

    public static Dictionary<string, float[]> Ler() =>
        JsonSerializer.Deserialize<Dictionary<string, byte[]>>(File.ReadAllBytes(Arquivo()))!
            .ToDictionary(item => item.Key, item => MemoryMarshal.Cast<byte, float>(item.Value).ToArray());

    /// <summary>Cada vetor vai como float32 em base64: um quarto do tamanho dos números por extenso.</summary>
    public static void Gravar(IEnumerable<(string Entrada, float[] Vetor)> vetores) =>
        File.WriteAllText(Arquivo(), JsonSerializer.Serialize(
            vetores.ToDictionary(v => v.Entrada, v => MemoryMarshal.AsBytes(v.Vetor.AsSpan()).ToArray()),
            new JsonSerializerOptions { WriteIndented = true }));
}
