using Microsoft.AspNetCore.Mvc;
using ValueCheck.Api.Models;
using ValueCheck.Api.Services;

namespace ValueCheck.Api.Controllers;

[ApiController]
[Route("api/parse")]
public sealed class ParseController : ControllerBase
{
    private const int MaxPreviewRows = 100;

    private readonly IParseOrchestrator _orchestrator;
    private readonly InMemoryStore _store;
    private readonly ILogger<ParseController> _logger;

    public ParseController(IParseOrchestrator orchestrator, InMemoryStore store, ILogger<ParseController> logger)
    {
        _orchestrator = orchestrator;
        _store = store;
        _logger = logger;
    }

    /// <summary>Starts a parse job and returns immediately; poll the status endpoint for live progress.</summary>
    [HttpPost]
    public ActionResult<ParseStartResponse> Parse([FromBody] ParseRequest request)
    {
        if (!_store.TryGetFile(request.FileId, out var file))
        {
            return NotFound(new { error = "Unknown fileId. Upload the file again." });
        }

        if (string.IsNullOrWhiteSpace(request.LegalDescriptionColumn) ||
            !file.Data.Columns.Contains(request.LegalDescriptionColumn))
        {
            return BadRequest(new { error = "legalDescriptionColumn must be one of the uploaded file's columns." });
        }

        var job = _orchestrator.CreateJob(file, request);
        _store.AddJob(job);
        _logger.LogInformation("Started parse job {JobId} in {Mode} mode over {Rows} rows.",
            job.ParseJobId, request.ParserMode, job.Status.TotalRows);

        _ = Task.Run(() => _orchestrator.RunAsync(job, file, request));

        return Ok(new ParseStartResponse { ParseJobId = job.ParseJobId, Status = job.Status });
    }

    /// <summary>Returns the running counts and status for a job (poll this for live progress).</summary>
    [HttpGet("{parseJobId}/status")]
    public ActionResult<ParseJobStatus> Status(string parseJobId)
    {
        if (!_store.TryGetJob(parseJobId, out var job))
        {
            return NotFound(new { error = "Unknown parseJobId." });
        }

        return Ok(job.Status);
    }

    /// <summary>Returns the generated columns and up to 100 processed rows for the preview grid.</summary>
    [HttpGet("{parseJobId}/preview")]
    public ActionResult<ParsePreviewResponse> Preview(string parseJobId, [FromQuery] int take = MaxPreviewRows)
    {
        if (!_store.TryGetJob(parseJobId, out var job))
        {
            return NotFound(new { error = "Unknown parseJobId." });
        }

        take = Math.Clamp(take, 1, MaxPreviewRows);
        var rows = job.Rows.Take(take).Select(r => new ParsePreviewRow
        {
            RowNumber = r.RowNumber,
            Status = r.Status,
            LegalDescription = r.LegalDescription,
            NeedsReview = r.Result.NeedsReview,
            Confidence = r.Result.Confidence,
            ParseMethod = r.Result.ParseMethod,
            FilledColumns = r.FilledColumns,
            Cells = r.Cells,
            Result = r.Result,
            FoundryRawJson = r.FoundryRawJson,
        }).ToList();

        return Ok(new ParsePreviewResponse
        {
            ParseJobId = parseJobId,
            Columns = job.OutputColumns,
            TotalRows = job.Rows.Count,
            ReturnedRows = rows.Count,
            Rows = rows,
        });
    }

    /// <summary>Downloads the generated CSV as a file attachment.</summary>
    [HttpGet("{parseJobId}/download")]
    public ActionResult Download(string parseJobId)
    {
        if (!_store.TryGetJob(parseJobId, out var job) || job.GeneratedCsv is null)
        {
            return NotFound(new { error = "Unknown parseJobId or no generated file." });
        }

        return File(job.GeneratedCsv, "text/csv", job.OutputFileName);
    }
}
