using System.Text.Json.Serialization;

namespace ValueCheck.Api.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ParserMode
{
    /// <summary>Every row is sent to Foundry Structured Outputs.</summary>
    Foundry,

    /// <summary>Deterministic regex first; only failed/partial/ambiguous rows escalate to Foundry.</summary>
    RegexPlusFoundry,

    /// <summary>Runs regex and Foundry independently and writes side-by-side comparison columns.</summary>
    RegexVsFoundry
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ParseStatus
{
    Queued,
    Running,
    Completed,
    Failed
}

/// <summary>Request body for starting a parse job.</summary>
public sealed class ParseRequest
{
    public required string FileId { get; init; }
    public required string LegalDescriptionColumn { get; init; }
    public ParserMode ParserMode { get; init; } = ParserMode.RegexPlusFoundry;
    public bool OverwriteExistingValues { get; init; }
}

/// <summary>One processed row: original cells + parsed result + status.</summary>
public sealed class ParsedRow
{
    public required int RowNumber { get; init; }
    public required Dictionary<string, string?> Cells { get; init; }
    public required string LegalDescription { get; init; }
    public required LegalParseResult Result { get; init; }

    /// <summary>parsed | warning | failed</summary>
    public required string Status { get; init; }

    /// <summary>Column names whose values were written by the parser (for UI highlighting).</summary>
    public required List<string> FilledColumns { get; init; }

    /// <summary>Raw Foundry JSON, when the model was invoked for this row.</summary>
    public string? FoundryRawJson { get; init; }
}

/// <summary>Status snapshot for a parse job.</summary>
public sealed class ParseJobStatus
{
    public required string ParseJobId { get; init; }
    public required ParseStatus Status { get; set; }
    public required int TotalRows { get; set; }
    public required int ProcessedRows { get; set; }
    public required int SuccessRows { get; set; }
    public required int WarningRows { get; set; }
    public required int FailedRows { get; set; }
    public int SkippedEmptyRows { get; set; }
    public int RegexRows { get; set; }
    public int FoundryRows { get; set; }
    public int RegexAcceptedClean { get; set; }
    public int RegexAcceptedReview { get; set; }
    public int FoundryAcceptedClean { get; set; }
    public int FoundryAcceptedReview { get; set; }
    public string? OutputFileName { get; set; }
    public string? Error { get; set; }
}

/// <summary>Full job record kept in the in-memory store.</summary>
public sealed class ParseJob
{
    public required string ParseJobId { get; init; }
    public required ParseJobStatus Status { get; init; }
    public List<ParsedRow> Rows { get; init; } = new();
    public List<string> OutputColumns { get; init; } = new();
    public Dictionary<string, string> TargetColumnMap { get; init; } = new();
    public byte[]? GeneratedCsv { get; set; }
    public string OutputFileName { get; set; } = string.Empty;
}
