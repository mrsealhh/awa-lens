using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace AwaLens.Core;

/// <summary>工作簿导入格式。</summary>
public enum WorkbookFormat
{
    Csv,
    Tsv,
    Xlsx,
    Xls,
}

/// <summary>Excel 工作簿中的工作表信息（首次解析后缓存或轻量读取）。</summary>
public sealed record WorkbookSheetInfo(string Name, int Index, bool IsActive, int Rows, int Columns);

/// <summary>工作簿解析失败的友好异常（中文消息）。</summary>
public sealed class WorkbookImportException : Exception
{
    public WorkbookImportException(string message) : base(message) { }
}

/// <summary>
/// 文件入口统一解析：CSV / TSV 文本、XLSX（OOXML）、XLS（BIFF8）。
/// 所有实现纯 C#、NativeAOT / WASM 兼容，不引入外部依赖。
/// </summary>
public static class LensWorkbook
{
    /// <summary>允许的最大原始字节数（16 MB），与 LensCsv.MaxChars 的文本上限同量级。</summary>
    public const int MaxBytes = 16 * 1024 * 1024;

    /// <summary>按魔数 + 扩展名识别格式：ZIP 且含 xl/workbook.xml → Xlsx；OLE2 复合文档 D0CF11E0A1B11AE1 → Xls；否则按扩展名 .tsv 判 Tsv，其余 Csv。</summary>
    public static WorkbookFormat DetectFormat(byte[] bytes, string fileName)
    {
        if (bytes is not null && IsZipMagic(bytes) && WorkbookXlsx.HasWorkbookPart(bytes))
        {
            return WorkbookFormat.Xlsx;
        }
        if (bytes is not null && IsOleMagic(bytes))
        {
            return WorkbookFormat.Xls;
        }
        string name = (fileName ?? "").Trim();
        if (name.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tab", StringComparison.OrdinalIgnoreCase))
        {
            return WorkbookFormat.Tsv;
        }
        return WorkbookFormat.Csv;
    }

    /// <summary>列出工作簿中的可见工作表（CSV/TSV 返回一个名为“数据”的伪表；Rows/Columns 允许为 -1 表示未知，轻量读取时可只填名称/索引/激活标记）。</summary>
    public static IReadOnlyList<WorkbookSheetInfo> ListSheets(byte[] bytes, string fileName)
    {
        ValidateBytes(bytes);
        WorkbookFormat format = DetectFormat(bytes, fileName);
        switch (format)
        {
            case WorkbookFormat.Xlsx:
                return RunXlsx(() => WorkbookXlsx.ListSheets(bytes!));
            case WorkbookFormat.Xls:
                return RunXls(() => WorkbookXls.ListSheets(bytes!));
            default:
                if (IsZipMagic(bytes))
                {
                    throw new WorkbookImportException("不是有效的 XLSX 工作簿：缺少 xl/workbook.xml 或文件已损坏。");
                }
                string text = WorkbookSupport.DecodeUtf8(bytes!);
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new WorkbookImportException("文件内容为空，请选择包含表头数据的文件。");
                }
                int rows = -1;
                int cols = -1;
                try
                {
                    ParsedTable table = CsvParser.ParseTable(text, CsvParserMaxRows);
                    rows = table.Rows.Count;
                    cols = table.Columns.Length;
                }
                catch (CsvImportException)
                {
                    // 列表阶段允许仅展示伪表名称，具体错误留到 Parse 抛出。
                }
                return new[] { new WorkbookSheetInfo("数据", 0, true, rows, cols) };
        }
    }

    /// <summary>
    /// 解析文件字节为 LensDataset：
    /// - CSV/TSV：UTF-8（带或不带 BOM）解码后委托 LensCsv.Parse；
    /// - XLSX：读取 xl/workbook.xml + rels 找到首个可见工作表（或 sheetName 指定表）；共享字符串、内联字符串、数值、布尔、公式缓存值；日期样式（内置 numFmtId 14–22 / 45–47 与自定义格式含 y/m/d/h/s）转换；合并单元格值保留左上角；稀疏单元格按列引用补空；
    /// - XLS：BIFF8（OLE2 复合文档）读取首个可见工作表；SST 字符串、LABEL/LABELSST、NUMBER/RK/MULRK、FORMULA 缓存值、BOOLERR、日期 XF/FORMAT；至少支持常见单表数据。
    /// 首行作为表头交给统一 Dataset 构建流程（与 CSV 一致的清洗/画像/洞察/质量分）。空工作簿/无有效工作表/不支持加密或损坏时抛 WorkbookImportException（中文消息）。
    /// </summary>
    public static LensDataset Parse(byte[] bytes, string fileName, string datasetName = "我的数据", string sourceLabel = "Excel 导入", string? sheetName = null)
    {
        ValidateBytes(bytes);
        WorkbookFormat format = DetectFormat(bytes, fileName);
        switch (format)
        {
            case WorkbookFormat.Xlsx:
                return RunXlsx(() => WorkbookXlsx.Parse(bytes!, datasetName, sourceLabel, sheetName));
            case WorkbookFormat.Xls:
                return RunXls(() => WorkbookXls.Parse(bytes!, datasetName, sourceLabel, sheetName));
            default:
                if (IsZipMagic(bytes))
                {
                    throw new WorkbookImportException("不是有效的 XLSX 工作簿：缺少 xl/workbook.xml 或文件已损坏。");
                }
                string text = WorkbookSupport.DecodeUtf8(bytes!);
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new WorkbookImportException("文件内容为空，请选择包含表头数据的文件。");
                }
                try
                {
                    return LensCsv.Parse(text, datasetName, sourceLabel);
                }
                catch (CsvImportException ex)
                {
                    throw new WorkbookImportException(ex.Message);
                }
        }
    }

    private const int CsvParserMaxRows = LensCsv.MaxRows;

    private static void ValidateBytes(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            throw new WorkbookImportException("文件内容为空，请选择有效的文件。");
        }
        if (bytes.Length > MaxBytes)
        {
            throw new WorkbookImportException("文件超过 16MB 上限，请拆分或精简后再导入。");
        }
    }

    private static bool IsZipMagic(byte[] bytes)
    {
        return bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B
            && ((bytes[2] == 0x03 && bytes[3] == 0x04) || (bytes[2] == 0x05 && bytes[3] == 0x06));
    }

    private static bool IsOleMagic(byte[] bytes)
    {
        return bytes.Length >= 8
            && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0
            && bytes[4] == 0xA1 && bytes[5] == 0xB1 && bytes[6] == 0x1A && bytes[7] == 0xE1;
    }

    private static T RunXlsx<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (WorkbookImportException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or IOException or NotSupportedException or ArgumentException or FormatException or OverflowException or IndexOutOfRangeException)
        {
            throw new WorkbookImportException("Excel 文件内容损坏或格式不正确，无法读取。");
        }
    }

    private static T RunXls<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (WorkbookImportException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException or ArgumentException or FormatException or OverflowException or IndexOutOfRangeException)
        {
            throw new WorkbookImportException("该 XLS 文件已损坏或格式不受支持，请另存为 XLSX 后导入。");
        }
    }
}
