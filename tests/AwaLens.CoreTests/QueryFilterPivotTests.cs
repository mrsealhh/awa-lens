using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class QueryFilterPivotTests
{
    private static LensDataset FilterData() => LensCsv.Parse(
        "区域,等级,日期,数量,销售额,是否退货,备注\n" +
        "华东,A,2025-01-05,2,20,是,加急发货\n" +
        "华东,B,2025-01-20,3,60,否,\n" +
        "华南,B,2025-02-03,1,30,否,周末送达\n" +
        "华南,C,2025-02-15,4,100,是,\n" +
        "华北,A,2025-03-08,2,50,否,礼品包装\n" +
        "华北,C,2025-03-09,5,50,否,加急\n" +
        "西南,B,2025-03-10,2,N/A,否,缺货\n");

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

    // ------------------------------- 过滤 -------------------------------

    [Fact]
    public void FilterRows_NullOrEmpty_ReturnsAllIndicesAscending()
    {
        LensDataset ds = FilterData();
        int[] expected = [0, 1, 2, 3, 4, 5, 6];
        Assert.Equal(expected, LensQuery.FilterRows(ds, null));
        Assert.Equal(expected, LensQuery.FilterRows(ds, []));
    }

    [Fact]
    public void FilterRows_UnknownColumn_IsIgnored()
    {
        LensDataset ds = FilterData();
        Assert.Equal(7, LensQuery.FilterRows(ds, [new FilterCondition("不存在", FilterOperator.Equals, "x")]).Count);
        var rows = LensQuery.FilterRows(ds,
        [
            new FilterCondition("不存在", FilterOperator.Equals, "x"),
            new FilterCondition("区域", FilterOperator.Equals, "华南"),
        ]);
        Assert.Equal([2, 3], rows);
    }

    [Fact]
    public void FilterRows_MalformedNullEntries_AreIgnoredGracefully()
    {
        LensDataset ds = FilterData();
        var filters = new List<FilterCondition?> { null, new FilterCondition("", FilterOperator.Equals, "x"), new FilterCondition("区域", FilterOperator.Equals, "华北")! };
        Assert.Equal([4, 5], LensQuery.FilterRows(ds, filters!));
    }

    [Fact]
    public void FilterRows_EqualsText_CaseInsensitiveAndTrimmed()
    {
        LensDataset ds = LensCsv.Parse("名称,类型\nAbc,甲\n  abc ,乙\nxyz,甲\n");
        Assert.Equal([0, 1], LensQuery.FilterRows(ds, [new FilterCondition("名称", FilterOperator.Equals, " ABC ")]));
        Assert.Equal([0, 2], LensQuery.FilterRows(ds, [new FilterCondition("类型", FilterOperator.Equals, "甲")]));
    }

    [Fact]
    public void FilterRows_EqualsNumericAndDate()
    {
        LensDataset ds = FilterData();
        Assert.Equal([0, 4, 6], LensQuery.FilterRows(ds, [new FilterCondition("数量", FilterOperator.Equals, "2")]));
        Assert.Equal([2], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.Equals, "2025-02-03")]));
        Assert.Equal([1], LensQuery.FilterRows(ds, [new FilterCondition("销售额", FilterOperator.Equals, "60")]));
    }

    [Fact]
    public void FilterRows_BlankValue_EqualsMeansEmpty_NotEqualsMeansNonEmpty()
    {
        LensDataset ds = FilterData();
        Assert.Equal([1, 3], LensQuery.FilterRows(ds, [new FilterCondition("备注", FilterOperator.Equals, "")]));
        Assert.Equal([0, 2, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("备注", FilterOperator.NotEquals, "")]));
        // 数值列上的空值语义同理（"N/A" 是非空原始值，不算空）
        LensDataset withBlank = LensCsv.Parse("值,占位\n1,a\n,b\n3,c");
        Assert.Equal(ColumnKind.Integer, withBlank.Kinds[0]);
        Assert.Equal([1], LensQuery.FilterRows(withBlank, [new FilterCondition("值", FilterOperator.Equals, "")]));
        Assert.Equal([0, 2], LensQuery.FilterRows(withBlank, [new FilterCondition("值", FilterOperator.NotEquals, "")]));
    }

    [Fact]
    public void FilterRows_NotEquals_TextAndNumeric()
    {
        LensDataset ds = FilterData();
        // 华东 2 行被排除；其余 5 行保留（华南 2 行、华北 2 行、西南 1 行）
        Assert.Equal([2, 3, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("区域", FilterOperator.NotEquals, "华东")]));
        // 数量 != 2：数量为 2 的是 0、4、6 行
        Assert.Equal([1, 2, 3, 5], LensQuery.FilterRows(ds, [new FilterCondition("数量", FilterOperator.NotEquals, "2")]));
        // 销售额 != 20 且非缺失：N/A 行(6)按「非空且不匹配类型」计入不等于
        Assert.Equal([1, 2, 3, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("销售额", FilterOperator.NotEquals, "20")]));
    }

    [Fact]
    public void FilterRows_NotEquals_ExcludesMissingCells()
    {
        LensDataset ds = LensCsv.Parse("区域,值\n华东,1\n,2\n华南,3");
        // 区域为缺失的行不满足 NotEquals（缺失单元格不参与非空值比较）
        Assert.Equal([2], LensQuery.FilterRows(ds, [new FilterCondition("区域", FilterOperator.NotEquals, "华东")]));
    }

    [Fact]
    public void FilterRows_Contains_CaseInsensitive_AndEmptyMatchesAll()
    {
        LensDataset ds = LensCsv.Parse("名称,值\nApple,1\nPINEAPPLE,2\n香蕉,3\n");
        Assert.Equal([0, 1], LensQuery.FilterRows(ds, [new FilterCondition("名称", FilterOperator.Contains, "apple")]));
        Assert.Equal([0, 1, 2], LensQuery.FilterRows(ds, [new FilterCondition("名称", FilterOperator.Contains, "")]));
        Assert.Equal([1], LensQuery.FilterRows(ds, [new FilterCondition("名称", FilterOperator.Contains, "pine")]));
        // 数值列上的 Contains 按原始文本子串处理
        LensDataset fd = FilterData();
        Assert.Equal([6], LensQuery.FilterRows(fd, [new FilterCondition("销售额", FilterOperator.Contains, "N/")]));
    }

    [Theory]
    [InlineData(FilterOperator.GreaterThan, "50", new[] { 1, 3 })]
    [InlineData(FilterOperator.GreaterOrEqual, "50", new[] { 1, 3, 4, 5 })]
    [InlineData(FilterOperator.LessThan, "50", new[] { 0, 2 })]
    [InlineData(FilterOperator.LessOrEqual, "50", new[] { 0, 2, 4, 5 })]
    public void FilterRows_NumericComparisons(FilterOperator op, string value, int[] expected)
    {
        LensDataset ds = FilterData();
        Assert.Equal(expected, LensQuery.FilterRows(ds, [new FilterCondition("销售额", op, value)]));
    }

    [Fact]
    public void FilterRows_DateComparisons()
    {
        LensDataset ds = FilterData();
        Assert.Equal([2, 3, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.GreaterOrEqual, "2025-02-01")]));
        Assert.Equal([4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.GreaterThan, "2025-02-28")]));
        Assert.Equal([0, 1], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.LessThan, "2025-02-01")]));
        Assert.Equal([0, 1, 2, 3], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.LessOrEqual, "2025-02-28")]));
        Assert.Equal([0, 1], LensQuery.FilterRows(ds, [new FilterCondition("日期", FilterOperator.LessThan, "2025年2月1日")]));
    }

    [Fact]
    public void FilterRows_TextComparisons_AreCaseInsensitiveOrdinal()
    {
        LensDataset ds = LensCsv.Parse("等级,值\nA,1\nB,2\nC,3\nb,4\n,5\n");
        Assert.Equal([1, 2, 3], LensQuery.FilterRows(ds, [new FilterCondition("等级", FilterOperator.GreaterThan, "A")]));
        Assert.Equal([0], LensQuery.FilterRows(ds, [new FilterCondition("等级", FilterOperator.LessThan, "b")]));
        Assert.Equal([0, 1, 3], LensQuery.FilterRows(ds, [new FilterCondition("等级", FilterOperator.LessOrEqual, "B")]));
        // 缺失值（第 4 行）不满足比较
        Assert.Equal([1, 2, 3], LensQuery.FilterRows(ds, [new FilterCondition("等级", FilterOperator.GreaterOrEqual, "B")]));
    }

    [Fact]
    public void FilterRows_BooleanComparisons_FalseLessThanTrue()
    {
        LensDataset ds = FilterData();
        // 是=true, 否=false；LessThan 是 → 否 的行
        Assert.Equal([1, 2, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("是否退货", FilterOperator.LessThan, "是")]));
        // GreaterThan 否 → 是 的行
        Assert.Equal([0, 3], LensQuery.FilterRows(ds, [new FilterCondition("是否退货", FilterOperator.GreaterThan, "否")]));
        Assert.Equal([0, 3], LensQuery.FilterRows(ds, [new FilterCondition("是否退货", FilterOperator.Equals, "是")]));
        Assert.Equal([1, 2, 4, 5, 6], LensQuery.FilterRows(ds, [new FilterCondition("是否退货", FilterOperator.Equals, "否")]));
    }

    [Theory]
    [InlineData("数量", FilterOperator.Equals, "abc")]
    [InlineData("数量", FilterOperator.GreaterThan, "abc")]
    [InlineData("销售额", FilterOperator.LessThan, "十")]
    [InlineData("日期", FilterOperator.GreaterThan, "not-a-date")]
    [InlineData("日期", FilterOperator.Equals, "2025-13-40")]
    [InlineData("是否退货", FilterOperator.GreaterThan, "也许")]
    public void FilterRows_UnparseableFilterValue_MatchesNothing(string column, FilterOperator op, string value)
    {
        LensDataset ds = FilterData();
        Assert.Empty(LensQuery.FilterRows(ds, [new FilterCondition(column, op, value)]));
    }

    [Fact]
    public void FilterRows_InvalidCellsDoNotMatchComparisons()
    {
        LensDataset ds = FilterData();
        // 销售额 第 6 行是 N/A（混合值），数值比较不应命中
        Assert.Equal([0, 1, 2, 3, 4, 5], LensQuery.FilterRows(ds, [new FilterCondition("销售额", FilterOperator.GreaterOrEqual, "0")]));
        Assert.Empty(LensQuery.FilterRows(ds, [new FilterCondition("销售额", FilterOperator.Equals, "N/A")]));
    }

    [Fact]
    public void FilterRows_MultipleConditions_AreAndCombined()
    {
        LensDataset ds = FilterData();
        var rows = LensQuery.FilterRows(ds,
        [
            new FilterCondition("区域", FilterOperator.Equals, "华东"),
            new FilterCondition("销售额", FilterOperator.GreaterThan, "30"),
        ]);
        Assert.Equal([1], rows);
        var none = LensQuery.FilterRows(ds,
        [
            new FilterCondition("区域", FilterOperator.Equals, "华东"),
            new FilterCondition("区域", FilterOperator.Equals, "华南"),
        ]);
        Assert.Empty(none);
    }

    [Fact]
    public void FilterRows_ResultIndicesAreAscending()
    {
        LensDataset ds = FilterData();
        var rows = LensQuery.FilterRows(ds, [new FilterCondition("数量", FilterOperator.GreaterOrEqual, "1")]);
        Assert.Equal(rows.OrderBy(x => x).ToArray(), rows.ToArray());
    }

    // ------------------------------- 透视 -------------------------------

    [Fact]
    public void Pivot_GroupedSum_NoColumnSplit()
    {
        LensDataset ds = PivotData();
        var cfg = new PivotConfig("区域", null, "销售额");
        PivotResult p = LensQuery.Pivot(ds, null, cfg);

        // 华东 60、华南 140、华北 110 → 降序：华南、华北、华东
        Assert.Equal(["华南", "华北", "华东"], p.RowKeys);
        Assert.Equal([""], p.ColumnKeys);
        Assert.False(p.HasColumnSplit);
        Assert.Equal([140, 110, 60], p.RowTotals);
        Assert.Equal([310], p.ColumnTotals);
        Assert.Equal(310, p.GrandTotal);
        Assert.Equal(3, p.GroupCount);
        Assert.Equal(0, p.TruncatedRows);
        Assert.Equal(8, p.FilteredRowCount);
        Assert.Equal(140, p.MaxCell);
        Assert.Equal([[140d], [110d], [60d]], p.Values.Select(v => v.Select(x => x!.Value).ToArray()).ToArray());
        Assert.Same(cfg, p.Config);
    }

    [Fact]
    public void Pivot_ColumnSplit_Sum()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额"));

        Assert.True(p.HasColumnSplit);
        // 线上合计：10+20+100+60=190；线下：30+40+50=120 → 线上在前
        Assert.Equal(["线上", "线下"], p.ColumnKeys);
        Assert.Equal([190, 120], p.ColumnTotals);
        Assert.Equal(["华南", "华北", "华东"], p.RowKeys);
        // 华南：线上 100，线下 40；华北：线上 60(+缺失行不计)，线下 50；华东：线上 30，线下 30
        Assert.Equal(100, p.Values[0][0]);
        Assert.Equal(40, p.Values[0][1]);
        Assert.Equal(140, p.RowTotals[0]);
        Assert.Equal(60, p.Values[1][0]);
        Assert.Equal(50, p.Values[1][1]);
        Assert.Equal(110, p.RowTotals[1]);
        Assert.Equal(30, p.Values[2][0]);
        Assert.Equal(30, p.Values[2][1]);
        Assert.Equal(60, p.RowTotals[2]);
        Assert.Equal(310, p.GrandTotal);
        Assert.Equal(100, p.MaxCell);
        Assert.Equal(8, p.FilteredRowCount);
    }

    [Fact]
    public void Pivot_Average_TotalsAreWeightedCorrectly()
    {
        LensDataset ds = LensCsv.Parse(
            "组,列,值\n" +
            "甲,X,10\n" +
            "甲,X,20\n" +
            "甲,X,30\n" +
            "甲,Y,30\n" +
            "乙,Y,40\n");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("组", "列", "值", MeasureAggregate.Average));

        // 列合计：X 均值 (10+20+30)/3=20；Y 均值 (30+40)/2=35 → Y 在前
        Assert.Equal(["Y", "X"], p.ColumnKeys);
        Assert.Equal([35, 20], p.ColumnTotals);
        // 行合计：乙 40 排第一；甲 全部 4 个值 (10+20+30+30)/4=22.5（不是格均值 (20+30)/2=25）
        Assert.Equal(["乙", "甲"], p.RowKeys);
        Assert.Equal([40, 22.5], p.RowTotals);
        // 乙×Y = 40，乙×X 无数据 → null
        Assert.Equal(40, p.Values[0][0]);
        Assert.Null(p.Values[0][1]);
        // 甲×Y = 30，甲×X = (10+20+30)/3 = 20
        Assert.Equal(30, p.Values[1][0]);
        Assert.Equal(20, p.Values[1][1]);
        // 总计 (10+20+30+30+40)/5 = 26
        Assert.Equal(26, p.GrandTotal);
        Assert.Equal(40, p.MaxCell);
    }

    [Fact]
    public void Pivot_Count_CountsRowsRegardlessOfMissing()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", MeasureAggregate.Count));
        // 华东 3 行、华北 3 行（含销售额为空的一行）、华南 2 行 → 按计数降序（并列按键升序）
        Assert.Equal(["华东", "华北", "华南"], p.RowKeys);
        Assert.Equal([3, 3, 2], p.RowTotals);
        Assert.Equal([8], p.ColumnTotals);
        Assert.Equal(3, p.MaxCell);
        Assert.Equal(8, p.GrandTotal);
        // Count 也适用于文本度量列
        PivotResult textCount = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "渠道", MeasureAggregate.Count));
        Assert.Equal(8, textCount.GrandTotal);
    }

    [Fact]
    public void Pivot_NonNumericMeasure_FallsBackToRowCount()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "渠道", MeasureAggregate.Sum));
        Assert.Equal(8, p.GrandTotal);
        Assert.Equal(3, p.RowTotals[0]); // 排序最高：华南/华北/华东 中 3 行的组
    }

    [Fact]
    public void Pivot_MinAndMax()
    {
        LensDataset ds = PivotData();
        PivotResult min = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", MeasureAggregate.Min));
        PivotResult max = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", MeasureAggregate.Max));
        // 华南 min 40 / max 100；华北 min 50 / max 60；华东 min 10 / max 30
        Assert.Equal(10, min.GrandTotal);
        Assert.Equal(50, min.MaxCell);
        Assert.Equal(100, max.GrandTotal);
        int minIdx = min.RowKeys.ToList().IndexOf("华北");
        int maxIdx = max.RowKeys.ToList().IndexOf("华北");
        Assert.Equal(0, minIdx); // 最小：华北 50、华南 40、华东 10
        Assert.Equal(1, maxIdx); // 最大：华南 100、华北 60、华东 30
        Assert.Equal(50, min.RowTotals[minIdx]);
        Assert.Equal(60, max.RowTotals[maxIdx]);
        Assert.Equal(100, max.MaxCell);
    }

    [Fact]
    public void Pivot_Sum_SkipsMissingMeasures_NullWhenGroupAllMissing()
    {
        // 非空值 10,20,5,7,N/A → 4/5 = 80% 整数 → Integer（N/A 混合值在聚合时跳过）
        LensDataset ds = LensCsv.Parse("组,值\n甲,10\n甲,20\n乙,\n乙,N/A\n丙,5\n丙,7");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值", MeasureAggregate.Sum));
        // 甲=30，丙=12，乙 无有效值 → RowTotal 0；无列维度时乙的格为 null
        Assert.Equal(["甲", "丙", "乙"], p.RowKeys);
        Assert.Equal([30, 12, 0], p.RowTotals);
        Assert.Equal(30, p.Values[0][0]);
        Assert.Equal(12, p.Values[1][0]);
        Assert.Null(p.Values[2][0]);
        Assert.Equal(42, p.GrandTotal);
        Assert.Equal(30, p.MaxCell); // 最大格值（甲 30），不是合计 42
        Assert.Equal(3, p.GroupCount);
        Assert.Equal(6, p.FilteredRowCount);
    }

    [Fact]
    public void Pivot_Filters_AreRespected()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, [new FilterCondition("渠道", FilterOperator.Equals, "线下")], new PivotConfig("区域", null, "销售额"));
        Assert.Equal(3, p.FilteredRowCount);
        // 华东 30、华北 50、华南 40
        Assert.Equal(["华北", "华南", "华东"], p.RowKeys);
        Assert.Equal(120, p.GrandTotal);
        Assert.Equal(3, p.GroupCount);
    }

    [Fact]
    public void Pivot_TopN_Truncation_TotalsCoverAllFilteredRows()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", TopN: 2));
        // 全部组：华南 140、华北 110、华东 60 → Top2 = 华南、华北
        Assert.Equal(["华南", "华北"], p.RowKeys);
        Assert.Equal(3, p.GroupCount);
        Assert.Equal(1, p.TruncatedRows);
        Assert.Equal(250, p.RowTotals.Sum());
        // 列合计与总计仍基于全部筛选后数据（含被截断的 华东 60）
        Assert.Equal(310, p.ColumnTotals[0]);
        Assert.Equal(310, p.GrandTotal);
        Assert.Equal(140, p.MaxCell);
    }

    [Fact]
    public void Pivot_TopN_ClampedBetween1And50()
    {
        LensDataset ds = PivotData();
        PivotResult one = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", TopN: 0));
        Assert.Single(one.RowKeys);
        Assert.Equal("华南", one.RowKeys[0]);
        Assert.Equal(2, one.TruncatedRows);

        PivotResult neg = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", TopN: -5));
        Assert.Single(neg.RowKeys);

        PivotResult big = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额", TopN: 999));
        Assert.Equal(3, big.RowKeys.Count);
        Assert.Equal(0, big.TruncatedRows);
    }

    [Fact]
    public void Pivot_DateRowDimension_DefaultGrainIsMonth_SortedAscending()
    {
        LensDataset ds = PivotData();
        // 月度：1 月 60、2 月 140、3 月 110 → 即便总计不同，行键仍按时间升序
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "销售额", TopN: 12));
        Assert.Equal(["2025-01", "2025-02", "2025-03"], p.RowKeys);
        Assert.Equal([60, 140, 110], p.RowTotals);
        Assert.Equal(310, p.GrandTotal);

        // 显式月粒度与 None 一致
        PivotResult m = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "销售额", RowGrain: DateGrain.Month));
        Assert.Equal(["2025-01", "2025-02", "2025-03"], m.RowKeys);
        Assert.Equal(p.RowTotals, m.RowTotals);
    }

    [Fact]
    public void Pivot_DateRowDimension_TopNSelectsThenSortsAscending()
    {
        LensDataset ds = PivotData();
        // 取 Top2 = 2 月(140)、3 月(110)，再按时间升序 → 2 月、3 月
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "销售额", TopN: 2));
        Assert.Equal(["2025-02", "2025-03"], p.RowKeys);
        Assert.Equal(1, p.TruncatedRows);
        Assert.Equal(3, p.GroupCount);
    }

    [Fact]
    public void Pivot_DateRowDimension_DayAndWeekGrains()
    {
        LensDataset ds = PivotData();
        PivotResult day = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "销售额", RowGrain: DateGrain.Day, TopN: 12));
        Assert.Equal(8, day.RowKeys.Count);
        Assert.Equal("2025-01-05", day.RowKeys[0]);
        Assert.Equal("2025-03-10", day.RowKeys[^1]);
        Assert.Equal(10, day.RowTotals[0]);
        Assert.Equal(day.RowKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray(), day.RowKeys.ToArray());

        // 周粒度：以周一为起点。2025-01-05 是周日 → 2024-12-30；2025-01-20 是周一 → 2025-01-20
        PivotResult week = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "销售额", RowGrain: DateGrain.Week, TopN: 12));
        Assert.Contains("2024-12-30", week.RowKeys);
        Assert.Contains("2025-01-20", week.RowKeys);
        Assert.Equal(week.RowKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray(), week.RowKeys.ToArray());
        Assert.Equal(310, week.RowTotals.Sum());
    }

    [Fact]
    public void Pivot_DateWeekGrain_MondayBoundaries()
    {
        LensDataset ds = LensCsv.Parse("日期,值\n2025-01-05,1\n2025-01-06,2\n2025-01-08,3\n2025-01-12,4\n2025-01-13,5\n");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("日期", null, "值", RowGrain: DateGrain.Week, TopN: 12));
        // 2025-01-05(周日) → 2024-12-30(周一)：1；01-06~01-12 → 2025-01-06：2+3+4=9；01-13 → 2025-01-13：5
        Assert.Equal(["2024-12-30", "2025-01-06", "2025-01-13"], p.RowKeys);
        Assert.Equal([1, 9, 5], p.RowTotals);
        Assert.Equal(15, p.GrandTotal);
    }

    [Fact]
    public void Pivot_DateColumnDimension_DefaultMonth_SortedChronologically()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "日期", "销售额"));
        // 列维度默认按月：01/02/03 月，按时间升序（不是按合计降序）
        Assert.Equal(["2025-01", "2025-02", "2025-03"], p.ColumnKeys);
        Assert.True(p.HasColumnSplit);
        // 列合计：1 月 60，2 月 140，3 月 110
        Assert.Equal([60, 140, 110], p.ColumnTotals);
        // 华东 1 月 = 10+20+30 = 60；3 月无数据 → null
        int row = p.RowKeys.ToList().IndexOf("华东");
        Assert.Equal(60, p.Values[row][0]);
        Assert.Null(p.Values[row][1]);
        Assert.Null(p.Values[row][2]);
        Assert.Equal(60, p.RowTotals[row]);
    }

    [Fact]
    public void Pivot_DateColumnDimension_DayGrain_AndWeekGrain()
    {
        LensDataset ds = PivotData();
        PivotResult day = LensQuery.Pivot(ds, null, new PivotConfig("区域", "日期", "销售额", ColumnGrain: DateGrain.Day));
        Assert.Equal(8, day.ColumnKeys.Count);
        Assert.Equal("2025-01-05", day.ColumnKeys[0]);
        Assert.Equal("2025-03-10", day.ColumnKeys[^1]);
        Assert.Equal(day.ColumnKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray(), day.ColumnKeys.ToArray());

        PivotResult week = LensQuery.Pivot(ds, null, new PivotConfig("区域", "日期", "销售额", ColumnGrain: DateGrain.Week));
        Assert.Contains("2024-12-30", week.ColumnKeys);
        Assert.Equal(week.ColumnKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray(), week.ColumnKeys.ToArray());
        Assert.Equal(310, week.GrandTotal);
    }

    [Fact]
    public void Pivot_MaxCell_IgnoresNullsAndNegativeValues()
    {
        LensDataset ds = LensCsv.Parse("组,值\n甲,-10\n乙,-5\n丙,-1");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值"));
        Assert.Equal(0, p.MaxCell);
        Assert.Equal(-16, p.GrandTotal);
        Assert.Equal([-1, -5, -10], p.RowTotals);
        Assert.Equal(["丙", "乙", "甲"], p.RowKeys);
    }

    [Fact]
    public void Pivot_EmptyFilterResult_ReturnsEmptySafeResult()
    {
        LensDataset ds = PivotData();
        var filter = new[] { new FilterCondition("区域", FilterOperator.Equals, "不存在") };
        PivotResult noSplit = LensQuery.Pivot(ds, filter, new PivotConfig("区域", null, "销售额"));
        Assert.Empty(noSplit.RowKeys);
        Assert.Equal([""], noSplit.ColumnKeys);
        Assert.False(noSplit.HasColumnSplit);
        Assert.Empty(noSplit.Values);
        Assert.Empty(noSplit.RowTotals);
        Assert.Equal([0d], noSplit.ColumnTotals);
        Assert.Equal(0, noSplit.GrandTotal);
        Assert.Equal(0, noSplit.MaxCell);
        Assert.Equal(0, noSplit.GroupCount);
        Assert.Equal(0, noSplit.TruncatedRows);
        Assert.Equal(0, noSplit.FilteredRowCount);

        PivotResult split = LensQuery.Pivot(ds, filter, new PivotConfig("区域", "渠道", "销售额"));
        Assert.Empty(split.RowKeys);
        Assert.Empty(split.ColumnKeys);
        Assert.True(split.HasColumnSplit);
        Assert.Empty(split.ColumnTotals);
        Assert.Equal(0, split.GrandTotal);
    }

    [Fact]
    public void Pivot_InvalidConfig_ThrowsArgumentExceptionWithChineseMessage()
    {
        LensDataset ds = PivotData();
        var unknownRow = Assert.Throws<ArgumentException>(() => LensQuery.Pivot(ds, null, new PivotConfig("不存在", null, "销售额")));
        Assert.Contains("无效的透视配置", unknownRow.Message);
        var unknownMeasure = Assert.Throws<ArgumentException>(() => LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "不存在")));
        Assert.Contains("无效的透视配置", unknownMeasure.Message);
        var unknownCol = Assert.Throws<ArgumentException>(() => LensQuery.Pivot(ds, null, new PivotConfig("区域", "不存在", "销售额")));
        Assert.Contains("无效的透视配置", unknownCol.Message);
        Assert.Throws<ArgumentException>(() => LensQuery.Pivot(ds, null, null!));
    }

    [Fact]
    public void Pivot_EmptyColumnColumnMeansNoSplit()
    {
        LensDataset ds = PivotData();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "", "销售额"));
        Assert.False(p.HasColumnSplit);
        Assert.Equal([""], p.ColumnKeys);
    }

    [Fact]
    public void Pivot_MixedValuesInMeasure_AreSkipped()
    {
        // 非空 10 个：8 个有效整数 + N/A + bad → 80% 整数 → Integer
        LensDataset ds = LensCsv.Parse("组,值\n甲,10\n甲,20\n甲,30\n甲,40\n甲,N/A\n乙,5\n乙,7\n乙,8\n乙,9\n乙,bad");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值", MeasureAggregate.Sum));
        Assert.Equal(129, p.GrandTotal);
        int i = p.RowKeys.ToList().IndexOf("甲");
        Assert.Equal(100, p.RowTotals[i]);
        PivotResult count = LensQuery.Pivot(ds, null, new PivotConfig("组", null, "值", MeasureAggregate.Count));
        Assert.Equal(10, count.GrandTotal);
    }

    [Fact]
    public void Pivot_LargeDataset_IsFastAndConsistent()
    {
        var sb = new StringBuilder("区域,月份,销售额\n");
        string[] regions = ["华东", "华南", "华北", "西南", "华中"];
        for (int i = 0; i < 20000; i++)
        {
            sb.Append(regions[i % regions.Length]).Append(",2025-").Append((i % 6 + 1).ToString("00", CultureInfo.InvariantCulture))
              .Append(',').Append((i % 100 + 1).ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "月份", "销售额"));
        Assert.Equal(20000, p.FilteredRowCount);
        Assert.Equal(5, p.GroupCount);
        Assert.Equal(6, p.ColumnKeys.Count); // 列维度不截断：6 个月
        Assert.Equal(["2025-01", "2025-02", "2025-03", "2025-04", "2025-05", "2025-06"], p.ColumnKeys);
        Assert.Equal(1010000, p.GrandTotal);
    }
}
