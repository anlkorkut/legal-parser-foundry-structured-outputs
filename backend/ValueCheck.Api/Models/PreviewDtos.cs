using ValueCheck.Api.Models;

namespace ValueCheck.Api.Models;

/// <summary>A single row in the generated-output preview returned to the UI.</summary>
public sealed class ParsePreviewRow
{
    public required int RowNumber { get; init; }
    public required string Status { get; init; }
    public required string LegalDescription { get; init; }
    public required bool NeedsReview { get; init; }
    public required double Confidence { get; init; }
    public required string ParseMethod { get; init; }
    public required List<string> FilledColumns { get; init; }
    public required Dictionary<string, string?> Cells { get; init; }
    public required LegalParseResult Result { get; init; }
    public string? FoundryRawJson { get; init; }
}

/// <summary>Preview payload: the generated columns plus up to N processed rows.</summary>
public sealed class ParsePreviewResponse
{
    public required string ParseJobId { get; init; }
    public required List<string> Columns { get; init; }
    public required int TotalRows { get; init; }
    public required int ReturnedRows { get; init; }
    public required List<ParsePreviewRow> Rows { get; init; }
}

/// <summary>Returned by POST /api/parse.</summary>
public sealed class ParseStartResponse
{
    public required string ParseJobId { get; init; }
    public required ParseJobStatus Status { get; init; }
}
