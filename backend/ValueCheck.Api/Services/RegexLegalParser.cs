using System.Text.RegularExpressions;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

/// <summary>Result of a deterministic parse plus whether it is confident enough to skip Foundry.</summary>
public sealed class RegexParseOutcome
{
    public required LegalParseResult Result { get; init; }
    public required bool SufficientForRegexOnly { get; init; }
}

public interface IRegexLegalParser
{
    RegexParseOutcome Parse(string legalDescription);
}

/// <summary>
/// Deterministic parser for Value Check / SoftPro legal descriptions.
/// It extracts the 17 required output fields from common lot/block/subdivision patterns and
/// flags lineage-heavy or incomplete rows for Foundry/human review.
/// </summary>
public sealed partial class RegexLegalParser : IRegexLegalParser
{
    [GeneratedRegex(@"\b(PT\.?|PART\s+OF)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartialIndicatorRegex();

    [GeneratedRegex(@"\b((?:(?:NE|NW|SE|SW|N|S|E|W)\.?\s*)?\d+\s*/\s*\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FractionRegex();

    [GeneratedRegex(@"\bSUB(?:DIVISION)?\s+(?:CODE|NO\.?|NUMBER|#)\s*([A-Za-z0-9-]+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubCodeRegex();

    [GeneratedRegex(@"\bLOTS?\s+((?:\d+[A-Za-z]?|[A-Za-z])(?:\s*(?:&|AND|,|TO|-)\s*(?:\d+[A-Za-z]?|[A-Za-z]))*)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LotListRegex();

    [GeneratedRegex(@"\bSEC(?:TION)?\.?\s+([A-Za-z0-9-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"\bPHASE\s+(?:NO\.?|#)?\s*([IVXLCDM]+|\d+(?:ST|ND|RD|TH)?|[A-Za-z])\b|\b(FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+PHASE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PhaseRegex();

    [GeneratedRegex(@"\bBL(?:OC)?K\s+(?:NO\.?|#)?\s*([A-Za-z0-9]+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BlockRegex();

    [GeneratedRegex(@"\bFILING\s+(?:NO\.?|#)?\s*([A-Za-z0-9]+)\b|\b(FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+FILING\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FilingRegex();

    [GeneratedRegex(@"\bAMENDMENT\s+(?:NO\.?|#)?\s*([A-Za-z0-9]+)\b|\b(FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+AMENDMENT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmendmentRegex();

    [GeneratedRegex(@"\bRE-?PLAT\s+(?:NO\.?|#)?\s*(?!OF\b)([A-Za-z0-9]+)\b|\b(FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+RE-?PLAT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReplatDesignationRegex();

    [GeneratedRegex(@"\bTRACT\s+(?:NO\.?|#)?\s*([A-Za-z0-9-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TractRegex();

    [GeneratedRegex(@"\bPARCEL\s+(?:NO\.?|#)?\s*([A-Za-z0-9.-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ParcelRegex();

    [GeneratedRegex(@"\b(?:TOWNSHIP|TWP\.?)\s+([A-Za-z0-9-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TownshipRegex();

    [GeneratedRegex(@"\b((?:NE|NW|SE|SW|N|S|E|W)\.?\s*\d+\s*/\s*\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex QuarterSectionRegex();

    [GeneratedRegex(@"\bRE-?SUB(?:DIVISION)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResubRegex();

    [GeneratedRegex(@"\bRE-?PLAT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReplatRegex();

    [GeneratedRegex(@"\bREV(?:ISION)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RevisionRegex();

    [GeneratedRegex(@"\bPART\s+OF\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartOfRegex();

    [GeneratedRegex(@"^\s*(?:PT\.?|PART\s+OF)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingPartialRegex();

    [GeneratedRegex(@"\bLOTS?\s+(?:\d+[A-Za-z]?|[A-Za-z])(?:\s*(?:&|AND|,|TO|-)\s*(?:\d+[A-Za-z]?|[A-Za-z]))*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedLotsRegex();

    [GeneratedRegex(@"\bSEC(?:TION)?\.?\s+[A-Za-z0-9-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedSectionRegex();

    [GeneratedRegex(@"\bPHASE\s+(?:NO\.?|#)?\s*(?:[IVXLCDM]+|\d+(?:ST|ND|RD|TH)?|[A-Za-z])\b|\b(?:FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+PHASE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedPhaseRegex();

    [GeneratedRegex(@"\bBL(?:OC)?K\s+(?:NO\.?|#)?\s*[A-Za-z0-9]+\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedBlockRegex();

    [GeneratedRegex(@"\bFILING\s+(?:NO\.?|#)?\s*[A-Za-z0-9]+\b|\b(?:FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+FILING\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedFilingRegex();

    [GeneratedRegex(@"\bAMENDMENT\s+(?:NO\.?|#)?\s*[A-Za-z0-9]+\b|\b(?:FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+AMENDMENT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedAmendmentRegex();

    [GeneratedRegex(@"\bRE-?PLAT\s+(?:NO\.?|#)?\s*(?!OF\b)[A-Za-z0-9]+\b|\b(?:FIRST|SECOND|THIRD|FOURTH|FIFTH|SIXTH|SEVENTH|EIGHTH|NINTH|TENTH|\d+(?:ST|ND|RD|TH))\s+RE-?PLAT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedReplatDesignationRegex();

    [GeneratedRegex(@"\bTRACT\s+(?:NO\.?|#)?\s*[A-Za-z0-9-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedTractRegex();

    [GeneratedRegex(@"\bPARCEL\s+(?:NO\.?|#)?\s*[A-Za-z0-9.-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedParcelRegex();

    [GeneratedRegex(@"\bSUB(?:DIVISION)?\s+(?:CODE|NO\.?|NUMBER|#)\s*[A-Za-z0-9-]+\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedSubCodeRegex();

    [GeneratedRegex(@"\b(?:RE-?SUBDIVISION|RE-?SUB|REVISION|REV|PART|PLAT|OF|THE|NOW|KNOWN|AS)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NameRelationshipStripRegex();

    [GeneratedRegex(@"\bRE-?SUB", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResubIndexRegex();

    [GeneratedRegex(@"\bRE-?PLAT", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReplatIndexRegex();

    [GeneratedRegex(@"\bREV(?:ISION)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RevIndexRegex();

    [GeneratedRegex(@"\bPART\s+OF\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartOfIndexRegex();

    private const double RegexConfidenceCap = 0.95;
    private const double FallbackThreshold = 0.75;

    public RegexParseOutcome Parse(string legalDescription)
    {
        var text = (legalDescription ?? string.Empty).Trim();
        var result = new LegalParseResult { ParseMethod = "regex" };
        var spans = result.SourceSpans;
        var reasons = new List<string>();

        if (text.Length == 0)
        {
            result.NeedsReview = true;
            result.ReviewReason = "Legal description is blank.";
            result.Confidence = 0;
            return new RegexParseOutcome { Result = result, SufficientForRegexOnly = false };
        }

        ApplyPartial(text, result, spans);

        var hasResub = ResubRegex().IsMatch(text);
        var hasReplat = ReplatRegex().IsMatch(text);
        var hasRev = RevisionRegex().IsMatch(text);
        var hasPartOf = PartOfRegex().IsMatch(text);

        var lineageIndex = FirstLineageIndex(text);
        var head = lineageIndex >= 0 ? text[..lineageIndex] : text;
        var tail = lineageIndex >= 0 ? text[lineageIndex..] : string.Empty;

        ApplyDesignation(SubCodeRegex().Match(text), value => result.Sub = value, spans, "Sub");
        ApplyLots(head, result, spans);
        ApplyDesignation(SectionRegex().Match(text), value => result.Section = value, spans, "Section");
        ApplyDesignation(PhaseRegex().Match(text), value => result.Phase = value, spans, "Phase", allowRoman: true);
        ApplyDesignation(BlockRegex().Match(text), value => result.Block = value, spans, "Block");
        ApplyDesignation(FilingRegex().Match(text), value => result.Filing = value, spans, "Filing");
        ApplyDesignation(AmendmentRegex().Match(text), value => result.Amendment = value, spans, "Amendment");
        ApplyDesignation(ReplatDesignationRegex().Match(text), value => result.Replat = value, spans, "Replat");
        ApplyDesignation(TractRegex().Match(text), value => result.Tract = value, spans, "Tract");
        ApplyDesignation(ParcelRegex().Match(text), value => result.Parcel = value, spans, "Parcel");
        ApplyDesignation(TownshipRegex().Match(text), value => result.Township = value, spans, "Township");
        ApplyQuarterSection(text, result, spans);

        if (hasResub || hasReplat || hasRev || hasPartOf)
        {
            reasons.Add("Contains lineage (RE-SUB/REPLAT/REVISION/PART OF); review recommended.");
        }

        var subName = ExtractSubName(head, tail, includeQualifiers: true);
        var subNameNoFiling = ExtractSubName(head, tail, includeQualifiers: false) ?? subName;
        if (subName is not null)
        {
            result.SubName = subName;
            spans.Add(Span("SubName", subName, subName));
        }
        else
        {
            reasons.Add("No subdivision/property name identified.");
        }

        if (subNameNoFiling is not null)
        {
            result.SubNameNoFiling = subNameNoFiling;
            spans.Add(Span("SubName_NoFiling", subNameNoFiling, subNameNoFiling));
        }

        if (result.Lot is null && result.LowLot is null)
        {
            reasons.Add("No lot identified (possible metes-and-bounds).");
        }

        ScoreConfidence(result, reasons);

        var sufficient = result.Lot is not null
            && result.SubName is not null
            && !result.NeedsReview
            && result.Confidence >= FallbackThreshold;

        return new RegexParseOutcome { Result = result, SufficientForRegexOnly = sufficient };
    }

    private static SourceSpan Span(string field, string value, string span) =>
        new() { FieldName = field, Value = value, Span = span };

    private static void ApplyPartial(string text, LegalParseResult result, List<SourceSpan> spans)
    {
        var fractionMatch = FractionRegex().Match(text);
        if (fractionMatch.Success)
        {
            result.Partial = NormalizeFraction(fractionMatch.Groups[1].Value);
            spans.Add(Span("partial", result.Partial, fractionMatch.Value.Trim()));
            return;
        }

        var partialMatch = PartialIndicatorRegex().Match(text);
        if (partialMatch.Success)
        {
            result.Partial = partialMatch.Value.Trim().ToUpperInvariant();
            spans.Add(Span("partial", result.Partial, partialMatch.Value.Trim()));
        }
    }

    private static void ApplyLots(string head, LegalParseResult result, List<SourceSpan> spans)
    {
        var lotMatch = LotListRegex().Match(head);
        if (!lotMatch.Success)
        {
            return;
        }

        var lots = ExtractDesignations(lotMatch.Groups[1].Value)
            .Select(v => NormalizeDesignation(v, allowRoman: false))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (lots.Count == 0)
        {
            return;
        }

        result.Lot = lots[0];
        spans.Add(Span("Lot", result.Lot, lotMatch.Value.Trim()));

        if (lots.Count <= 1)
        {
            return;
        }

        var ordered = lots
            .OrderBy(v => v, Comparer<string>.Create(CompareDesignations))
            .ToList();
        result.LowLot = ordered.First();
        result.HighLot = ordered.Last();
        spans.Add(Span("LowLot", result.LowLot, lotMatch.Value.Trim()));
        spans.Add(Span("HighLot", result.HighLot, lotMatch.Value.Trim()));
    }

    private static void ApplyDesignation(
        Match match,
        Action<string> assign,
        List<SourceSpan> spans,
        string field,
        bool allowRoman = false)
    {
        if (!match.Success)
        {
            return;
        }

        var raw = FirstCapturedGroup(match);
        if (raw is null)
        {
            return;
        }

        var value = NormalizeDesignation(raw, allowRoman);
        assign(value);
        spans.Add(Span(field, value, match.Value.Trim()));
    }

    private static void ApplyQuarterSection(string text, LegalParseResult result, List<SourceSpan> spans)
    {
        var matches = QuarterSectionRegex().Matches(text);
        if (matches.Count == 0)
        {
            return;
        }

        var match = matches[matches.Count - 1];
        result.QuarterSection = NormalizeFraction(match.Groups[1].Value);
        spans.Add(Span("QuarterSection", result.QuarterSection, match.Value.Trim()));
    }

    private int FirstLineageIndex(string text)
    {
        var idx = -1;
        foreach (var m in new[]
        {
            ResubIndexRegex().Match(text),
            ReplatIndexRegex().Match(text),
            RevIndexRegex().Match(text),
            PartOfIndexRegex().Match(text),
        })
        {
            if (m.Success && (idx < 0 || m.Index < idx)) idx = m.Index;
        }

        return idx;
    }

    private string? ExtractSubName(string head, string tail, bool includeQualifiers)
    {
        var name = CleanName(head, includeQualifiers);
        if (name is null && tail.Length > 0)
        {
            name = CleanName(tail, includeQualifiers);
        }

        return name;
    }

    private static string? CleanName(string raw, bool includeQualifiers)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim();
        value = LeadingPartialRegex().Replace(value, " ");
        value = EmbeddedLotsRegex().Replace(value, " ");
        value = EmbeddedBlockRegex().Replace(value, " ");
        value = EmbeddedTractRegex().Replace(value, " ");
        value = EmbeddedParcelRegex().Replace(value, " ");
        value = EmbeddedSubCodeRegex().Replace(value, " ");
        value = QuarterSectionRegex().Replace(value, " ");
        value = FractionRegex().Replace(value, " ");
        value = TownshipRegex().Replace(value, " ");

        if (!includeQualifiers)
        {
            value = EmbeddedSectionRegex().Replace(value, " ");
            value = EmbeddedPhaseRegex().Replace(value, " ");
            value = EmbeddedFilingRegex().Replace(value, " ");
            value = EmbeddedAmendmentRegex().Replace(value, " ");
            value = EmbeddedReplatDesignationRegex().Replace(value, " ");
        }

        value = NameRelationshipStripRegex().Replace(value, " ");
        value = value.Replace("&", " ");
        value = Regex.Replace(value, @"[^A-Za-z0-9 .'/-]", " ");
        value = Regex.Replace(value, @"\s+", " ").Trim(' ', ',', '.', '-', '/');
        if (Regex.IsMatch(value, @"^SEC(?:TION)?\.?\s+[A-Za-z0-9-]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            return null;
        }

        return value.Length >= 2 ? value.ToUpperInvariant() : null;
    }

    private static IEnumerable<string> ExtractDesignations(string value)
    {
        foreach (Match match in Regex.Matches(value, @"[A-Za-z0-9]+", RegexOptions.CultureInvariant))
        {
            var token = match.Value.ToUpperInvariant();
            if (token is "AND" or "TO")
            {
                continue;
            }

            yield return token;
        }
    }

    private static string? FirstCapturedGroup(Match match)
    {
        for (var i = 1; i < match.Groups.Count; i++)
        {
            if (match.Groups[i].Success && !string.IsNullOrWhiteSpace(match.Groups[i].Value))
            {
                return match.Groups[i].Value;
            }
        }

        return null;
    }

    private static string NormalizeDesignation(string raw, bool allowRoman)
    {
        var value = raw.Trim().Trim('.', '#').ToUpperInvariant();
        value = Regex.Replace(value, @"\s+", "");

        var ordinal = NormalizeOrdinal(value);
        if (ordinal is not null)
        {
            return ordinal;
        }

        return allowRoman && TryRomanToInt(value, out var number) ? number.ToString() : value;
    }

    private static string NormalizeFraction(string raw)
    {
        var value = raw.Trim().ToUpperInvariant().Replace(".", string.Empty);
        value = Regex.Replace(value, @"\s*/\s*", "/");
        value = Regex.Replace(value, @"\s+", " ");
        return value;
    }

    private static string? NormalizeOrdinal(string value) => value switch
    {
        "FIRST" or "1ST" => "1",
        "SECOND" or "2ND" => "2",
        "THIRD" or "3RD" => "3",
        "FOURTH" or "4TH" => "4",
        "FIFTH" or "5TH" => "5",
        "SIXTH" or "6TH" => "6",
        "SEVENTH" or "7TH" => "7",
        "EIGHTH" or "8TH" => "8",
        "NINTH" or "9TH" => "9",
        "TENTH" or "10TH" => "10",
        _ => null,
    };

    private static bool TryRomanToInt(string value, out int number)
    {
        number = 0;
        if (value.Length == 0 || value.Any(c => c is not ('I' or 'V' or 'X' or 'L')))
        {
            return false;
        }

        var total = 0;
        var previous = 0;
        for (var i = value.Length - 1; i >= 0; i--)
        {
            var current = value[i] switch
            {
                'I' => 1,
                'V' => 5,
                'X' => 10,
                'L' => 50,
                _ => 0,
            };

            total += current < previous ? -current : current;
            previous = current;
        }

        if (total <= 0)
        {
            return false;
        }

        number = total;
        return true;
    }

    private static int CompareDesignations(string left, string right)
    {
        var a = ParseDesignation(left);
        var b = ParseDesignation(right);

        if (a.Number.HasValue && b.Number.HasValue)
        {
            var numberComparison = a.Number.Value.CompareTo(b.Number.Value);
            return numberComparison != 0
                ? numberComparison
                : string.Compare(a.Suffix, b.Suffix, StringComparison.OrdinalIgnoreCase);
        }

        if (!a.Number.HasValue && !b.Number.HasValue)
        {
            return string.Compare(a.Suffix, b.Suffix, StringComparison.OrdinalIgnoreCase);
        }

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static (int? Number, string Suffix) ParseDesignation(string value)
    {
        var match = Regex.Match(value, @"^(\d+)([A-Za-z]*)$", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return (int.Parse(match.Groups[1].Value), match.Groups[2].Value.ToUpperInvariant());
        }

        return (null, value.ToUpperInvariant());
    }

    private void ScoreConfidence(LegalParseResult result, List<string> reasons)
    {
        double c = 0;
        if (result.Lot is not null || result.LowLot is not null) c += 0.45;
        if (result.SubName is not null) c += 0.35;
        if (result.Section is not null) c += 0.08;
        if (result.Phase is not null) c += 0.05;
        if (result.Block is not null) c += 0.05;

        if (reasons.Count > 0)
        {
            c -= 0.18 * reasons.Count;
        }

        c = Math.Clamp(c, 0, RegexConfidenceCap);
        result.Confidence = Math.Round(c, 2);

        var needsReview = result.Confidence < FallbackThreshold || reasons.Count > 0;
        result.NeedsReview = needsReview;
        result.ReviewReason = needsReview ? string.Join(" ", reasons.Distinct()) : string.Empty;
        if (needsReview && string.IsNullOrEmpty(result.ReviewReason))
        {
            result.ReviewReason = "Low extraction confidence.";
        }
    }
}
