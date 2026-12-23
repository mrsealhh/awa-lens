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
    private static void AddZipEntry(ZipArchive zip, string name, string xml)
    {
        ZipArchiveEntry entry = zip.CreateEntry(name);
        using Stream s = entry.Open();
        byte[] bytes = new UTF8Encoding(false).GetBytes(xml);
        s.Write(bytes, 0, bytes.Length);
    }

    private static byte[] MinimalXlsx(string sheetDataXml)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddZipEntry(zip, "_rels/.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            AddZipEntry(zip, "xl/workbook.xml", "<?xml version=\"1.0\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            AddZipEntry(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            AddZipEntry(zip, "xl/worksheets/sheet1.xml", "<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>" + sheetDataXml + "</sheetData></worksheet>");
        }
        return ms.ToArray();
    }

    [Fact]
    public void EndToEnd_Xlsx_HeaderCleanupDuplicateBlankAndTrim()
    {
        string rows =
            "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t xml:space=\"preserve\"> 姓名 </t></is></c><c r=\"C1\" t=\"inlineStr\"><is><t>姓名</t></is></c><c r=\"D1\" t=\"inlineStr\"><is><t> 金额 </t></is></c></row>" +
            "<row r=\"2\"><c r=\"A2\" t=\"inlineStr\"><is><t>张三</t></is></c><c r=\"B2\"><v>10</v></c><c r=\"C2\" t=\"inlineStr\"><is><t>李四</t></is></c><c r=\"D2\"><v>20.5</v></c></row>";
        LensDataset ds = LensWorkbook.Parse(MinimalXlsx(rows), "headers.xlsx", "清洗表", "Excel 导入");
        Assert.Equal(["姓名", "列2", "姓名_2", "金额"], ds.Columns);
        Assert.Equal(["张三", "10", "李四", "20.5"], ds.Rows[0]);
        Assert.Equal("Excel", ds.Info.Badge);
    }

    [Fact]
    public void EndToEnd_CsvTsvThroughWorkbook_MatchesLensCsvExactly()
    {
        string text = "名称,数量,金额\n苹果,3,12.5\n香蕉,5,8\n";
        LensDataset direct = LensCsv.Parse(text, "水果表", "Excel 导入");
        LensDataset viaWorkbook = LensWorkbook.Parse(Utf8(text, bom: true), "any.name", "水果表", "Excel 导入");
        Assert.Equal(direct.Columns, viaWorkbook.Columns);
        Assert.Equal(direct.Kinds, viaWorkbook.Kinds);
        Assert.Equal(direct.Rows, viaWorkbook.Rows);
        Assert.Equal(direct.QualityScore, viaWorkbook.QualityScore);
        Assert.Equal(direct.Info, viaWorkbook.Info);
    }
}
