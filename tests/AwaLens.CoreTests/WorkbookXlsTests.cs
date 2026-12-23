using System;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xls_BasicTypes_ColumnsKindsAndValues()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xls_basic.xls"), "xls_basic.xls", "基础表", "Excel 导入");
        Assert.Equal(["姓名", "年龄", "销售额", "是否VIP", "日期", "时间"], ds.Columns);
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
        Assert.Equal("王五", ds.GetRaw(2, 0));
    }

    [Fact]
    public void Xls_BasicTypes_InfoBadgeInsightsAndQuality()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xls_basic.xls"), "xls_basic.xls", "基础表", "Excel 导入");
        Assert.Equal("custom", ds.Id);
        Assert.Equal("基础表", ds.Name);
        Assert.Equal("Excel 导入", ds.Info.Subtitle);
        Assert.Equal("Excel", ds.Info.Badge);
        Assert.Contains("3 行 × 6 列", ds.Info.Description);
        Assert.True(ds.Insights.Count > 0);
        Assert.InRange(ds.QualityScore, 1, 100);
    }

    [Fact]
    public void Xls_ParseIgnoresExtension_UsesContent()
    {
        LensDataset normal = LensWorkbook.Parse(FixtureBytes("xls_basic.xls"), "book.xls");
        LensDataset renamed = LensWorkbook.Parse(FixtureBytes("xls_basic.xls"), "book.xlsx");
        Assert.Equal("张三", renamed.GetRaw(0, 0));
        Assert.Equal("28", renamed.GetRaw(0, 1));
        Assert.Equal("Excel", renamed.Info.Badge);
        Assert.Equal(normal.RowCount, renamed.RowCount);
    }
}
