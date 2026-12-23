using System;
using System.Collections.Generic;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xlsx_BasicTypes_ColumnsKindsAndValues()
    {
        byte[] bytes = FixtureBytes("xlsx_basic.xlsx");
        LensDataset ds = LensWorkbook.Parse(bytes, "xlsx_basic.xlsx", "基础表", "Excel 导入");
        Assert.Equal(["姓名", "年龄", "销售额", "是否VIP", "入职日期", "更新时间"], ds.Columns);
        Assert.Equal(
            [ColumnKind.Text, ColumnKind.Integer, ColumnKind.Decimal, ColumnKind.Boolean, ColumnKind.Date, ColumnKind.Date],
            ds.Kinds);
        Assert.Equal(3, ds.RowCount);
        Assert.Equal("张三", ds.GetRaw(0, 0));
        Assert.Equal("28", ds.GetRaw(0, 1));
        Assert.Equal("1234.5", ds.GetRaw(0, 2));
        Assert.Equal("true", ds.GetRaw(0, 3));
        Assert.Equal("2023-05-01", ds.GetRaw(0, 4));
        Assert.Equal("2023-05-01 09:30", ds.GetRaw(0, 5));
        Assert.Equal("false", ds.GetRaw(1, 3));
        Assert.Equal("2024-01-15 14:05:06", ds.GetRaw(1, 5));
        Assert.Equal("2022-12-31", ds.GetRaw(2, 4));
    }

    [Fact]
    public void Xlsx_BasicTypes_InfoBadgeInsightsAndQuality()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_basic.xlsx"), "xlsx_basic.xlsx", "基础表", "Excel 导入");
        Assert.Equal("custom", ds.Id);
        Assert.Equal("基础表", ds.Name);
        Assert.Equal("Excel 导入", ds.Info.Subtitle);
        Assert.Equal("Excel", ds.Info.Badge);
        Assert.Contains("3 行 × 6 列", ds.Info.Description);
        Assert.True(ds.Insights.Count > 0);
        Assert.InRange(ds.QualityScore, 1, 100);
        Assert.Equal(42, ds.Profiles[1].NumericMax);
        Assert.NotNull(ds.Profiles[1].RangeText);
    }

    [Fact]
    public void Xlsx_ListSheets_ExcludesHiddenAndMarksActiveTab()
    {
        IReadOnlyList<WorkbookSheetInfo> sheets = LensWorkbook.ListSheets(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx");
        Assert.Equal(["汇总", "明细"], sheets.Select(s => s.Name).ToArray());
        Assert.Equal(0, sheets[0].Index);
        Assert.Equal(2, sheets[1].Index);
        Assert.False(sheets[0].IsActive);
        Assert.True(sheets[1].IsActive);
        Assert.All(sheets, s => Assert.Equal(-1, s.Rows));
        Assert.All(sheets, s => Assert.Equal(-1, s.Columns));
    }

    [Fact]
    public void Xlsx_Parse_DefaultPicksFirstVisibleSheet()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx");
        Assert.Equal(["地区", "金额"], ds.Columns);
        Assert.Equal("华东", ds.GetRaw(0, 0));
        Assert.Equal("华北", ds.GetRaw(1, 0));
    }

    [Fact]
    public void Xlsx_Parse_SelectVisibleSheetByName()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx", sheetName: "明细");
        Assert.Equal(["产品", "数量"], ds.Columns);
        Assert.Equal("苹果", ds.GetRaw(0, 0));
        Assert.Equal("5", ds.GetRaw(1, 1));
    }

    [Fact]
    public void Xlsx_Parse_SelectHiddenSheetByName_IsAllowed()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx", sheetName: "隐藏表");
        Assert.Equal(["秘密", "值"], ds.Columns);
        Assert.Equal("A", ds.GetRaw(0, 0));
        Assert.Equal("1", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Xlsx_Parse_SheetNameTrimmedAndUnknownSheetListsAvailable()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx", sheetName: " 汇总 ");
        Assert.Equal("华东", ds.GetRaw(0, 0));
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xlsx_sheets.xlsx"), "xlsx_sheets.xlsx", sheetName: "不存在"));
        Assert.Contains("未找到工作表", ex.Message);
        Assert.Contains("汇总", ex.Message);
        Assert.Contains("隐藏表", ex.Message);
        Assert.Contains("明细", ex.Message);
    }
}
