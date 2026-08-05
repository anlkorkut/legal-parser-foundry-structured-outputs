using System.Text.Json;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

public interface IParseOrchestrator
{
    ParseJob CreateJob(UploadedFile file, ParseRequest request);
    Task RunAsync(ParseJob job, UploadedFile file, ParseRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Coordinates a parse job: builds the output column set, runs each row through the
/// regex parser and/or Foundry, fills empty output cells (respecting the overwrite
/// toggle), preserves all original data, and produces a downloadable CSV.
/// </summary>
public sealed class ParseOrchestrator : IParseOrchestrator
{
    private readonly IRegexLegalParser _regexParser;
    private readonly IFoundryParser _foundryParser;
    private readonly ISpreadsheetService _spreadsheet;
    private readonly IFileStorage _storage;
    private readonly ILogger<ParseOrchestrator> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public ParseOrchestrator(
        IRegexLegalParser regexParser,
        IFoundryParser foundryParser,
        ISpreadsheetService spreadsheet,
        IFileStorage storage,
        ILogger<ParseOrchestrator> logger)
    {
        _regexParser = regexParser;
        _foundryParser = foundryParser;
        _spreadsheet = spreadsheet;
        _storage = storage;
        _logger = logger;
    }

    public ParseJob CreateJob(UploadedFile file, ParseRequest request)
    {
        var (outputColumns, targetColumnMap) = request.ParserMode == ParserMode.RegexVsFoundry
            ? BuildComparisonOutputColumns(file.Data.Columns)
            : BuildOutputColumns(file.Data.Columns);
        var timestamp = DateTimeOffset.UtcNow;
        var jobId = Guid.NewGuid().ToString("N");
        var outputFileName = request.ParserMode == ParserMode.RegexVsFoundry
            ? $"valuecheck_regex_foundry_compare_{timestamp:yyyyMMdd_HHmmss}.csv"
            : $"valuecheck_parsed_{timestamp:yyyyMMdd_HHmmss}.csv";

        return new ParseJob
        {
            ParseJobId = jobId,
            OutputColumns = outputColumns,
            OutputFileName = outputFileName,
            TargetColumnMap = targetColumnMap,
            Status = new ParseJobStatus
            {
                ParseJobId = jobId,
                Status = ParseStatus.Running,
                TotalRows = file.Data.RowCount,
                ProcessedRows = 0,
                SuccessRows = 0,
                WarningRows = 0,
                FailedRows = 0,
                OutputFileName = outputFileName,
            },
        };
    }

    public async Task RunAsync(ParseJob job, UploadedFile file, ParseRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var data = file.Data;
            var outputColumns = job.OutputColumns;
            var targetColumnMap = job.TargetColumnMap;

            if (!_foundryParser.IsConfigured && request.ParserMode is ParserMode.Foundry or ParserMode.RegexVsFoundry)
            {
                _logger.LogWarning("{Mode} mode requested but Foundry is not configured; Foundry-side rows will be marked failed.", request.ParserMode);
            }

            // Process rows with bounded parallelism (Foundry calls are I/O-bound), updating
            // the job status live so the UI can show real progress.
            var results = new ParsedRow[data.Rows.Count];
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = request.ParserMode is ParserMode.Foundry or ParserMode.RegexVsFoundry ? 8 : 6,
                CancellationToken = cancellationToken,
            };
            var sync = new object();

            await Parallel.ForEachAsync(Enumerable.Range(0, data.Rows.Count), parallelOptions, async (i, ct) =>
            {
                var row = await ProcessRowAsync(i, data.Rows[i], outputColumns, targetColumnMap, request, ct);
                results[i] = row;

                lock (sync)
                {
                    job.Status.ProcessedRows++;
                    switch (row.Status)
                    {
                        case "parsed": job.Status.SuccessRows++; break;
                        case "warning": job.Status.WarningRows++; break;
                        case "skipped_empty": job.Status.SkippedEmptyRows++; break;
                        default: job.Status.FailedRows++; break;
                    }

                    if (request.ParserMode == ParserMode.RegexVsFoundry)
                    {
                        if (row.Result.ParseMethod != "skipped_empty")
                        {
                            job.Status.RegexRows++;
                            if (row.Cells.TryGetValue("parse_method_foundry", out var foundryMethod) &&
                                foundryMethod == "foundry")
                            {
                                job.Status.FoundryRows++;
                            }
                        }
                    }
                    else if (row.Result.ParseMethod is "foundry" or "regex_plus_foundry")
                    {
                        job.Status.FoundryRows++;
                        if (row.Status == "parsed") job.Status.FoundryAcceptedClean++;
                        else if (row.Status == "warning") job.Status.FoundryAcceptedReview++;
                    }
                    else if (row.Result.ParseMethod == "regex")
                    {
                        job.Status.RegexRows++;
                        if (row.Status == "parsed") job.Status.RegexAcceptedClean++;
                        else if (row.Status == "warning") job.Status.RegexAcceptedReview++;
                    }
                }
            });

            // Assemble rows in original order.
            job.Rows.AddRange(results);

            // Generate the CSV from output columns + filled rows, then persist it.
            var rowDicts = job.Rows.Select(r => r.Cells).ToList();
            job.GeneratedCsv = _spreadsheet.WriteCsv(outputColumns, rowDicts);

            try
            {
                await _storage.SaveAsync("generated", job.OutputFileName, job.GeneratedCsv, "text/csv", cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not persist generated CSV to storage; it remains available for download in-memory.");
            }

            job.Status.Status = ParseStatus.Completed;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Parse job {JobId} failed.", job.ParseJobId);
            job.Status.Status = ParseStatus.Failed;
            job.Status.Error = ex.Message;
        }
    }

    private async Task<ParsedRow> ProcessRowAsync(
        int index,
        Dictionary<string, string?> originalRow,
        List<string> outputColumns,
        IReadOnlyDictionary<string, string> targetColumnMap,
        ParseRequest request,
        CancellationToken ct)
    {
        // Preserve all original cells; ensure every output column key exists.
        var cells = new Dictionary<string, string?>(originalRow, StringComparer.Ordinal);
        foreach (var col in outputColumns)
        {
            cells.TryAdd(col, originalRow.TryGetValue(col, out var existing) ? existing : null);
        }

        var legalText = originalRow.TryGetValue(request.LegalDescriptionColumn, out var lt) ? lt?.Trim() : null;

        if (request.ParserMode == ParserMode.RegexVsFoundry)
        {
            return await ProcessComparisonRowAsync(index, cells, legalText, targetColumnMap, ct);
        }

        LegalParseResult result;
        string? foundryRawJson = null;

        if (string.IsNullOrWhiteSpace(legalText))
        {
            result = new LegalParseResult
            {
                ParseMethod = "skipped_empty",
                NeedsReview = true,
                ReviewReason = "Legal description cell is blank.",
                Confidence = 0,
            };
        }
        else
        {
            (result, foundryRawJson) = await ParseRowAsync(legalText, request.ParserMode, ct);
        }

        var filledColumns = ApplyResult(cells, result, targetColumnMap, request.OverwriteExistingValues);

        var status = result.ParseMethod == "skipped_empty"
            ? "skipped_empty"
            : result.ParseMethod == "failed"
            ? "failed"
            : result.NeedsReview ? "warning" : "parsed";

        return new ParsedRow
        {
            RowNumber = index + 1,
            Cells = cells,
            LegalDescription = legalText ?? string.Empty,
            Result = result,
            Status = status,
            FilledColumns = filledColumns,
            FoundryRawJson = foundryRawJson,
        };
    }

    private async Task<ParsedRow> ProcessComparisonRowAsync(
        int index,
        Dictionary<string, string?> cells,
        string? legalText,
        IReadOnlyDictionary<string, string> targetColumnMap,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(legalText))
        {
            var skipped = new LegalParseResult
            {
                ParseMethod = "skipped_empty",
                NeedsReview = true,
                ReviewReason = "Legal description cell is blank.",
                Confidence = 0,
            };

            var skippedFilled = new List<string>();
            skippedFilled.AddRange(ApplyResult(cells, skipped, targetColumnMap, true, "regex"));
            skippedFilled.AddRange(ApplyResult(cells, skipped, targetColumnMap, true, "foundry"));

            return new ParsedRow
            {
                RowNumber = index + 1,
                Cells = cells,
                LegalDescription = string.Empty,
                Result = skipped,
                Status = "skipped_empty",
                FilledColumns = skippedFilled.Distinct().ToList(),
                FoundryRawJson = null,
            };
        }

        var regexResult = _regexParser.Parse(legalText).Result;
        LegalParseResult foundryResult;
        string? foundryRawJson = null;

        if (!_foundryParser.IsConfigured)
        {
            foundryResult = FoundryFailure("Regex vs Foundry comparison mode is selected, but Foundry is not configured.");
        }
        else
        {
            try
            {
                var foundry = await _foundryParser.ParseAsync(legalText, ct);
                foundryResult = foundry.Result;
                foundryRawJson = foundry.RawJson;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Foundry parse failed (Regex vs Foundry comparison mode).");
                foundryResult = FoundryFailure($"Foundry call failed: {ex.Message}");
            }
        }

        var filledColumns = new List<string>();
        filledColumns.AddRange(ApplyResult(cells, regexResult, targetColumnMap, true, "regex"));
        filledColumns.AddRange(ApplyResult(cells, foundryResult, targetColumnMap, true, "foundry"));

        var combined = BuildComparisonSummary(regexResult, foundryResult);
        var status = regexResult.ParseMethod == "failed" && foundryResult.ParseMethod == "failed"
            ? "failed"
            : combined.NeedsReview ? "warning" : "parsed";

        return new ParsedRow
        {
            RowNumber = index + 1,
            Cells = cells,
            LegalDescription = legalText,
            Result = combined,
            Status = status,
            FilledColumns = filledColumns.Distinct().ToList(),
            FoundryRawJson = foundryRawJson,
        };
    }

    private async Task<(LegalParseResult result, string? rawJson)> ParseRowAsync(
        string legalText,
        ParserMode mode,
        CancellationToken ct)
    {
        if (mode == ParserMode.Foundry)
        {
            // AI-only: use Foundry exclusively. Never fall back to regex.
            if (!_foundryParser.IsConfigured)
            {
                return (FoundryFailure("AI-only (Foundry) mode is selected, but Foundry is not configured."), null);
            }

            try
            {
                var foundry = await _foundryParser.ParseAsync(legalText, ct);
                return (foundry.Result, foundry.RawJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Foundry parse failed (AI-only mode).");
                return (FoundryFailure($"Foundry call failed: {ex.Message}"), null);
            }
        }

        // RegexPlusFoundry: deterministic first, escalate only when needed.
        var outcome = _regexParser.Parse(legalText);
        if (outcome.SufficientForRegexOnly)
        {
            return (outcome.Result, null);
        }

        if (_foundryParser.IsConfigured)
        {
            try
            {
                var foundry = await _foundryParser.ParseAsync(legalText, ct);
                foundry.Result.ParseMethod = "regex_plus_foundry";
                return (foundry.Result, foundry.RawJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Foundry escalation failed; keeping regex result.");
                AppendReviewReason(outcome.Result, "Foundry escalation failed; regex result retained.");
                return (outcome.Result, null);
            }
        }

        AppendReviewReason(outcome.Result, "Foundry not configured; regex result retained for review.");
        return (outcome.Result, null);
    }

    /// <summary>Writes parsed values into the row, respecting the overwrite toggle. Returns filled column names.</summary>
    private static List<string> ApplyResult(
        Dictionary<string, string?> cells,
        LegalParseResult result,
        IReadOnlyDictionary<string, string> targetColumnMap,
        bool overwrite,
        string? suffix = null)
    {
        var filled = new List<string>();
        foreach (var (canonical, value) in result.ToColumnValues())
        {
            var targetKey = suffix is null ? canonical : $"{canonical}_{suffix}";
            if (!targetColumnMap.TryGetValue(targetKey, out var targetColumn))
            {
                continue;
            }

            if (value is null)
            {
                continue;
            }

            var hasExisting = cells.TryGetValue(targetColumn, out var existing) && !string.IsNullOrWhiteSpace(existing);
            if (hasExisting && !overwrite)
            {
                continue;
            }

            cells[targetColumn] = value;
            filled.Add(targetColumn);
        }

        // parse_method is metadata we always record.
        var parseMethodKey = suffix is null ? "parse_method" : $"parse_method_{suffix}";
        if (targetColumnMap.TryGetValue(parseMethodKey, out var pmColumn))
        {
            cells[pmColumn] = result.ParseMethod;
            if (!filled.Contains(pmColumn))
            {
                filled.Add(pmColumn);
            }
        }

        return filled;
    }

    /// <summary>Original columns first; appends any canonical output columns that are missing.</summary>
    private static (List<string> outputColumns, Dictionary<string, string> targetMap) BuildOutputColumns(IReadOnlyList<string> originalColumns)
    {
        var outputColumns = new List<string>(originalColumns);
        var targetMap = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var canonical in LegalColumns.OutputColumns)
        {
            var existing = originalColumns.FirstOrDefault(c =>
                LegalColumns.Normalize(c) == LegalColumns.Normalize(canonical));

            if (existing is not null)
            {
                targetMap[canonical] = existing;
            }
            else
            {
                outputColumns.Add(canonical);
                targetMap[canonical] = canonical;
            }
        }

        return (outputColumns, targetMap);
    }

    /// <summary>
    /// Original columns first; appends each parser output column as adjacent regex/foundry pairs.
    /// Example: Lot_regex, Lot_foundry, Block_regex, Block_foundry.
    /// </summary>
    private static (List<string> outputColumns, Dictionary<string, string> targetMap) BuildComparisonOutputColumns(IReadOnlyList<string> originalColumns)
    {
        var outputColumns = new List<string>(originalColumns);
        var targetMap = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var canonical in LegalColumns.OutputColumns)
        {
            foreach (var suffix in new[] { "regex", "foundry" })
            {
                var comparisonColumn = $"{canonical}_{suffix}";
                var existing = originalColumns.FirstOrDefault(c =>
                    LegalColumns.Normalize(c) == LegalColumns.Normalize(comparisonColumn));

                if (existing is not null)
                {
                    targetMap[comparisonColumn] = existing;
                }
                else
                {
                    outputColumns.Add(comparisonColumn);
                    targetMap[comparisonColumn] = comparisonColumn;
                }
            }
        }

        return (outputColumns, targetMap);
    }

    private static LegalParseResult BuildComparisonSummary(LegalParseResult regexResult, LegalParseResult foundryResult)
    {
        var reviewReasons = new List<string>();
        if (regexResult.NeedsReview && !string.IsNullOrWhiteSpace(regexResult.ReviewReason))
        {
            reviewReasons.Add($"Regex: {regexResult.ReviewReason}");
        }

        if (foundryResult.NeedsReview && !string.IsNullOrWhiteSpace(foundryResult.ReviewReason))
        {
            reviewReasons.Add($"Foundry: {foundryResult.ReviewReason}");
        }

        var foundryFailed = foundryResult.ParseMethod == "failed";
        if (foundryFailed && reviewReasons.Count == 0)
        {
            reviewReasons.Add("Foundry comparison failed.");
        }

        return new LegalParseResult
        {
            ParseMethod = "regex_vs_foundry",
            NeedsReview = regexResult.NeedsReview || foundryResult.NeedsReview || foundryFailed,
            ReviewReason = string.Join(" ", reviewReasons.Distinct()),
            Confidence = Math.Min(regexResult.Confidence, foundryResult.Confidence),
            SourceSpans = regexResult.SourceSpans.Concat(foundryResult.SourceSpans).ToList(),
        };
    }

    private static void AppendReviewReason(LegalParseResult result, string reason)
    {
        result.NeedsReview = true;
        result.ReviewReason = string.IsNullOrWhiteSpace(result.ReviewReason)
            ? reason
            : $"{result.ReviewReason} {reason}";
    }

    /// <summary>Builds a failed result for AI-only mode (no regex fallback).</summary>
    private static LegalParseResult FoundryFailure(string reason) => new()
    {
        ParseMethod = "failed",
        NeedsReview = true,
        Confidence = 0,
        ReviewReason = reason,
    };
}
