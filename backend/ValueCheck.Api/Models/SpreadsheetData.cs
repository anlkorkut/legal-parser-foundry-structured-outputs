namespace ValueCheck.Api.Models;

/// <summary>
/// In-memory representation of a parsed spreadsheet (CSV or XLSX). Column order is
/// preserved via <see cref="Columns"/>; each row is a column-name -> cell-value map.
/// </summary>
public sealed class SpreadsheetData
{
    public List<string> Columns { get; set; } = new();

    public List<Dictionary<string, string?>> Rows { get; set; } = new();

    public int RowCount => Rows.Count;
}

/// <summary>Stored metadata + content for an uploaded source file.</summary>
public sealed class UploadedFile
{
    public required string FileId { get; init; }
    public required string FileName { get; init; }
    public required string FileType { get; init; }
    public required byte[] Content { get; init; }
    public required SpreadsheetData Data { get; init; }
    public DateTimeOffset UploadedAt { get; init; } = DateTimeOffset.UtcNow;
}
