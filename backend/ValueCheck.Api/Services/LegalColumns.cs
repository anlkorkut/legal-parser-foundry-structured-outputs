namespace ValueCheck.Api.Services;

/// <summary>
/// Central definition of the legal-description input column aliases and the
/// canonical parser output columns. Keeping these in one place lets the column
/// detector, orchestrator and CSV writer stay in sync.
/// </summary>
public static class LegalColumns
{
    /// <summary>Common header names that denote the raw legal-description column.</summary>
    public static readonly string[] LegalColumnAliases =
    {
        "LegalDescription",
        "Legal Description",
        "legal_description",
        "LEGAL_DESC",
        "Description",
        "RawLegalDescription",
        "Legal",
        "LegalDesc",
        "Legal_Description",
    };

    /// <summary>
    /// Canonical Value Check / SoftPro output columns, in the order they should appear when
    /// appended to a file. The first 17 columns mirror the required legal-description fields:
    /// subdivision code, subdivision names, filing/amendment/replat/phase/block/lot designations,
    /// land descriptors, and fractional partial representation.
    /// </summary>
    public static readonly string[] OutputColumns =
    {
        "Sub",
        "SubName",
        "SubName_NoFiling",
        "Filing",
        "Amendment",
        "Replat",
        "Phase",
        "Block",
        "Lot",
        "HighLot",
        "LowLot",
        "Tract",
        "Parcel",
        "Section",
        "Township",
        "QuarterSection",
        "partial",
        "confidence",
        "needs_review",
        "review_reason",
        "parse_method",
    };

    /// <summary>Normalizes a header for loose comparison (lowercase, strip non-alphanumerics).</summary>
    public static string Normalize(string column)
    {
        Span<char> buffer = stackalloc char[column.Length];
        var i = 0;
        foreach (var c in column)
        {
            if (char.IsLetterOrDigit(c))
            {
                buffer[i++] = char.ToLowerInvariant(c);
            }
        }

        return new string(buffer[..i]);
    }
}
