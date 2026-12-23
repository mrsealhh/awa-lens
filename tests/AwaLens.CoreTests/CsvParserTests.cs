using System;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class CsvParserTests
{
    [Fact]
    public void Parse_QuotedFieldsWithCommasAndEscapedQuotes()
    {
        LensDataset ds = LensCsv.Parse("名称,备注\n\"苹果, 红富士\",\"他说\"\"好吃\"\"\"\n", "水果", "测试");
        Assert.Equal(["名称", "备注"], ds.Columns);
        Assert.Equal(1, ds.RowCount);
        Assert.Equal("苹果, 红富士", ds.GetRaw(0, 0));
        Assert.Equal("他说\"好吃\"", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Parse_EmbeddedNewlineInsideQuotes_IsKeptInSingleCell()
    {
        string csv = "a,b\n\"第一行\n第二行\",x\r\n\"含\r\n回车\",y\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal(2, ds.ColumnCount);
        Assert.Equal("第一行\n第二行", ds.GetRaw(0, 0));
        Assert.Equal("x", ds.GetRaw(0, 1));
        Assert.Equal("含\r\n回车", ds.GetRaw(1, 0));
        Assert.Equal("y", ds.GetRaw(1, 1));
    }

    [Fact]
    public void Parse_CrOnlyAndLfAndCrLfLineEndings()
    {
        LensDataset ds = LensCsv.Parse("a,b\r1,2\r3,4");
        Assert.Equal(2, ds.RowCount);
        Assert.Equal("1", ds.GetRaw(0, 0));
        Assert.Equal("4", ds.GetRaw(1, 1));

        LensDataset lf = LensCsv.Parse("a,b\n1,2\n3,4");
        Assert.Equal(2, lf.RowCount);
    }

    [Fact]
    public void Parse_StripsUtf8Bom()
    {
        LensDataset ds = LensCsv.Parse("\uFEFF列A,列B\n1,2");
        Assert.Equal(["列A", "列B"], ds.Columns);
        Assert.Equal("1", ds.GetRaw(0, 0));
    }

    [Theory]
    [InlineData("a,b\n1,2\n3,4", ',')]
    [InlineData("a\tb\n1\t2\n3\t4", '\t')]
    [InlineData("a;b\n1;2\n3;4", ';')]
    [InlineData("a|b\n1|2\n3|4", '|')]
    public void Parse_AutoDetectsDelimiter(string csv, char _)
    {
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(2, ds.ColumnCount);
        Assert.Equal(["a", "b"], ds.Columns);
        Assert.Equal("2", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Parse_DelimiterPrefersConsistentColumnCount()
    {
        // 分号每行都出现；逗号只在一行出现且位于引号外 —— 应选分号。
        string csv = "a;b\n1,5;2\n3;4";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(["a", "b"], ds.Columns);
        Assert.Equal("1,5", ds.GetRaw(0, 0));
        Assert.Equal("2", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Parse_HeaderFallbacksAndDuplicateSuffixes_AreDeterministic()
    {
        string csv = ",名称,名称,名称_2\n1,2,3,4";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(["列1", "名称", "名称_2", "名称_2_2"], ds.Columns);
    }

    [Fact]
    public void Parse_HeaderWhitespaceTrimmed_QuotedAndUnquoted()
    {
        string csv = "  \" 名称 \" , 值 \n a , 1 ";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(["名称", "值"], ds.Columns);
        Assert.Equal("a", ds.GetRaw(0, 0));
        Assert.Equal("1", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Parse_TrimsUnquotedFields_ButKeepsQuotedWhitespace()
    {
        LensDataset ds = LensCsv.Parse("a,b\n  hello  ,\"  world  \"");
        Assert.Equal("hello", ds.GetRaw(0, 0));
        Assert.Equal("  world  ", ds.GetRaw(0, 1));
    }

    [Fact]
    public void Parse_RaggedRows_PaddedOrTruncated_AndCountedInWarnings()
    {
        string csv = "a,b,c\n1,2\n3,4,5,6\n7,8,9\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(3, ds.RowCount);
        Assert.All(ds.Rows, r => Assert.Equal(3, r.Length));
        Assert.Equal("", ds.GetRaw(0, 2));
        Assert.Equal(["3", "4", "5"], ds.Rows[1]);
        Assert.Equal(["7", "8", "9"], ds.Rows[2]);
        Assert.Equal(2, ds.ParseWarnings);
    }

    [Fact]
    public void Parse_SkipsEmptyLines_WithoutWarnings()
    {
        string csv = "a,b\n\n1,2\n   \n,,\n\n3,4\n\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(2, ds.RowCount);
        Assert.Equal(0, ds.ParseWarnings);
        Assert.Equal("1", ds.GetRaw(0, 0));
        Assert.Equal("4", ds.GetRaw(1, 1));
    }

    [Fact]
    public void Parse_TrailingDelimiter_ProducesEmptyLastField()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,");
        Assert.Equal(1, ds.RowCount);
        Assert.Equal(["1", ""], ds.Rows[0]);
        Assert.Equal(0, ds.ParseWarnings);
    }

    [Fact]
    public void Parse_HandlesTrailingSpacesBeforeQuotedField()
    {
        LensDataset ds = LensCsv.Parse("a,b\n  \"x,y\" ,2");
        Assert.Equal("x,y", ds.GetRaw(0, 0));
        Assert.Equal("2", ds.GetRaw(0, 1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n\t ")]
    public void Parse_NullOrWhitespace_ThrowsFriendlyChineseException(string? csv)
    {
        var ex = Assert.Throws<CsvImportException>(() => LensCsv.Parse(csv!));
        Assert.Contains("CSV", ex.Message);
        Assert.Contains("空", ex.Message);
    }

    [Fact]
    public void Parse_HeaderOnly_ThrowsWithFriendlyMessage()
    {
        var ex = Assert.Throws<CsvImportException>(() => LensCsv.Parse("a,b\n"));
        Assert.Contains("数据行", ex.Message);
    }

    [Fact]
    public void Parse_TextOverMaxChars_ThrowsMentioning16MB()
    {
        string huge = "a,b\n" + new string('x', LensCsv.MaxChars);
        var ex = Assert.Throws<CsvImportException>(() => LensCsv.Parse(huge));
        Assert.Contains("16MB", ex.Message);
    }

    [Fact]
    public void Parse_RowsOverMaxRows_ThrowsMentioning20WanRows()
    {
        var sb = new StringBuilder("a,b\n");
        for (int i = 0; i <= LensCsv.MaxRows; i++) sb.Append("1,2\n");
        var ex = Assert.Throws<CsvImportException>(() => LensCsv.Parse(sb.ToString()));
        Assert.Contains("20万行", ex.Message);
        Assert.Contains("200000", ex.Message);
    }

    [Fact]
    public void Parse_InfoFields_ForImportedData()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,x\n2,y\n", "我的表", "剪贴板");
        Assert.Equal("custom", ds.Info.Id);
        Assert.Equal("我的表", ds.Info.Name);
        Assert.Equal("剪贴板", ds.Info.Subtitle);
        Assert.Equal("导入", ds.Info.Badge);
        Assert.Equal("#D97706", ds.Info.AccentHex);
        Assert.Equal(2, ds.Info.Rows);
        Assert.Equal(2, ds.Info.Columns);
        Assert.Contains("2 行 × 2 列", ds.Info.Description);
        Assert.True(ds.ApproxBytes > 0);
        Assert.Equal("我的表", ds.Name);
        Assert.Equal(ds.Info, ds.Info);
    }

    [Fact]
    public void Parse_LargeSingleCell_AndManyColumns_Work()
    {
        string csv = "c1,c2,c3,c4,c5\n" + "\"" + new string('字', 5000) + "\",2,3,4,5";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(5000, ds.GetRaw(0, 0).Length);
        Assert.True(ds.ApproxBytes >= 10000);
    }
}
