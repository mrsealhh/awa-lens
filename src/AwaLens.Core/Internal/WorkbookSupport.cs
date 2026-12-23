using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AwaLens.Core;

/// <summary>工作簿解析公共辅助：日期格式识别、Excel 序列号转换、网格整理与错误包装。</summary>
internal static class WorkbookSupport
{
    public const int MaxEntryBytes = 64 * 1024 * 1024;
    public const int MaxCells = 300_000;

    /// <summary>Excel 内置日期/时间 numFmtId（含中日韩日期格式）。</summary>
    public static bool IsBuiltinDateFormat(int numFmtId)
    {
        return (numFmtId >= 14 && numFmtId <= 22)
            || (numFmtId >= 27 && numFmtId <= 36)
            || numFmtId == 45 || numFmtId == 46 || numFmtId == 47
            || (numFmtId >= 50 && numFmtId <= 58);
    }

    public static bool IsDateFormat(int numFmtId, IReadOnlyDictionary<int, string>? customFormats)
    {
        if (IsBuiltinDateFormat(numFmtId)) return true;
        if (customFormats is not null && customFormats.TryGetValue(numFmtId, out string? code))
        {
            return FormatCodeLooksLikeDate(code);
        }
        return false;
    }

    /// <summary>判断数字格式代码是否日期/时间格式：剔除引号文本、转义字符、占位符与 [..] 后检测 y/m/d/h/s。</summary>
    public static bool FormatCodeLooksLikeDate(string? formatCode)
    {
        if (string.IsNullOrEmpty(formatCode)) return false;
        const char Quote = (char)34;
        const char Backslash = (char)92;
        int n = formatCode.Length;
        for (int i = 0; i < n; i++)
        {
            char c = formatCode[i];
            if (c == Quote)
            {
                i++;
                while (i < n && formatCode[i] != Quote)
                {
                    if (formatCode[i] == Backslash && i + 1 < n) i++;
                    i++;
                }
                continue;
            }
            if (c == Backslash || c == '_' || c == '*')
            {
                i++;
                continue;
            }
            if (c == '[')
            {
                int start = i + 1;
                int end = formatCode.IndexOf(']', start);
                if (end < 0) break;
                bool elapsed = end > start;
                for (int k = start; k < end; k++)
                {
                    char b = formatCode[k];
                    if (b != 'h' && b != 'H' && b != 'm' && b != 'M' && b != 's' && b != 'S')
                    {
                        elapsed = false;
                        break;
                    }
                }
                if (elapsed) return true;
                i = end;
                continue;
            }
            char lower = char.ToLowerInvariant(c);
            if (lower == 'y' || lower == 'm' || lower == 'd' || lower == 'h' || lower == 's')
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Excel 序列号（1900 或 1904 日期系统）转友好的日期/时间文本；无法转换返回 null。</summary>
    public static string? ExcelSerialToText(double serial, bool date1904)
    {
        if (double.IsNaN(serial) || double.IsInfinity(serial)) return null;
        try
        {
            DateTime dt;
            if (date1904)
            {
                if (serial < 0 || serial >= 2957004) return null;
                dt = new DateTime(1904, 1, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(serial);
            }
            else
            {
                if (serial < 0 || serial >= 2958466) return null;
                // Excel 1900 日期系统包含虚构的 1900-02-29（序列号 60）。
                if (serial >= 60)
                {
                    dt = new DateTime(1899, 12, 30, 0, 0, 0, DateTimeKind.Unspecified).AddDays(serial);
                }
                else
                {
                    dt = new DateTime(1899, 12, 31, 0, 0, 0, DateTimeKind.Unspecified).AddDays(serial);
                }
            }
            long ticks = (long)Math.Round(dt.Ticks / (double)TimeSpan.TicksPerSecond) * TimeSpan.TicksPerSecond;
            if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks) return null;
            dt = new DateTime(ticks, DateTimeKind.Unspecified);
            return FormatDateTime(dt);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public static string FormatDateTime(DateTime dt)
    {
        if (dt.TimeOfDay == TimeSpan.Zero)
        {
            return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        if (dt.Second == 0)
        {
            return dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
        return dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>OOXML t="d" 的 ISO 日期文本转友好日期文本；解析失败时原样返回。</summary>
    public static string IsoDateToText(string raw)
    {
        string s = raw.Trim();
        if (s.Length == 0) return "";
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime dt))
        {
            return FormatDateTime(dt);
        }
        return raw;
    }

    public static string DecodeUtf8(byte[] bytes)
    {
        var encoding = new UTF8Encoding(false, false);
        string text = encoding.GetString(bytes);
        if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
        return text;
    }

    /// <summary>把工作簿网格记录交给统一 Dataset 流程，异常统一包装为 WorkbookImportException。</summary>
    public static LensDataset BuildDataset(List<string[]> records, string datasetName, string sourceLabel)
    {
        if (records.Count == 0)
        {
            throw new WorkbookImportException("工作簿为空，没有可导入的数据。");
        }
        try
        {
            return CsvImportImpl.ParseRecords(records, datasetName, sourceLabel, "Excel");
        }
        catch (CsvImportException ex)
        {
            throw new WorkbookImportException(ex.Message);
        }
    }
}

/// <summary>工作表网格：按行列索引存放非空单元格文本，最后生成矩形记录交给统一表头/画像流程。</summary>
internal sealed class SheetGrid
{
    private readonly SortedDictionary<int, SortedDictionary<int, string>> _rows = new();
    private int _cellCount;
    private int _maxColumn = -1;

    public int NonEmptyCells => _cellCount;

    public void Add(int row, int column, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        if (row < 0 || column < 0) return;
        _cellCount++;
        if (_cellCount > WorkbookSupport.MaxCells)
        {
            throw new WorkbookImportException("工作表单元格数量超过 300,000 个上限，请拆分或精简后再导入。");
        }
        if (!_rows.TryGetValue(row, out SortedDictionary<int, string>? cells))
        {
            cells = new SortedDictionary<int, string>();
            _rows.Add(row, cells);
        }
        cells[column] = value;
        if (column > _maxColumn) _maxColumn = column;
    }

    public bool IsEmpty => _rows.Count == 0;

    public List<string[]> ToRecords()
    {
        var records = new List<string[]>(_rows.Count);
        if (_rows.Count == 0) return records;
        int width = _maxColumn + 1;
        foreach (KeyValuePair<int, SortedDictionary<int, string>> rowKv in _rows)
        {
            var row = new string[width];
            for (int c = 0; c < width; c++) row[c] = "";
            foreach (KeyValuePair<int, string> cell in rowKv.Value)
            {
                if (cell.Key >= 0 && cell.Key < width) row[cell.Key] = cell.Value;
            }
            records.Add(row);
        }
        return records;
    }
}
