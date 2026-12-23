using System;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xlsx_SparseCells_MergedCells_LeadingAndBlankRows()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_sparse_merge.xlsx"), "xlsx_sparse_merge.xlsx");
        Assert.Equal(["编号", "列2", "名称", "列4", "备注", "列6"], ds.Columns);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal(["1", "", "甲", "", "合并备注", ""], ds.Rows[0]);
        Assert.Equal(["2", "", "乙", "", "", "F列值"], ds.Rows[1]);
    }

    [Fact]
    public void Xlsx_CustomDateFormats_QuotedLiteralsAndNonDateFormats()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_custom_dates.xlsx"), "xlsx_custom_dates.xlsx");
        Assert.Equal(["日期文本", "日期时间", "纯数字", "百分比"], ds.Columns);
        Assert.Equal("2024-03-08", ds.GetRaw(0, 0));
        Assert.Equal("2024-03-08 16:45:30", ds.GetRaw(0, 1));
        Assert.Equal("1234.5", ds.GetRaw(0, 2));
        Assert.Equal("0.25", ds.GetRaw(0, 3));
        Assert.Equal("2024-12-31", ds.GetRaw(1, 0));
        Assert.Equal("2024-12-31 08:15", ds.GetRaw(1, 1));
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
        Assert.Equal(ColumnKind.Date, ds.Kinds[1]);
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[2]);
    }

    [Fact]
    public void Xlsx_1904DateSystem_ConvertsDates()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_1904.xlsx"), "xlsx_1904.xlsx");
        Assert.Equal("2024-06-01", ds.GetRaw(0, 0));
        Assert.Equal("2024-06-02 13:45", ds.GetRaw(1, 0));
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
    }

    [Fact]
    public void Xlsx_EdgeCases_SharedInlineFormulaBoolErrorIsoDate()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xlsx_edgecases.xlsx"), "xlsx_edgecases.xlsx");
        Assert.Equal(["名称", "数值", "标志", "公式串", "公式数", "日期ISO", "错误", "内联"], ds.Columns);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal(["富文本JSON", "42", "true", "ab", "3", "2024-07-01 10:20", "", "内联"], ds.Rows[0]);
        Assert.Equal([" 前后空格 ", "内联富文本", "false", "10", "2024-01-01 12:00", "第三行", "", "2024-01-01"], ds.Rows[1]);
        Assert.Equal(ColumnKind.Boolean, ds.Kinds[2]);
        Assert.Equal(ColumnKind.Text, ds.Kinds[1]);
    }
}
