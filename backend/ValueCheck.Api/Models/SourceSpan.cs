using System.Text.Json.Serialization;

namespace ValueCheck.Api.Models;

/// <summary>
/// A single field-to-text mapping showing exactly which substring of the legal
/// description produced an extracted value. Used for explainability in the UI.
/// </summary>
public sealed class SourceSpan
{
    [JsonPropertyName("field_name")]
    public string FieldName { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public string Value { get; set; } = string.Empty;

    [JsonPropertyName("source_span")]
    public string Span { get; set; } = string.Empty;
}
