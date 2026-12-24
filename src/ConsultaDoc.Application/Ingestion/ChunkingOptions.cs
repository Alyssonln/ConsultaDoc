namespace ConsultaDoc.Application.Ingestion;

/// <summary>
/// Parâmetros da divisão em trechos, em caracteres (cerca de 4 por token em português).
/// Valores novos valem só para documentos enviados ou reprocessados depois.
/// </summary>
public sealed class ChunkingOptions
{
    public const string Section = "Ingestao:Trechos";

    public int TamanhoMaximo { get; set; } = 1500;

    /// <summary>A sobreposição sempre começa no início de uma frase.</summary>
    public int SobreposicaoMaxima { get; set; } = 225;

    /// <summary>Um resto de página menor que isso se junta ao trecho anterior, mesmo passando do máximo.</summary>
    public int MinimoDoResto { get; set; } = 375;

    /// <summary>Uma página com menos texto que isso não gera trecho.</summary>
    public int MinimoDaPagina { get; set; } = 50;

    public bool IsValid =>
        TamanhoMaximo > 0
        && SobreposicaoMaxima >= 0 && SobreposicaoMaxima < TamanhoMaximo
        && MinimoDoResto >= 0 && MinimoDoResto < TamanhoMaximo
        && MinimoDaPagina >= 0;
}
