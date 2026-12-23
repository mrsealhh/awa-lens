using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class ExportTextTests
{
    private static LensDataset PivotData() => LensCsv.Parse(
        "区域,渠道,日期,数量,销售额\n" +
        "华东,线上,2025-01-05,2,10\n" +
        "华东,线上,2025-01-20,3,20\n" +
        "华东,线下,2025-01-25,1,30\n" +
        "华南,线上,2025-02-03,4,100\n" +
        "华南,线下,2025-02-15,2,40\n" +
        "华北,线上,2025-03-08,5,60\n" +
        "华北,线下,2025-03-09,1,50\n" +
        "华北,线上,2025-03-10,0,\n");

    [Fact]
    public void ExportRowsCsv_EscapesQuotesCommasAndNewlines_RoundTrips()
    {
        var ds = new LensDataset
        {
            Columns = ["名称", "备注", "值"],
            Kinds = [ColumnKind.Text, ColumnKind.Text, ColumnKind.Integer],
            Profiles = [],
            Rows =
            [
                ["普通", "无特殊字符", "1"],
                ["含,逗号", "他说\"你好\"", "2"],
                ["含\n换行", "含\r回车", "3"],
            ],
        };
        string csv = LensQuery.ExportRowsCsv(ds, null);
        Assert.Equal(
            "名称,备注,值\n" +
            "普通,无特殊字符,1\n" +
            "\"含,逗号\",\"他说\"\"你好\"\"\",2\n" +
            "\"含\n换行\",\"含\r回车\",3\n",
            csv);

        LensDataset roundTrip = LensCsv.Parse(csv);
        Assert.Equal(3, roundTrip.RowCount);
        Assert.Equal("含,逗号", roundTrip.GetRaw(1, 0));
        Assert.Equal("他说\"你好\"", roundTrip.GetRaw(1, 1));
        Assert.Equal("含\n换行", roundTrip.GetRaw(2, 0));
        Assert.Equal("含\r回车", roundTrip.GetRaw(2, 1));
    }

    [Fact]
    public void ExportRowsCsv_FilterAndLimit()
    {
        LensDataset ds = PivotData();
        string all = LensQuery.ExportRowsCsv(ds, null);
        Assert.Equal(9, all.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length); // 表头 + 8 行
        Assert.EndsWith("\n", all);

        string filtered = LensQuery.ExportRowsCsv(ds, [new FilterCondition("区域", FilterOperator.Equals, "华东")]);
        Assert.Equal(4, filtered.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.DoesNotContain("华南", filtered);

        string limited = LensQuery.ExportRowsCsv(ds, [new FilterCondition("区域", FilterOperator.Equals, "华东")], 1);
        string[] lines = limited.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("华东,线上,2025-01-05", lines[1]);

        string zero = LensQuery.ExportRowsCsv(ds, null, 0);
        Assert.Equal("区域,渠道,日期,数量,销售额\n", zero);

        string negative = LensQuery.ExportRowsCsv(ds, null, -3);
        Assert.Equal("区域,渠道,日期,数量,销售额\n", negative);
    }

    [Fact]
    public void ExportRowsCsv_HeaderIsEscapedWhenColumnNameContainsComma()
    {
        var ds = new LensDataset
        {
            Columns = ["a,b", "c\"d"],
            Kinds = [ColumnKind.Text, ColumnKind.Text],
            Profiles = [],
            Rows = [["1", "2"]],
        };
        Assert.Equal("\"a,b\",\"c\"\"d\"\n1,2\n", LensQuery.ExportRowsCsv(ds, null));
    }

    [Fact]
    public void PivotToCsv_NoSplit_ExactMatrix()
    {
        LensDataset ds = PivotData();
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额"));
        string csv = LensQuery.PivotToCsv(pivot);
        Assert.Equal(
            "区域,求和(销售额),合计\n" +
            "华南,140,140\n" +
            "华北,110,110\n" +
            "华东,60,60\n" +
            "合计,310,310\n",
            csv);
    }

    [Fact]
    public void PivotToCsv_WithColumnSplit_NullCellsAreEmptyAndTotalsIncluded()
    {
        LensDataset ds = LensCsv.Parse("区域,渠道,销售额\n华东,线上,10\n华东,线下,20\n华南,线上,30\n");
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额"));
        Assert.Equal(["线上", "线下"], pivot.ColumnKeys);
        Assert.Equal(["华东", "华南"], pivot.RowKeys);
        string csv = LensQuery.PivotToCsv(pivot);
        Assert.Equal(
            "区域,线上,线下,合计\n" +
            "华东,10,20,30\n" +
            "华南,30,,30\n" +
            "合计,40,20,60\n",
            csv);
    }

    [Fact]
    public void PivotToCsv_AverageFormatsTwoDecimalsInvariant()
    {
        LensDataset ds = LensCsv.Parse("组,值\n甲,1\n甲,2\n甲,2");
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值", MeasureAggregate.Average));
        string csv = LensQuery.PivotToCsv(pivot);
        Assert.Contains("甲,1.67,1.67", csv);
        Assert.Contains("合计,1.67,1.67", csv);
    }

    [Fact]
    public void PivotToCsv_EscapesRowKeyAndColumnKeys()
    {
        LensDataset ds = LensCsv.Parse("组,列,值\n\"A,B\",\"X\"\"Y\",10\n");
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("组", "列", "值"));
        string csv = LensQuery.PivotToCsv(pivot);
        Assert.Equal("组", pivot.Config.RowColumn);
        Assert.Contains("\"A,B\"", csv);
        Assert.Contains("\"X\"\"Y\"", csv);
        // 用我们自己的解析器回读，行键应还原
        LensDataset back = LensCsv.Parse(csv);
        Assert.Equal("A,B", back.GetRaw(0, 0));
        Assert.Equal("X\"Y", back.Columns[1]);
    }

    [Fact]
    public void PivotToJson_NoSplit_ParsesWithSystemTextJson()
    {
        LensDataset ds = PivotData();
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", MeasureAggregate.Sum, DateGrain.None, DateGrain.None, 12));
        string json = LensQuery.PivotToJson(pivot);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        JsonElement cfg = root.GetProperty("config");
        Assert.Equal("区域", cfg.GetProperty("rowColumn").GetString());
        Assert.Equal(JsonValueKind.Null, cfg.GetProperty("columnColumn").ValueKind);
        Assert.Equal("销售额", cfg.GetProperty("measureColumn").GetString());
        Assert.Equal("Sum", cfg.GetProperty("aggregate").GetString());
        Assert.Equal("None", cfg.GetProperty("rowGrain").GetString());
        Assert.Equal("None", cfg.GetProperty("columnGrain").GetString());

        JsonElement columnKeys = root.GetProperty("columnKeys");
        Assert.Equal(1, columnKeys.GetArrayLength());
        Assert.Equal("", columnKeys[0].GetString());

        JsonElement rows = root.GetProperty("rows");
        Assert.Equal(3, rows.GetArrayLength());
        Assert.Equal("华南", rows[0].GetProperty("key").GetString());
        Assert.Equal(140, rows[0].GetProperty("values").GetProperty("").GetDouble());
        Assert.Equal(140, rows[0].GetProperty("total").GetDouble());
        Assert.Equal("华北", rows[1].GetProperty("key").GetString());
        Assert.Equal(110, rows[1].GetProperty("total").GetDouble());
        Assert.Equal("华东", rows[2].GetProperty("key").GetString());
        Assert.Equal(60, rows[2].GetProperty("total").GetDouble());

        Assert.Equal(310, root.GetProperty("columnTotals")[0].GetDouble());
        Assert.Equal(310, root.GetProperty("grandTotal").GetDouble());
        Assert.Equal(8, root.GetProperty("filteredRowCount").GetInt32());
        Assert.Equal(3, root.GetProperty("groupCount").GetInt32());
        Assert.Equal(0, root.GetProperty("truncatedRows").GetInt32());
        // 2 空格缩进的格式化输出
        Assert.Contains("\n  \"config\": {\n", json);
        Assert.Contains("\n    \"rowColumn\": \"区域\",\n", json);
    }

    [Fact]
    public void PivotToJson_ColumnSplit_NullCellsAndTruncation()
    {
        LensDataset ds = LensCsv.Parse("区域,渠道,销售额\n华东,线上,10\n华东,线下,20\n华南,线上,30\n华北,线下,5\n");
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额", TopN: 2));
        string json = LensQuery.PivotToJson(pivot);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        Assert.Equal("渠道", root.GetProperty("config").GetProperty("columnColumn").GetString());
        Assert.Equal(["线上", "线下"], root.GetProperty("columnKeys").EnumerateArray().Select(e => e.GetString()!).ToArray());
        Assert.Equal(3, root.GetProperty("groupCount").GetInt32());
        Assert.Equal(1, root.GetProperty("truncatedRows").GetInt32());
        Assert.Equal(2, root.GetProperty("rows").GetArrayLength());
        // 列合计仍覆盖全部筛选后数据：线上 40，线下 25；总计 65
        Assert.Equal(40, root.GetProperty("columnTotals")[0].GetDouble());
        Assert.Equal(25, root.GetProperty("columnTotals")[1].GetDouble());
        Assert.Equal(65, root.GetProperty("grandTotal").GetDouble());

        // 华东 行（第一行 total 30）：线上 10、线下 20；第二行华南 total 30：线上 30、线下 null
        JsonElement rows = root.GetProperty("rows");
        bool foundNullCell = false;
        foreach (JsonElement r in rows.EnumerateArray())
        {
            if (r.GetProperty("key").GetString() == "华南")
            {
                Assert.Equal(30, r.GetProperty("values").GetProperty("线上").GetDouble());
                Assert.Equal(JsonValueKind.Null, r.GetProperty("values").GetProperty("线下").ValueKind);
                foundNullCell = true;
            }
        }
        Assert.True(foundNullCell);
    }

    [Fact]
    public void PivotToJson_EscapesSpecialCharactersInStrings()
    {
        string weirdKey = "A\"B\\C\nD\tE\u0001F";
        // 构造数据集对象，避免 CSV 中转义细节干扰
        var ds = new LensDataset
        {
            Columns = ["组", "值"],
            Kinds = [ColumnKind.Text, ColumnKind.Decimal],
            Profiles = [],
            Rows = [[weirdKey, "12.5"], ["普通", "7.5"]],
        };
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值"));
        string json = LensQuery.PivotToJson(pivot);
        using JsonDocument doc = JsonDocument.Parse(json);
        string[] keys = doc.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("key").GetString()!).ToArray();
        Assert.Contains(weirdKey, keys);
        Assert.All(keys, k => Assert.True(EncodingRoundTrips(json, k)));
    }

    private static bool EncodingRoundTrips(string json, string key)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("rows").EnumerateArray().Any(r => r.GetProperty("key").GetString() == key);
    }

    [Fact]
    public void PivotToJson_NumbersRoundedToTwoDecimals_AndInvariantDecimalPoint()
    {
        LensDataset ds = LensCsv.Parse("组,值\n甲,1\n甲,2\n甲,2\n乙,10\n乙,20\n乙,30\n");
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值", MeasureAggregate.Average));
        string json = LensQuery.PivotToJson(pivot);
        using JsonDocument doc = JsonDocument.Parse(json);
        // 甲 avg = 1.67，乙 avg = 20 → 乙在前
        Assert.Equal("乙", doc.RootElement.GetProperty("rows")[0].GetProperty("key").GetString());
        Assert.Equal(20, doc.RootElement.GetProperty("rows")[0].GetProperty("total").GetDouble());
        Assert.Equal(1.67, doc.RootElement.GetProperty("rows")[1].GetProperty("total").GetDouble());
        Assert.Contains("\"total\": 1.67", json);
        Assert.DoesNotContain("1,67", json);
    }

    [Fact]
    public void PivotToJson_EmptyResult_IsValidJson()
    {
        LensDataset ds = PivotData();
        PivotResult pivot = LensQuery.Pivot(ds, [new FilterCondition("区域", FilterOperator.Equals, "无")], new PivotConfig("区域", null, "销售额"));
        string json = LensQuery.PivotToJson(pivot);
        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal(0, doc.RootElement.GetProperty("rows").GetArrayLength());
        Assert.Equal(0, doc.RootElement.GetProperty("grandTotal").GetDouble());
        Assert.Equal(0, doc.RootElement.GetProperty("filteredRowCount").GetInt32());
    }

    [Fact]
    public void PivotToJson_DateGrains_AreSerializedAsEnumNames()
    {
        LensDataset ds = PivotData();
        PivotResult pivot = LensQuery.Pivot(ds, null, new PivotConfig("日期", "日期", "销售额", RowGrain: DateGrain.Month, ColumnGrain: DateGrain.Week, TopN: 2));
        string json = LensQuery.PivotToJson(pivot);
        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal("Month", doc.RootElement.GetProperty("config").GetProperty("rowGrain").GetString());
        Assert.Equal("Week", doc.RootElement.GetProperty("config").GetProperty("columnGrain").GetString());
        Assert.Equal("日期", doc.RootElement.GetProperty("config").GetProperty("columnColumn").GetString());
    }

    // ------------------------------ LensText ------------------------------

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1234, "1,234")]
    [InlineData(1234.5, "1,234.5")]
    [InlineData(-1234.5, "-1,234.5")]
    [InlineData(123.456, "123.46")]
    [InlineData(0.5, "0.5")]
    [InlineData(-0.001, "0")]
    [InlineData(100000, "100,000")]
    [InlineData(9999999, "9,999,999")]
    [InlineData(10000000, "1000万")]
    [InlineData(12345678, "1234.57万")]
    [InlineData(100000000, "1亿")]
    [InlineData(250000000, "2.5亿")]
    [InlineData(-150000000, "-1.5亿")]
    public void LensText_Number_FormatsThousandsAndCompressesLargeNumbers(double value, string expected)
    {
        Assert.Equal(expected, LensText.Number(value));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(128.5, "128.5")]
    [InlineData(1234.567, "1234.57")]
    [InlineData(9999, "9999")]
    [InlineData(10000, "1万")]
    [InlineData(12000, "1.2万")]
    [InlineData(-15000, "-1.5万")]
    [InlineData(100000000, "1亿")]
    [InlineData(345000000, "3.45亿")]
    [InlineData(123456789, "1.23亿")]
    public void LensText_Compact_FormatsAxisFriendlyNumbers(double value, string expected)
    {
        Assert.Equal(expected, LensText.Compact(value));
    }

    [Theory]
    [InlineData(0, "0%")]
    [InlineData(0.1234, "12.3%")]
    [InlineData(0.5, "50%")]
    [InlineData(1, "100%")]
    [InlineData(0.0106, "1.1%")]
    [InlineData(-0.25, "-25%")]
    public void LensText_Percent_FormatsRatio(double ratio, string expected)
    {
        Assert.Equal(expected, LensText.Percent(ratio));
    }

    [Fact]
    public void LensText_LabelsAndOperatorLists()
    {
        Assert.Equal("文本", LensText.KindLabel(ColumnKind.Text));
        Assert.Equal("整数", LensText.KindLabel(ColumnKind.Integer));
        Assert.Equal("小数", LensText.KindLabel(ColumnKind.Decimal));
        Assert.Equal("日期", LensText.KindLabel(ColumnKind.Date));
        Assert.Equal("布尔", LensText.KindLabel(ColumnKind.Boolean));

        Assert.Equal("求和", LensText.AggregateLabel(MeasureAggregate.Sum));
        Assert.Equal("平均", LensText.AggregateLabel(MeasureAggregate.Average));
        Assert.Equal("计数", LensText.AggregateLabel(MeasureAggregate.Count));
        Assert.Equal("最小", LensText.AggregateLabel(MeasureAggregate.Min));
        Assert.Equal("最大", LensText.AggregateLabel(MeasureAggregate.Max));

        Assert.Equal("等于", LensText.OperatorLabel(FilterOperator.Equals));
        Assert.Equal("不等于", LensText.OperatorLabel(FilterOperator.NotEquals));
        Assert.Equal("包含", LensText.OperatorLabel(FilterOperator.Contains));
        Assert.Equal("大于", LensText.OperatorLabel(FilterOperator.GreaterThan));
        Assert.Equal("大于等于", LensText.OperatorLabel(FilterOperator.GreaterOrEqual));
        Assert.Equal("小于", LensText.OperatorLabel(FilterOperator.LessThan));
        Assert.Equal("小于等于", LensText.OperatorLabel(FilterOperator.LessOrEqual));

        Assert.Equal("原始值", LensText.GrainLabel(DateGrain.None));
        Assert.Equal("按日", LensText.GrainLabel(DateGrain.Day));
        Assert.Equal("按周", LensText.GrainLabel(DateGrain.Week));
        Assert.Equal("按月", LensText.GrainLabel(DateGrain.Month));

        Assert.Equal([FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.GreaterThan, FilterOperator.GreaterOrEqual, FilterOperator.LessThan, FilterOperator.LessOrEqual], LensText.OperatorsFor(ColumnKind.Decimal));
        Assert.Equal([FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.Contains], LensText.OperatorsFor(ColumnKind.Text));
        Assert.Equal([MeasureAggregate.Sum, MeasureAggregate.Average, MeasureAggregate.Count, MeasureAggregate.Min, MeasureAggregate.Max], LensText.AggregatesFor(ColumnKind.Integer));
        Assert.Equal([MeasureAggregate.Count], LensText.AggregatesFor(ColumnKind.Text));
    }
}
