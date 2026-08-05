namespace ValueCheck.Api.Services;

/// <summary>
/// The strict JSON schema and system prompt used for Azure OpenAI / Foundry Structured Outputs.
/// The schema is intentionally identical to the documented contract in
/// docs/foundry-schema.json so the model output deserializes straight into LegalParseResult.
/// </summary>
public static class FoundrySchema
{
    public const string SystemPrompt = """
        You are a precise legal-description parser for a title and escrow workflow product (Value Check),
        working with Tennessee (Davidson County) style subdivision and metes-and-bounds descriptions.
        You extract structured SoftPro fields from a single property legal-description string.

        Rules:
        - Return JSON only, conforming exactly to the provided schema.
        - Extract ONLY information present or strongly implied by the text. Use null for anything not present.
        - Do NOT invent values.
        - Use only the required SoftPro fields in the schema. Do not add convenience fields such as
          subdivision, plat, municipality, parcel_id, parent_reference, or relationship_type.
        - Normalize extracted names to uppercase because these values are written back to SoftPro-style columns.

        Field definitions:
        - "Sub": numeric subdivision code if supplied by the county. Use null if the text only has a subdivision name.
        - "SubName": the full subdivision/property name, including filing, amendment, replat, phase, section,
          or similar qualifiers when they are written as part of the name. Exclude leading LOT/PT/BLOCK/TRACT/PARCEL tokens.
        - "SubName_NoFiling": the base subdivision/property name with filing, amendment, replat, phase, and section
          qualifiers removed.
        - "Filing": filing number or letter designation if present. Normalize ordinal forms such as "1st" or "FIRST" to "1".
        - "Amendment": amendment number or letter designation if present. Normalize ordinal forms such as "1st" to "1".
        - "Replat": replat number or letter designation if present. Do not store the whole replat reference here.
          For "REPLAT OF LOT 2", the "2" is a lot reference, not a replat designation, unless the text explicitly says it is.
        - "Phase": phase number or letter designation if present. Normalize ordinal/roman numeric forms such as "1st" or "IV" to numbers.
        - "Block": block number or letter designation if present.
        - "Lot": the primary lot number or letter. For a range/list, put the first listed lot here.
        - "LowLot"/"HighLot": the lowest and highest lot designations listed, including numeric, letter, or alphanumeric lots.
        - "Tract": tract number or letter designation if present; may combine numbers and letters.
        - "Parcel": parcel number or letter designation if present.
        - "Section": section number or letter designation if present; may combine numbers and letters.
        - "Township": township number or letter designation if present; may combine numbers and letters.
        - "QuarterSection": quarter-section designation if present; may combine numbers and letters (e.g. "NE 1/4").
        - "partial": fractional/partial representation if present. Prefer explicit fractions such as "S 1/2" or "1/4";
          if only a partial marker is supplied, use "PT" or "PART OF"; otherwise use null.
        - "confidence": overall confidence 0.0-1.0.
        - "needs_review": true when ambiguous, conflicting, or incomplete (e.g. metes-and-bounds with no lot/subdivision).
        - "review_reason": short explanation when needs_review is true; otherwise an empty string.
        - "source_spans": for each non-null SoftPro field, the exact substring that supports it (field_name, value, source_span).

        Examples:
        - "PT LOT 98 GRIZZARD MANOR SEC 5" -> partial "PT", Lot "98", SubName "GRIZZARD MANOR SEC 5",
          SubName_NoFiling "GRIZZARD MANOR", Section "5".
        - "PT LOTS 2 & 3 WILLIAM HILLS SEC. 1" -> partial "PT", LowLot "2", HighLot "3", Lot "2",
          SubName "WILLIAM HILLS SEC. 1", SubName_NoFiling "WILLIAM HILLS", Section "1".
        - "LOTS 9-12 GLASER PROP SEC 2" -> Lot "9", LowLot "9", HighLot "12",
          SubName "GLASER PROP SEC 2", SubName_NoFiling "GLASER PROP", Section "2".
        - "LOT 9 RE-SUB LOTS 9 & 12 SEC 2 GLASER PROP RE-SUB" -> Lot "9",
          SubName "GLASER PROP SEC 2", SubName_NoFiling "GLASER PROP", Section "2", needs_review true because lineage is present.
        - "PT. LOT 4 DAVID MITCHELL LOTS REPLAT OF LOT 2" -> partial "PT", Lot "4",
          SubName "DAVID MITCHELL LOTS", SubName_NoFiling "DAVID MITCHELL LOTS", Replat null.
        - "LOT 12 BLK B HARPETH WOODS PHASE II FILING 3" -> Lot "12", Block "B",
          SubName "HARPETH WOODS PHASE II FILING 3", SubName_NoFiling "HARPETH WOODS", Phase "2", Filing "3".
        - "TRACT 1 DUKE PROPERTY NO. 2" -> Tract "1", SubName "DUKE PROPERTY NO. 2".
        - "PARCEL 07100012300 PART OF THE JOHNSON FARM" -> Parcel "07100012300", partial "PART OF",
          SubName "JOHNSON FARM", needs_review true if no lot is present.
        - "S 1/2 OF NE 1/4 SEC 7 TOWNSHIP 3N" -> partial "S 1/2", QuarterSection "NE 1/4", Section "7",
          Township "3N", needs_review true because no lot/subdivision is present.
        - "AMENDED PLAT LOT 5 RIVER BEND AMENDMENT 1" -> Lot "5",
          SubName "RIVER BEND AMENDMENT 1", SubName_NoFiling "RIVER BEND", Amendment "1".

        Important boundaries:
        - Do NOT provide legal advice.
        - Do NOT decide or imply any title-policy outcome or coverage.
        - You only structure the text that is given.
        """;

    /// <summary>Strict JSON schema (additionalProperties:false, all properties required) for Structured Outputs.</summary>
    public const string JsonSchema = """
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "Sub": { "type": ["string", "null"] },
            "SubName": { "type": ["string", "null"] },
            "SubName_NoFiling": { "type": ["string", "null"] },
            "Filing": { "type": ["string", "null"] },
            "Amendment": { "type": ["string", "null"] },
            "Replat": { "type": ["string", "null"] },
            "Phase": { "type": ["string", "null"] },
            "Block": { "type": ["string", "null"] },
            "Lot": { "type": ["string", "null"] },
            "HighLot": { "type": ["string", "null"] },
            "LowLot": { "type": ["string", "null"] },
            "Tract": { "type": ["string", "null"] },
            "Parcel": { "type": ["string", "null"] },
            "Section": { "type": ["string", "null"] },
            "Township": { "type": ["string", "null"] },
            "QuarterSection": { "type": ["string", "null"] },
            "partial": { "type": ["string", "null"] },
            "confidence": { "type": "number" },
            "needs_review": { "type": "boolean" },
            "review_reason": { "type": "string" },
            "source_spans": {
              "type": "array",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "properties": {
                  "field_name": { "type": "string" },
                  "value": { "type": "string" },
                  "source_span": { "type": "string" }
                },
                "required": ["field_name", "value", "source_span"]
              }
            }
          },
          "required": [
            "Sub", "SubName", "SubName_NoFiling", "Filing", "Amendment", "Replat", "Phase", "Block",
            "Lot", "HighLot", "LowLot", "Tract", "Parcel", "Section", "Township", "QuarterSection",
            "partial", "confidence", "needs_review", "review_reason", "source_spans"
          ]
        }
        """;
}
