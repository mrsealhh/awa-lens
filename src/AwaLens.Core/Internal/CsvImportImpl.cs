using System;
using System.Globalization;

namespace AwaLens.Core;

internal static class CsvImportImpl
{
    public static LensDataset Parse(string? csvText, string name, string sourceLabel)
    {
        if (csvText is null) throw new CsvImportException("CSV 内容为空，请粘贴或导入包含表头的数据。");
        if (csvText.Length > 0 && csvText[0] == '\uFEFF') csvText = csvText.Substring(1);
        if (string.IsNullOrWhiteSpace(csvText)) throw new CsvImportException("CSV 内容为空，请粘贴或导入包含表头的数据。");
        if (csvText.Length > LensCsv.MaxChars)
        {
            throw new CsvImportException($"文本超过 16MB 上限（最多 {LensCsv.MaxChars.ToString("N0", CultureInfo.InvariantCulture)} 个字符，当前 {csvText.Length.ToString("N0", CultureInfo.InvariantCulture)} 个字符），请拆分后再导入。");
        }

        ParsedTable table = CsvParser.ParseTable(csvText, LensCsv.MaxRows);
        if (table.Rows.Count > LensCsv.MaxRows)
        {
            throw new CsvImportException($"数据行数超过 20万行 上限（最多 200000 行），请先筛选或拆分后再导入。");
        }

        string displayName = string.IsNullOrWhiteSpace(name) ? "我的数据" : name;
        string label = sourceLabel ?? "";
        var info = new DatasetInfo(
            Id: "custom",
            Name: displayName,
            Subtitle: label,
            Description: $"来自导入的 {table.Rows.Count} 行 × {table.Columns.Length} 列数据",
            Badge: "导入",
            Rows: table.Rows.Count,
            Columns: table.Columns.Length,
            AccentHex: "#D97706");

        return DatasetBuilder.Build(info, table.Columns, table.Rows, table.ParseWarnings);
    }

    /// <summary>加载内置示例：解析逻辑与导入一致，但使用固定的 DatasetInfo 元数据。</summary>
    public static LensDataset ParseWithInfo(string csvText, DatasetInfo info)
    {
        if (csvText.Length > 0 && csvText[0] == '\uFEFF') csvText = csvText.Substring(1);
        ParsedTable table = CsvParser.ParseTable(csvText, int.MaxValue);
        return DatasetBuilder.Build(info, table.Columns, table.Rows, table.ParseWarnings);
    }
}
