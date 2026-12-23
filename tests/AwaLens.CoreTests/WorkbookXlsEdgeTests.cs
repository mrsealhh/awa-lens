using System;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xls_LongString_SstAcrossContinueRecords()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xls_long_string.xls"), "xls_long_string.xls");
        Assert.Equal(["文本", "编号"], ds.Columns);
        Assert.Equal(2, ds.RowCount);
        string longText = ds.GetRaw(0, 0);
        Assert.Equal(9000, longText.Length);
        Assert.Equal(new string('测', 9000), longText);
        Assert.Equal("1", ds.GetRaw(0, 1));
        Assert.Equal("短文本", ds.GetRaw(1, 0));
        Assert.Equal("2", ds.GetRaw(1, 1));
    }

    [Fact]
    public void Xls_Crafted_AllRecordTypesAndContinueOptionByte()
    {
        LensDataset ds = LensWorkbook.Parse(FixtureBytes("xls_crafted.xls"), "xls_crafted.xls");
        Assert.Equal(["文本", "数值", "日期", "标志"], ds.Columns);
        Assert.Equal(4, ds.RowCount);
        Assert.Equal(["跨记录继续的字符串ABC", "3.14", "2024-01-01", "true"], ds.Rows[0]);
        Assert.Equal(["内联文本", "12345", "45000.5", "false"], ds.Rows[1]);
        Assert.Equal(["多值", "10", "20.5", "3000"], ds.Rows[2]);
        Assert.Equal(["公式", "2.5", "公式串", "true"], ds.Rows[3]);
    }
}
