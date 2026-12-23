using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    private static byte[] FixtureBytes(string name)
    {
        return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    }

    private static byte[] Utf8(string text, bool bom = false)
    {
        var enc = new UTF8Encoding(false);
        byte[] body = enc.GetBytes(text);
        if (!bom) return body;
        var result = new byte[body.Length + 3];
        result[0] = 0xEF; result[1] = 0xBB; result[2] = 0xBF;
        Buffer.BlockCopy(body, 0, result, 3, body.Length);
        return result;
    }

    [Fact]
    public void DetectFormat_CsvByDefault()
    {
        Assert.Equal(WorkbookFormat.Csv, LensWorkbook.DetectFormat(Utf8("a,b\n1,2"), "data.csv"));
        Assert.Equal(WorkbookFormat.Csv, LensWorkbook.DetectFormat(Utf8("a,b\n1,2"), "data.txt"));
        Assert.Equal(WorkbookFormat.Csv, LensWorkbook.DetectFormat(Utf8("a,b\n1,2"), ""));
    }

    [Theory]
    [InlineData("data.tsv")]
    [InlineData("DATA.TSV")]
    [InlineData("data.tab")]
    [InlineData("data.TAB")]
    public void DetectFormat_TsvByExtension(string fileName)
    {
        Assert.Equal(WorkbookFormat.Tsv, LensWorkbook.DetectFormat(Utf8("a\tb\n1\t2"), fileName));
    }

    [Fact]
    public void DetectFormat_XlsxByContent_EvenWithWrongExtension()
    {
        byte[] bytes = FixtureBytes("xlsx_basic.xlsx");
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "basic.xlsx"));
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "renamed.csv"));
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "renamed.xls"));
    }

    [Fact]
    public void DetectFormat_XlsByContent_EvenWithWrongExtension()
    {
        byte[] bytes = FixtureBytes("xls_basic.xls");
        Assert.Equal(WorkbookFormat.Xls, LensWorkbook.DetectFormat(bytes, "basic.xls"));
        Assert.Equal(WorkbookFormat.Xls, LensWorkbook.DetectFormat(bytes, "renamed.xlsx"));
        Assert.Equal(WorkbookFormat.Xls, LensWorkbook.DetectFormat(bytes, "renamed.csv"));
    }

    [Fact]
    public void DetectFormat_ZipWithoutWorkbook_FallsBackToCsv()
    {
        byte[] bytes = FixtureBytes("xlsx_no_workbook.xlsx");
        Assert.Equal(WorkbookFormat.Csv, LensWorkbook.DetectFormat(bytes, "no_workbook.xlsx"));
    }

    [Fact]
    public void DetectFormat_CorruptZip_DoesNotThrow()
    {
        byte[] bytes = FixtureBytes("xlsx_corrupt.xlsx");
        Assert.Equal(WorkbookFormat.Csv, LensWorkbook.DetectFormat(bytes, "corrupt.xlsx"));
    }

    [Fact]
    public void Parse_Csv_WithUtf8BomAndChinese()
    {
        byte[] bytes = Utf8("名称,数量,金额\r\n苹果,3,12.5\r\n香蕉,5,8\r\n", bom: true);
        LensDataset ds = LensWorkbook.Parse(bytes, "水果.csv", "水果表", "Excel 导入");
        Assert.Equal(["名称", "数量", "金额"], ds.Columns);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal("苹果", ds.GetRaw(0, 0));
        Assert.Equal("香蕉", ds.GetRaw(1, 0));
        Assert.Equal("水果表", ds.Name);
        Assert.Equal("Excel 导入", ds.Info.Subtitle);
        Assert.Equal("导入", ds.Info.Badge);
        Assert.Equal(ColumnKind.Integer, ds.Kinds[1]);
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[2]);
    }

    [Fact]
    public void Parse_Tsv_AutoDetectsTabDelimiter()
    {
        byte[] bytes = Utf8("名称\t数量\n苹果\t3\n香蕉\t5\n");
        LensDataset ds = LensWorkbook.Parse(bytes, "数据.TSV", "TSV表", "Excel 导入");
        Assert.Equal(["名称", "数量"], ds.Columns);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal("苹果", ds.GetRaw(0, 0));
        Assert.Equal("5", ds.GetRaw(1, 1));
        Assert.Equal(ColumnKind.Integer, ds.Kinds[1]);
    }

    [Fact]
    public void Parse_Csv_EmptyWhitespace_ThrowsWorkbookImportException()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(Utf8("   "), "empty.csv"));
        Assert.Contains("为空", ex.Message);
    }

    [Fact]
    public void Parse_EmptyBytes_ThrowsWorkbookImportException()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(Array.Empty<byte>(), "empty.xlsx"));
        Assert.Contains("为空", ex.Message);
        Assert.Throws<WorkbookImportException>(() => LensWorkbook.ListSheets(Array.Empty<byte>(), "empty.csv"));
    }

    [Fact]
    public void Parse_OversizedBytes_ThrowsMentioning16Mb()
    {
        var bytes = new byte[LensWorkbook.MaxBytes + 1];
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(bytes, "big.csv"));
        Assert.Contains("16MB", ex.Message);
        WorkbookImportException ex2 = Assert.Throws<WorkbookImportException>(() => LensWorkbook.ListSheets(bytes, "big.xlsx"));
        Assert.Contains("16MB", ex2.Message);
    }

    [Fact]
    public void ListSheets_Csv_ReturnsSingleDataSheetWithSize()
    {
        byte[] bytes = Utf8("a,b\n1,2\n3,4\n");
        IReadOnlyList<WorkbookSheetInfo> sheets = LensWorkbook.ListSheets(bytes, "data.csv");
        WorkbookSheetInfo sheet = Assert.Single(sheets);
        Assert.Equal("数据", sheet.Name);
        Assert.Equal(0, sheet.Index);
        Assert.True(sheet.IsActive);
        Assert.Equal(2, sheet.Rows);
        Assert.Equal(2, sheet.Columns);
    }

    [Fact]
    public void Parse_Csv_HeaderOnly_WrappedAsWorkbookImportException()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(() => LensWorkbook.Parse(Utf8("a,b\n"), "header.csv"));
        Assert.Contains("没有找到数据行", ex.Message);
    }
}
