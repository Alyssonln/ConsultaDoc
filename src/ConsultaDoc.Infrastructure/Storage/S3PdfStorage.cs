using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using ConsultaDoc.Application.Documents;
using Microsoft.Extensions.Options;

namespace ConsultaDoc.Infrastructure.Storage;

internal sealed class S3PdfStorage(IOptions<StorageOptions> options) : IPdfStorage, IDisposable
{
    // O PDF.js pede uma URL nova a cada parte que baixa; o prazo serve a quem lê o PDF em outra aba.
    private static readonly TimeSpan DownloadUrlLifetime = TimeSpan.FromHours(1);

    private readonly Lazy<AmazonS3Client> _client = new(() => CreateClient(options.Value));

    private string Bucket => options.Value.Bucket;

    public async Task SaveAsync(string key, Stream pdf, CancellationToken ct) =>
        await _client.Value.PutObjectAsync(new PutObjectRequest
        {
            BucketName = Bucket,
            Key = key,
            InputStream = pdf,
            AutoCloseStream = false,
            ContentType = "application/pdf",
        }, ct);

    public async Task<Stream> OpenAsync(string key, CancellationToken ct)
    {
        using var response = await _client.Value.GetObjectAsync(Bucket, key, ct);

        // O PdfPig precisa de seek, que a resposta HTTP não tem. Em disco, o PDF não pesa na memória.
        var file = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose,
        });
        try
        {
            await response.ResponseStream.CopyToAsync(file, ct);
            file.Position = 0;
            return file;
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    public Task<string> CreateDownloadUrlAsync(string key) =>
        _client.Value.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow + DownloadUrlLifetime,
            // O padrão é HTTPS, mesmo com um endpoint HTTP (o MinIO local).
            Protocol = options.Value.Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTP : Protocol.HTTPS,
        });

    public async Task DeleteAsync(string key, CancellationToken ct) =>
        await _client.Value.DeleteObjectAsync(Bucket, key, ct);

    public async Task EnsureBucketAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!await AmazonS3Util.DoesS3BucketExistV2Async(_client.Value, Bucket))
            await _client.Value.PutBucketAsync(Bucket, ct);
    }

    private static AmazonS3Client CreateClient(StorageOptions options) => new(
        new BasicAWSCredentials(options.AccessKey, options.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = options.Endpoint,
            AuthenticationRegion = options.Region,
            ForcePathStyle = true,
            // Os checksums que o SDK v4 envia por padrão não são aceitos por todo serviço compatível com S3.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });

    public void Dispose()
    {
        if (_client.IsValueCreated)
            _client.Value.Dispose();
    }
}
