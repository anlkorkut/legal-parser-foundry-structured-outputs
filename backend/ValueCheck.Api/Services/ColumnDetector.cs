using System.Text.RegularExpressions;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

public interface IColumnDetector
{
    AnalyzeColumnsResponse Analyze(string fileId, SpreadsheetData data);
}

/// <summary>
/// Detects the most likely legal-description column using (1) header-name matching
/// against known aliases and (2) content heuristics (presence of LOT/BLOCK/PLAT and
/// average text length). Also reports which output columns already exist vs. are missing.
/// </summary>
public sealed partial class ColumnDetector : IColumnDetector
{
    [GeneratedRegex(@"\b(LOT|LOTS|BLOCK|BLK|PLAT|REPLAT|RESUB|RE-?SUB|SUBDIVISION|PHASE|OUTLOT|SEC(TION)?|PART OF|COUNTY)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LegalKeywordRegex();

    public AnalyzeColumnsResponse Analyze(string fileId, SpreadsheetData data)
    {
        var candidates = new List<ColumnCandidate>();

        foreach (var column in data.Columns)
        {
            var score = ScoreColumn(column, data, out var reason);
            if (score > 0)
            {
                candidates.Add(new ColumnCandidate { Column = column, Confidence = score, Reason = reason });
            }
        }

        candidates = candidates.OrderByDescending(c => c.Confidence).ToList();
        var best = candidates.FirstOrDefault();

        var outputFound = new List<string>();
        var outputMissing = new List<string>();
        foreach (var output in LegalColumns.OutputColumns)
        {
            var match = data.Columns.FirstOrDefault(c =>
                LegalColumns.Normalize(c) == LegalColumns.Normalize(output));
            if (match is not null)
            {
                outputFound.Add(match);
            }
            else
            {
                outputMissing.Add(output);
            }
        }

        return new AnalyzeColumnsResponse
        {
            FileId = fileId,
            DetectedLegalColumn = best?.Column,
            DetectionConfidence = best?.Confidence ?? 0,
            Candidates = candidates,
            OutputColumnsFound = outputFound,
            OutputColumnsMissing = outputMissing,
            AllColumns = data.Columns,
        };
    }

    private static double ScoreColumn(string column, SpreadsheetData data, out string reason)
    {
        var normalized = LegalColumns.Normalize(column);

        // 1. Exact alias match -> very high confidence.
        foreach (var alias in LegalColumns.LegalColumnAliases)
        {
            if (LegalColumns.Normalize(alias) == normalized)
            {
                reason = $"Header matches known alias '{alias}'.";
                return 0.99;
            }
        }

        // Never treat a canonical output column as the legal-description column.
        if (LegalColumns.OutputColumns.Any(o => LegalColumns.Normalize(o) == normalized))
        {
            reason = "Output column — excluded.";
            return 0;
        }

        // 2. Header contains "legal" or "description".
        double headerScore = 0;
        if (normalized.Contains("legal")) headerScore += 0.45;
        if (normalized.Contains("description") || normalized.Contains("desc")) headerScore += 0.25;

        // 3. Content heuristics: keyword hits + average length across a sample.
        var sample = data.Rows.Take(50).ToList();
        var nonEmpty = 0;
        var keywordHits = 0;
        double totalLength = 0;
        foreach (var row in sample)
        {
            if (!row.TryGetValue(column, out var value) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            nonEmpty++;
            totalLength += value.Length;
            if (LegalKeywordRegex().IsMatch(value))
            {
                keywordHits++;
            }
        }

        double contentScore = 0;
        if (nonEmpty > 0)
        {
            var keywordRatio = (double)keywordHits / nonEmpty;
            var avgLength = totalLength / nonEmpty;
            contentScore += keywordRatio * 0.5;
            if (avgLength >= 20) contentScore += 0.15;
            if (avgLength >= 40) contentScore += 0.1;
        }

        var total = Math.Min(0.97, headerScore + contentScore);
        reason = total > 0
            ? $"Header signals + {keywordHits}/{Math.Max(nonEmpty, 1)} sampled cells contain legal keywords."
            : "No legal-description signals detected.";
        return total;
    }
}
