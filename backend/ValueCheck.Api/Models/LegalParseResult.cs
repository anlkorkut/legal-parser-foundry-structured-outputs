using System.Text.Json.Serialization;

namespace ValueCheck.Api.Models;

/// <summary>
/// Canonical structured representation of a parsed legal description. This is the
/// exact shape produced by both the deterministic regex parser and the Foundry
/// (Azure OpenAI Structured Outputs) parser, so the two are interchangeable.
/// </summary>
public sealed class LegalParseResult
{
    // --- Value Check / SoftPro output columns (written to the generated CSV) ---

    [JsonPropertyName("Sub")]
    public string? Sub { get; set; }

    [JsonPropertyName("SubName")]
    public string? SubName { get; set; }

    [JsonPropertyName("SubName_NoFiling")]
    public string? SubNameNoFiling { get; set; }

    [JsonPropertyName("Filing")]
    public string? Filing { get; set; }

    [JsonPropertyName("Amendment")]
    public string? Amendment { get; set; }

    [JsonPropertyName("Replat")]
    public string? Replat { get; set; }

    [JsonPropertyName("Phase")]
    public string? Phase { get; set; }

    [JsonPropertyName("Block")]
    public string? Block { get; set; }

    [JsonPropertyName("Lot")]
    public string? Lot { get; set; }

    [JsonPropertyName("HighLot")]
    public string? HighLot { get; set; }

    [JsonPropertyName("LowLot")]
    public string? LowLot { get; set; }

    [JsonPropertyName("Tract")]
    public string? Tract { get; set; }

    [JsonPropertyName("Parcel")]
    public string? Parcel { get; set; }

    [JsonPropertyName("Section")]
    public string? Section { get; set; }

    [JsonPropertyName("Township")]
    public string? Township { get; set; }

    [JsonPropertyName("QuarterSection")]
    public string? QuarterSection { get; set; }

    /// <summary>
    /// Fractional/partial representation from the description, such as "S 1/2", "1/4", "PT", or "PART OF".
    /// Null when no fractional or partial marker is present.
    /// </summary>
    [JsonPropertyName("partial")]
    public string? Partial { get; set; }

    // --- Parser metadata used by the UI and written to the generated CSV ---

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("needs_review")]
    public bool NeedsReview { get; set; }

    [JsonPropertyName("review_reason")]
    public string ReviewReason { get; set; } = string.Empty;

    [JsonPropertyName("source_spans")]
    public List<SourceSpan> SourceSpans { get; set; } = new();

    /// <summary>Which engine produced this result: regex, foundry, regex_plus_foundry, or failed.</summary>
    [JsonPropertyName("parse_method")]
    public string ParseMethod { get; set; } = "regex";

    /// <summary>
    /// Returns the parsed fields as a column-name -> value map for writing into the output spreadsheet.
    /// Includes required SoftPro fields plus row-level parser metadata written to the output CSV.
    /// </summary>
    public IReadOnlyDictionary<string, string?> ToColumnValues() => new Dictionary<string, string?>
    {
        ["Sub"] = Sub,
        ["SubName"] = SubName,
        ["SubName_NoFiling"] = SubNameNoFiling,
        ["Filing"] = Filing,
        ["Amendment"] = Amendment,
        ["Replat"] = Replat,
        ["Phase"] = Phase,
        ["Block"] = Block,
        ["Lot"] = Lot,
        ["HighLot"] = HighLot,
        ["LowLot"] = LowLot,
        ["Tract"] = Tract,
        ["Parcel"] = Parcel,
        ["Section"] = Section,
        ["Township"] = Township,
        ["QuarterSection"] = QuarterSection,
        ["partial"] = Partial,
        ["confidence"] = Confidence.ToString("0.00"),
        ["needs_review"] = NeedsReview ? "true" : "false",
        ["review_reason"] = string.IsNullOrWhiteSpace(ReviewReason) ? null : ReviewReason,
    };
}
