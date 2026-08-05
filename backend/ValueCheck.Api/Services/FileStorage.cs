using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace ValueCheck.Api.Services;

public sealed class FileStorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Azure Blob Storage connection string. When empty, files are written to <see cref="LocalPath"/>.</summary>
    public string? BlobConnectionString { get; set; }

    public string ContainerName { get; set; } = "valuecheck";

    public string LocalPath { get; set; } = "storage";
}

public interface IFileStorage
{
    /// <summary>Persists bytes and returns a location string (blob URI or local path).</summary>
    Task<string> SaveAsync(string category, string fileName, byte[] content, string contentType, CancellationToken ct = default);
}

/// <summary>
/// Persists uploaded source files and generated output CSVs. Uses Azure Blob Storage when a
/// connection string is configured, otherwise falls back to the local filesystem so the POC
/// runs with zero Azure dependencies.
/// </summary>
public sealed class FileStorage : IFileStorage
{
    private readonly FileStorageOptions _options;
    private readonly ILogger<FileStorage> _logger;

    public FileStorage(Microsoft.Extensions.Options.IOptions<FileStorageOptions> options, ILogger<FileStorage> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> SaveAsync(string category, string fileName, byte[] content, string contentType, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_options.BlobConnectionString))
        {
            try
            {
                var container = new BlobContainerClient(_options.BlobConnectionString, _options.ContainerName);
                await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
                var blob = container.GetBlobClient($"{category}/{fileName}");
                using var stream = new MemoryStream(content);
                await blob.UploadAsync(stream, new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
                }, ct);
                return blob.Uri.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Blob upload failed; falling back to local storage.");
            }
        }

        var dir = Path.Combine(_options.LocalPath, category);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName);
        await File.WriteAllBytesAsync(path, content, ct);
        return path;
    }
}
