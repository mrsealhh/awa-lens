using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AwaLens.Core;

internal sealed class XlsSheetEntry
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public bool Hidden { get; init; }
    public bool IsWorksheet { get; init; }
    public int Offset { get; init; }
}

internal sealed class XlsWorkbook
{
    public List<XlsSheetEntry> Sheets { get; } = new();
    public List<string> Sst { get; } = new();
    public Dictionary<int, string> Formats { get; } = new();
    public List<int> XfFormatIds { get; } = new();
    public bool Date1904 { get; set; }
    public int ActiveTab { get; set; } = -1;

    public bool IsDateStyle(int xfIndex)
    {
        if (xfIndex < 0 || xfIndex >= XfFormatIds.Count) return false;
        return WorkbookSupport.IsDateFormat(XfFormatIds[xfIndex], Formats);
    }
}

/// <summary>传统 .xls（BIFF8 / OLE2）读取：工作簿全局记录、SST 跨 CONTINUE、XF/FORMAT 日期样式。</summary>
internal static partial class WorkbookXls
{
    private const string BadXls = "该 XLS 文件已损坏或不是有效的 Excel 工作簿，请另存为 XLSX 后导入。";
    private const string EncryptedXls = "该 XLS 文件已加密，请先取消密码保护或另存为 XLSX 后导入。";
    private const string OldBiff = "该 XLS 文件为较旧或不受支持的 BIFF 格式（仅支持 BIFF8），请用 Excel 另存为 XLSX 后导入。";

    public static IReadOnlyList<WorkbookSheetInfo> ListSheets(byte[] bytes)
    {
        byte[] stream = WorkbookCfb.ReadWorkbookStream(bytes);
        XlsWorkbook wb = ReadGlobals(stream);
        int active = PickActiveIndex(wb);
        var result = new List<WorkbookSheetInfo>();
        for (int i = 0; i < wb.Sheets.Count; i++)
        {
            XlsSheetEntry s = wb.Sheets[i];
            if (s.Hidden || !s.IsWorksheet) continue;
            result.Add(new WorkbookSheetInfo(s.Name, s.Index, s.Index == active, -1, -1));
        }
        return result;
    }

    public static LensDataset Parse(byte[] bytes, string datasetName, string sourceLabel, string? sheetName)
    {
        byte[] stream = WorkbookCfb.ReadWorkbookStream(bytes);
        XlsWorkbook wb = ReadGlobals(stream);
        XlsSheetEntry? selected = SelectSheet(wb, sheetName);
        if (selected is null)
        {
            throw new WorkbookImportException("工作簿中没有可见的工作表，请取消隐藏或选择其他文件。");
        }
        if (!selected.IsWorksheet)
        {
            throw new WorkbookImportException($"工作表「{selected.Name}」不是数据表，无法导入。");
        }
        SheetGrid grid = ParseSheet(stream, wb, selected);
        if (grid.IsEmpty)
        {
            throw new WorkbookImportException($"工作表「{selected.Name}」为空，没有可导入的数据。");
        }
        return WorkbookSupport.BuildDataset(grid.ToRecords(), datasetName, sourceLabel);
    }

    private static int PickActiveIndex(XlsWorkbook wb)
    {
        if (wb.ActiveTab >= 0 && wb.ActiveTab < wb.Sheets.Count && !wb.Sheets[wb.ActiveTab].Hidden && wb.Sheets[wb.ActiveTab].IsWorksheet)
        {
            return wb.Sheets[wb.ActiveTab].Index;
        }
        for (int i = 0; i < wb.Sheets.Count; i++)
        {
            if (!wb.Sheets[i].Hidden && wb.Sheets[i].IsWorksheet) return wb.Sheets[i].Index;
        }
        return -1;
    }

    private static XlsSheetEntry? SelectSheet(XlsWorkbook wb, string? sheetName)
    {
        if (wb.Sheets.Count == 0)
        {
            throw new WorkbookImportException("工作簿中没有工作表，无法导入。");
        }
        if (!string.IsNullOrWhiteSpace(sheetName))
        {
            string wanted = sheetName!.Trim();
            foreach (XlsSheetEntry s in wb.Sheets)
            {
                if (string.Equals(s.Name.Trim(), wanted, StringComparison.Ordinal)) return s;
            }
            string names = string.Join("、", wb.Sheets.ConvertAll(s => s.Name));
            throw new WorkbookImportException($"未找到工作表「{wanted}」，可用工作表：{names}。");
        }
        foreach (XlsSheetEntry s in wb.Sheets)
        {
            if (!s.Hidden && s.IsWorksheet) return s;
        }
        return null;
    }
}
