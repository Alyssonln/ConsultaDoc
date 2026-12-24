namespace ConsultaDoc.Infrastructure.Storage;

/// <summary>Qualquer serviço compatível com S3: MinIO localmente, Neon Object Storage em produção.</summary>
internal sealed class StorageOptions
{
    public const string Section = "Storage";

    public string Endpoint { get; set; } = "";
    public string Region { get; set; } = "us-east-1";
    public string Bucket { get; set; } = "";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
}
