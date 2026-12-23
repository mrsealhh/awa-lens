using System;
using System.Collections.Generic;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xls_ListSheets_ExcludesHiddenAndUsesFirstVisibleActive()
    {
        IReadOnlyList<WorkbookSheetInfo> sheets = LensWorkbook.ListSheets(FixtureBytes("xls_sheets.xls"), "xls_sheets.xls");
        Assert.Equal(["汇总", "明细"], sheets.Select(s => s.Name).ToArray());
        Assert.Equal(0, sheets[0].Index);
        Assert.Equal(2, sheets[1].Index);
        Assert.True(sheets[0].IsActive);
        Assert.False(sheets[1].IsActive);
        Assert.All(sheets, s => Assert.Equal(-1, s.Rows));
        Assert.All(sheets, s => Assert.Equal(-1, s.Columns));
    }

    [Fact]
    public void Xls_Parse_DefaultPicksFirstVisibleSheet()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xls_sheets.xls"), "xls_sheets.xls");
        Assert.Equal(["地区", "金额"], ds.Columns);
        Assert.Equal("华东", ds.GetRaw(0, 0));
        Assert.Equal("200", ds.GetRaw(1, 1));
    }

    [Fact]
    public void Xls_Parse_SelectVisibleAndHiddenSheetByName()
    {
        LensDataset detail = LensWorkbook.Parse(FixtureBytes("xls_sheets.xls"), "xls_sheets.xls", sheetName: "明细");
        Assert.Equal("苹果", detail.GetRaw(0, 0));
        Assert.Equal("5", detail.GetRaw(1, 1));
        LensDataset hidden = LensWorkbook.Parse(FixtureBytes("xls_sheets.xls"), "xls_sheets.xls", sheetName: " 隐藏表 ");
        Assert.Equal(["秘密", "值"], hidden.Columns);
        Assert.Equal("A", hidden.GetRaw(0, 0));
    }

    [Fact]
    public void Xls_Parse_UnknownSheet_ListsAvailableNames()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xls_sheets.xls"), "xls_sheets.xls", sheetName: "不存在"));
        Assert.Contains("未找到工作表", ex.Message);
        Assert.Contains("汇总", ex.Message);
        Assert.Contains("隐藏表", ex.Message);
        Assert.Contains("明细", ex.Message);
    }
}
