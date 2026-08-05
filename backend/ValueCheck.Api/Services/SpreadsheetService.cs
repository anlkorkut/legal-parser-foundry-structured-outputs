using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

public interface ISpreadsheetService
{
    SpreadsheetData Read(byte[] content, string fileName);
    byte[] WriteCsv(IReadOnlyList<string> columns, IReadOnlyList<Dictionary<string, string?>> rows);
}

/// <summary>
/// Reads CSV and XLSX files into a uniform <see cref="SpreadsheetData"/> structure and
/// writes CSV output. Only the first worksheet of an XLSX is read (POC scope).
/// </summary>
public sealed class SpreadsheetService : ISpreadsheetService
{
    public SpreadsheetData Read(byte[] content, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".csv" => ReadCsv(content),
            ".xlsx" => ReadXlsx(content),
            _ => throw new NotSupportedException($"Unsupported file type '{ext}'. Only .csv and .xlsx are accepted.")
        };
    }

    private static SpreadsheetData ReadCsv(byte[] content)
    {
        var data = new SpreadsheetData();
        using var stream = new MemoryStream(content);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            DetectColumnCountChanges = false,
            MissingFieldFound = null,
            BadDataFound = null,
            TrimOptions = TrimOptions.Trim,
        };
        using var csv = new CsvReader(reader, config);

        if (!csv.Read() || !csv.ReadHeader())
        {
            return data;
        }

        data.Columns = (csv.HeaderRecord ?? Array.Empty<string>())
            .Select((h, i) => string.IsNullOrWhiteSpace(h) ? $"Column{i + 1}" : h.Trim())
            .ToList();

        while (csv.Read())
        {
            var row = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (var i = 0; i < data.Columns.Count; i++)
            {
                var value = csv.TryGetField<string>(i, out var field) ? field : null;
                row[data.Columns[i]] = string.IsNullOrEmpty(value) ? null : value;
            }

            data.Rows.Add(row);
        }

        return data;
    }

    private static SpreadsheetData ReadXlsx(byte[] content)
    {
        var data = new SpreadsheetData();
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault();
        if (worksheet is null)
        {
            return data;
        }

        var range = worksheet.RangeUsed();
        if (range is null)
        {
            return data;
        }

        var rows = range.RowsUsed().ToList();
        if (rows.Count == 0)
        {
            return data;
        }

        var headerRow = rows[0];
        var colCount = headerRow.CellCount();
        for (var c = 1; c <= colCount; c++)
        {
            var header = headerRow.Cell(c).GetString().Trim();
            data.Columns.Add(string.IsNullOrWhiteSpace(header) ? $"Column{c}" : header);
        }

        for (var r = 1; r < rows.Count; r++)
        {
            var excelRow = rows[r];
            var row = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (var c = 1; c <= colCount; c++)
            {
                var value = excelRow.Cell(c).GetString();
                row[data.Columns[c - 1]] = string.IsNullOrEmpty(value) ? null : value;
            }

            data.Rows.Add(row);
        }

        return data;
    }

    public byte[] WriteCsv(IReadOnlyList<string> columns, IReadOnlyList<Dictionary<string, string?>> rows)
    {
        using var stream = new MemoryStream();
        // UTF-8 with BOM so Excel opens accented characters correctly.
        using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true))
        using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
        {
            foreach (var column in columns)
            {
                csv.WriteField(column);
            }

            csv.NextRecord();

            foreach (var row in rows)
            {
                foreach (var column in columns)
                {
                    csv.WriteField(row.TryGetValue(column, out var value) ? value ?? string.Empty : string.Empty);
                }

                csv.NextRecord();
            }
        }

        return stream.ToArray();
    }
}
