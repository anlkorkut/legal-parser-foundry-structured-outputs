namespace ValueCheck.Api.Models;

/// <summary>Response returned after a successful file upload.</summary>
public sealed class UploadResponse
{
    public required string FileId { get; init; }
    public required string FileName { get; init; }
    public required string FileType { get; init; }
    public required int RowCount { get; init; }
    public required List<string> Columns { get; init; }
    public required List<Dictionary<string, string?>> PreviewRows { get; init; }
}

/// <summary>A candidate legal-description column together with a detection confidence.</summary>
public sealed class ColumnCandidate
{
    public required string Column { get; init; }
    public required double Confidence { get; init; }
    public string? Reason { get; init; }
}

/// <summary>Request body for column analysis.</summary>
public sealed class AnalyzeColumnsRequest
{
    public required string FileId { get; init; }
}

/// <summary>Response describing the detected legal column and output-column status.</summary>
public sealed class AnalyzeColumnsResponse
{
    public required string FileId { get; init; }
    public string? DetectedLegalColumn { get; init; }
    public required double DetectionConfidence { get; init; }
    public required List<ColumnCandidate> Candidates { get; init; }
    public required List<string> OutputColumnsFound { get; init; }
    public required List<string> OutputColumnsMissing { get; init; }
    public required List<string> AllColumns { get; init; }
}
