using System;
using System.Diagnostics;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Perf_Xlsx2000Rows_ParsesUnderTwoSeconds()
    {
        byte[] bytes = FixtureBytes("xlsx_perf_2000.xlsx");
        var sw = Stopwatch.StartNew();
        LensDataset ds = LensWorkbook.Parse(bytes, "xlsx_perf_2000.xlsx");
        sw.Stop();
        Assert.Equal(2000, ds.RowCount);
        Assert.Equal(5, ds.ColumnCount);
        Assert.Equal(["编号", "区域", "金额", "数量", "是否完成"], ds.Columns);
        Assert.Equal("1", ds.GetRaw(0, 0));
        Assert.Equal("2000", ds.GetRaw(1999, 0));
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[2]);
        Assert.True(sw.Elapsed.TotalMilliseconds < 2000, $"解析耗时 {sw.Elapsed.TotalMilliseconds:F1} ms 超过 2s");
    }

    [Fact]
    public void Xlsx_MalformedSheetXml_ThrowsWorkbookImportException()
    {
        byte[] broken = MinimalXlsx("<row r=\"1\"><c r=\"A1\"><v>1</v></row>");
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(broken, "broken.xlsx"));
        Assert.Contains("损坏", ex.Message);
    }

    [Fact]
    public void Xlsx_HeaderOnlySheet_ThrowsNoDataRows()
    {
        string header = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>a</t></is></c><c r=\"B1\" t=\"inlineStr\"><is><t>b</t></is></c></row>";
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(MinimalXlsx(header), "header.xlsx"));
        Assert.Contains("没有找到数据行", ex.Message);
    }
}
