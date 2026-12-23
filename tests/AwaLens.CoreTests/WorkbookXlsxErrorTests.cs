using System;
using System.Collections.Generic;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xlsx_AltWorkbookPathViaRels_IsDetectedAndParsed()
    {
        byte[] bytes = FixtureBytes("xlsx_alt_path.xlsx");
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "alt.xlsx"));
        IReadOnlyList<WorkbookSheetInfo> sheets = LensWorkbook.ListSheets(bytes, "alt.xlsx");
        Assert.Equal("自定义路径", Assert.Single(sheets).Name);
        LensDataset ds = LensWorkbook.Parse(bytes, "alt.xlsx");
        Assert.Equal(["列A", "列B"], ds.Columns);
        Assert.Equal("值1", ds.GetRaw(0, 0));
        Assert.Equal("7", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Xlsx_AllHiddenSheets_ListEmptyAndParseThrows()
    {
        byte[] bytes = FixtureBytes("xlsx_all_hidden.xlsx");
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "hidden.xlsx"));
        Assert.Empty(LensWorkbook.ListSheets(bytes, "hidden.xlsx"));
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(bytes, "hidden.xlsx"));
        Assert.Contains("可见", ex.Message);
    }

    [Fact]
    public void Xlsx_EmptySheet_ThrowsFriendlyMessage()
    {
        byte[] bytes = FixtureBytes("xlsx_empty.xlsx");
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "empty.xlsx"));
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(bytes, "empty.xlsx"));
        Assert.Contains("为空", ex.Message);
        Assert.Contains("空表", ex.Message);
    }

    [Fact]
    public void Xlsx_ZipWithoutWorkbook_ParseThrowsClearWorkbookException()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xlsx_no_workbook.xlsx"), "xlsx_no_workbook.xlsx"));
        Assert.Contains("XLSX", ex.Message);
    }

    [Fact]
    public void Xlsx_CorruptZip_ThrowsWorkbookImportExceptionNotRaw()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xlsx_corrupt.xlsx"), "xlsx_corrupt.xlsx"));
        Assert.Contains("XLSX", ex.Message);
        Assert.Throws<WorkbookImportException>(() => LensWorkbook.ListSheets(FixtureBytes("xlsx_corrupt.xlsx"), "xlsx_corrupt.xlsx"));
    }

    [Fact]
    public void Xlsx_ParseIgnoresExtension_UsesContent()
    {
        LensDataset normal = LensWorkbook.Parse(FixtureBytes("xlsx_basic.xlsx"), "book.xlsx");
        LensDataset renamed = LensWorkbook.Parse(FixtureBytes("xlsx_basic.xlsx"), "book.csv");
        Assert.Equal(normal.Columns, renamed.Columns);
        Assert.Equal(normal.Rows.Count, renamed.Rows.Count);
        Assert.Equal(normal.GetRaw(0, 0), renamed.GetRaw(0, 0));
        Assert.Equal("Excel", renamed.Info.Badge);
    }
}
