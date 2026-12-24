namespace ConsultaDoc.Domain;

/// <summary>Status do documento, com os nomes do glossário.</summary>
public enum DocumentStatus
{
    /// <summary>Fora da busca até terminar.</summary>
    Processando,

    /// <summary>Pesquisável.</summary>
    Pronto,

    /// <summary>Falhou; o motivo fica no documento.</summary>
    Erro,
}
