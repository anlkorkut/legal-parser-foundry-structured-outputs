using Microsoft.AspNetCore.Mvc;
using ValueCheck.Api.Models;
using ValueCheck.Api.Services;

namespace ValueCheck.Api.Controllers;

[ApiController]
[Route("api/files")]
public sealed class FilesController : ControllerBase
{
    private static readonly string[] AllowedExtensions = { ".csv", ".xlsx" };
    private const long MaxFileBytes = 25 * 1024 * 1024; // 25 MB
    private const int PreviewRowCount = 20;

    private readonly ISpreadsheetService _spreadsheet;
    private readonly IColumnDetector _columnDetector;
    private readonly IFileStorage _storage;
    private readonly InMemoryStore _store;
    private readonly ILogger<FilesController> _logger;

    public FilesController(
        ISpreadsheetService spreadsheet,
        IColumnDetector columnDetector,
        IFileStorage storage,
        InMemoryStore store,
        ILogger<FilesController> logger)
    {
        _spreadsheet = spreadsheet;
        _columnDetector = columnDetector;
        _storage = storage;
        _store = store;
        _logger = logger;
    }

    /// <summary>Uploads a CSV/XLSX file, parses it, stores it, and returns columns + a small preview.</summary>
    [HttpPost("upload")]
    [RequestSizeLimit(MaxFileBytes)]
    public async Task<ActionResult<UploadResponse>> Upload(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "No file was provided." });
        }

        if (file.Length > MaxFileBytes)
        {
            return BadRequest(new { error = "File exceeds the 25 MB demo limit." });
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
        {
            return BadRequest(new { error = "Only .csv and .xlsx files are accepted." });
        }

        byte[] content;
        await using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, ct);
            content = ms.ToArray();
        }

        SpreadsheetData data;
        try
        {
            data = _spreadsheet.Read(content, file.FileName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse uploaded file {FileName}", file.FileName);
            return BadRequest(new { error = $"The file could not be read: {ex.Message}" });
        }

        if (data.Columns.Count == 0)
        {
            return BadRequest(new { error = "The file appears to be empty or has no header row." });
        }

        var fileId = Guid.NewGuid().ToString("N");
        var fileType = ext == ".csv" ? "csv" : "xlsx";

        _store.AddFile(new UploadedFile
        {
            FileId = fileId,
            FileName = file.FileName,
            FileType = fileType,
            Content = content,
            Data = data,
        });

        try
        {
            await _storage.SaveAsync("uploads", $"{fileId}_{file.FileName}", content, file.ContentType ?? "application/octet-stream", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not persist uploaded file to storage.");
        }

        return Ok(new UploadResponse
        {
            FileId = fileId,
            FileName = file.FileName,
            FileType = fileType,
            RowCount = data.RowCount,
            Columns = data.Columns,
            PreviewRows = data.Rows.Take(PreviewRowCount).ToList(),
        });
    }

    /// <summary>Detects the legal-description column and reports output-column coverage.</summary>
    [HttpPost("analyze-columns")]
    public ActionResult<AnalyzeColumnsResponse> AnalyzeColumns([FromBody] AnalyzeColumnsRequest request)
    {
        if (!_store.TryGetFile(request.FileId, out var file))
        {
            return NotFound(new { error = "Unknown fileId. Upload the file again." });
        }

        return Ok(_columnDetector.Analyze(request.FileId, file.Data));
    }
}
