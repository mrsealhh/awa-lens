using System;
using System.Collections.Generic;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class TypeInferenceProfileTests
{
    [Fact]
    public void InferKind_IntegerDecimalDateBooleanAndText()
    {
        string csv =
            "整数,小数,日期,布尔,文本,零一\n" +
            "1,1.5,2025-01-01,是,甲,0\n" +
            "2,2.25,2025-01-02,否,乙,1\n" +
            "3,3.75,2025-01-03,是,丙,0\n" +
            "4,4.5,2025-01-04,否,丁,1\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[1]);
        Assert.Equal(ColumnKind.Date, ds.Kinds[2]);
        Assert.Equal(ColumnKind.Boolean, ds.Kinds[3]);
        Assert.Equal(ColumnKind.Text, ds.Kinds[4]);
        // 1/0 不应被误判为布尔
        Assert.Equal(ColumnKind.Integer, ds.Kinds[5]);
    }

    [Fact]
    public void InferKind_BooleanWords_CaseInsensitive()
    {
        string csv = "b1,b2\nTRUE,Yes\nyes,no\nNo,是\n是,否\nN,Y\n是,否\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.All(ds.Kinds, k => Assert.Equal(ColumnKind.Boolean, k));
    }

    [Fact]
    public void InferKind_NumericStringsStartingWithZero_AreInteger()
    {
        LensDataset ds = LensCsv.Parse("编号值\n007\n008\n009");
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
    }

    [Fact]
    public void InferKind_AllSupportedDateFormats()
    {
        string csv =
            "d1,d2,d3,d4,d5,d6,d7\n" +
            "2025-01-05,2025/2/7,2025年3月8日,2025-04-01 12:30:00,2025-01-01T08:00:00,2025/5/6 9:30,2025-01\n" +
            "2025-02-06,2025/3/8,2025年4月9日,2025-05-02 13:31:00,2025-02-02T09:00:00,2025/6/7 10:30,2025-02\n" +
            "2025-03-07,2025/4/9,2025年5月10日,2025-06-03 14:32:00,2025-03-03T10:00:00,2025/7/8 11:30,2025-03\n";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.All(ds.Kinds, k => Assert.Equal(ColumnKind.Date, k));
    }

    [Fact]
    public void InferKind_PlainNumbersAreNotDates()
    {
        LensDataset ds = LensCsv.Parse("年份,编码\n2025,20250101\n2024,20250202\n2023,20250303");
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
        Assert.Equal(ColumnKind.Integer, ds.Kinds[1]);
    }

    [Fact]
    public void InferKind_Dominance80PercentRule_AndMixedFlag()
    {
        // 8 个整数 + 2 个 N/A = 80% → Integer，且标记混合类型。
        string eightOfTen = "值\n" + string.Join("\n", Enumerable.Repeat("1", 8)) + "\nN/A\nN/A";
        LensDataset ok = LensCsv.Parse(eightOfTen);
        Assert.Equal(ColumnKind.Integer, ok.Kinds[0]);
        Assert.Contains("混合类型", ok.Profiles[0].Flags);

        // 7 个整数 + 3 个 N/A = 70% → Text，不标记混合类型。
        string sevenOfTen = "值\n" + string.Join("\n", Enumerable.Repeat("1", 7)) + "\nN/A\nN/A\nN/A";
        LensDataset text = LensCsv.Parse(sevenOfTen);
        Assert.Equal(ColumnKind.Text, text.Kinds[0]);
        Assert.DoesNotContain("混合类型", text.Profiles[0].Flags);
    }

    [Fact]
    public void InferKind_OnlyUsesFirst200NonMissingCells_ButMixedScansAllRows()
    {
        var sb = new System.Text.StringBuilder("值\n");
        for (int i = 0; i < 200; i++) sb.Append("1\n");
        for (int i = 0; i < 5; i++) sb.Append("坏值\n");
        LensDataset ds = LensCsv.Parse(sb.ToString());
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
        Assert.Contains("混合类型", ds.Profiles[0].Flags);
        // 5 个坏值在统计时被跳过
        Assert.Equal(1, ds.Profiles[0].NumericAverage);
        Assert.Equal(2, ds.Profiles[0].UniqueCount); // "1" 与 "坏值"
    }

    [Fact]
    public void InferKind_IntegerValuesThatOverflowLong_AreDecimal()
    {
        LensDataset ds = LensCsv.Parse("大数\n99999999999999999999\n1.5\n2");
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[0]);
    }

    [Fact]
    public void InferKind_EmptyColumn_IsText()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,\n2,\n3,");
        Assert.Equal(ColumnKind.Text, ds.Kinds[1]);
        Assert.Equal(3, ds.Profiles[1].MissingCount);
        Assert.Equal(1.0, ds.Profiles[1].MissingRate);
        Assert.Contains("常量列", ds.Profiles[1].Flags);
    }

    [Fact]
    public void Profile_MissingRateAndCount_AndFlagThreshold()
    {
        LensDataset a = LensCsv.Parse("x,y\n1,1\n2,\n3,3\n4,\n5,5");
        Assert.Equal(2, a.Profiles[1].MissingCount);
        Assert.Equal(0.4, a.Profiles[1].MissingRate, 10);
        Assert.Contains("缺失 40%", a.Profiles[1].Flags);

        // 4% 缺失不触发标记，5% 触发（用第二列占位，避免整行空白被当作空行跳过）
        var sb4 = new System.Text.StringBuilder("x,占位\n");
        for (int i = 0; i < 96; i++) sb4.Append("1,a\n");
        for (int i = 0; i < 4; i++) sb4.Append(",a\n");
        LensDataset d4 = LensCsv.Parse(sb4.ToString());
        Assert.Equal(4, d4.Profiles[0].MissingCount);
        Assert.DoesNotContain(d4.Profiles[0].Flags, f => f.StartsWith("缺失"));

        var sb5 = new System.Text.StringBuilder("x,占位\n");
        for (int i = 0; i < 95; i++) sb5.Append("1,a\n");
        for (int i = 0; i < 5; i++) sb5.Append(",a\n");
        LensDataset d5 = LensCsv.Parse(sb5.ToString());
        Assert.Equal(5, d5.Profiles[0].MissingCount);
        Assert.Contains("缺失 5%", d5.Profiles[0].Flags);
    }

    [Fact]
    public void Profile_NumericStats_AverageMedianRangeStatsText()
    {
        LensDataset ds = LensCsv.Parse("值\n10\n20\n30\n40");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(10, p.NumericMin);
        Assert.Equal(40, p.NumericMax);
        Assert.Equal(25, p.NumericAverage);
        Assert.Equal(25, p.NumericMedian);
        Assert.Equal("10 – 40", p.RangeText);
        Assert.Equal("均值 25 · 中位 25", p.StatsText);
        Assert.True(p.IsNumeric);
        Assert.False(p.IsDate);

        // 奇数个数 → 中位数取中间值；小数抹平显示
        LensDataset odd = LensCsv.Parse("值\n1\n2\n100");
        ColumnProfile op = odd.Profiles[0];
        Assert.Equal(2, op.NumericMedian);
        Assert.Equal(34.33, op.NumericAverage!.Value, 2);
        Assert.Contains("均值 34.33 · 中位 2", op.StatsText);
    }

    [Fact]
    public void Profile_NumericFormattedWithThousands_AndWanYi()
    {
        LensDataset ds = LensCsv.Parse("值\n1000\n25000000");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal("1,000 – 2500万", p.RangeText);
        Assert.Contains("均值 1250.05万", p.StatsText);
    }

    [Fact]
    public void Profile_NumericMixedValues_SkippedForStatsButRawKept()
    {
        // 4 个小数 + 1 个 N/A → 80% 小数 → Decimal；N/A 仅从统计中跳过，仍计入唯一值/Top 值
        LensDataset ds = LensCsv.Parse("值\n10.5\n20.5\n30.5\n40.5\nN/A");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(ColumnKind.Decimal, p.Kind);
        Assert.Equal(0, p.MissingCount);
        Assert.Equal(5, p.UniqueCount);
        Assert.Contains("混合类型", p.Flags);
        Assert.Equal(10.5, p.NumericMin);
        Assert.Equal(40.5, p.NumericMax);
        Assert.Equal(25.5, p.NumericAverage);
        Assert.Equal(25.5, p.NumericMedian);
        Assert.Contains(p.TopValues, t => t.Value == "N/A" && t.Count == 1);
    }

    [Fact]
    public void Profile_TopValues_SortedByCountDescThenValueAsc_MaxSix()
    {
        LensDataset ds = LensCsv.Parse("x\nb\na\nb\na\nc\nc\nc\nd\ne\nf\ng\nh");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(6, p.TopValues.Count);
        Assert.Equal(new CategoryCount("c", 3), p.TopValues[0]);
        Assert.Equal(new CategoryCount("a", 2), p.TopValues[1]);
        Assert.Equal(new CategoryCount("b", 2), p.TopValues[2]);
        Assert.Equal(new CategoryCount("d", 1), p.TopValues[3]);
        Assert.Equal(8, p.UniqueCount);
    }

    [Fact]
    public void Profile_NumericAndDateColumns_AlsoProvideTopValues()
    {
        LensDataset ds = LensCsv.Parse("n,d\n5,2025-01-01\n5,2025-01-01\n6,2025-01-02");
        Assert.Equal(new CategoryCount("5", 2), ds.Profiles[0].TopValues[0]);
        Assert.Equal(new CategoryCount("2025-01-01", 2), ds.Profiles[1].TopValues[0]);
    }

    [Fact]
    public void Profile_Histogram_Always12_NormalizedAndMinNonZero()
    {
        LensDataset ds = LensCsv.Parse("数值\n" + string.Join("\n", Enumerable.Range(1, 100)));
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(12, p.Histogram.Count);
        Assert.All(p.Histogram, h => Assert.InRange(h, 0.0, 1.0));
        Assert.Equal(1.0, p.Histogram.Max(), 10);
        Assert.All(p.Histogram.Where(h => h > 0), h => Assert.True(h >= 0.08));
        Assert.True(p.Histogram.Sum() > 0);
    }

    [Fact]
    public void Profile_Histogram_Text_UsesTopValuesNormalizedAndPaddedZeros()
    {
        LensDataset ds = LensCsv.Parse("类别\nA\nA\nA\nA\nB\nB\nC\nC\nC\nC\nC\nC\nC\nC\nC\nC\nC\nC\nC\nC");
        // A:4, B:2, C:14 → 排序 C,A,B → 归一化 1, 4/14=0.2857, 2/14=0.1429，其余 0
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(12, p.Histogram.Count);
        Assert.Equal(1.0, p.Histogram[0], 10);
        Assert.Equal(4.0 / 14.0, p.Histogram[1], 3);
        Assert.Equal(2.0 / 14.0, p.Histogram[2], 3);
        for (int i = 3; i < 12; i++) Assert.Equal(0.0, p.Histogram[i]);
    }

    [Fact]
    public void Profile_Histogram_MinimumNonZeroBarIs008()
    {
        // 100 个 0 与 1 个 1 → 1 所在的桶比例为 1/100，应被抬到 0.08
        LensDataset ds = LensCsv.Parse("值\n" + string.Join("\n", Enumerable.Repeat("0", 100)) + "\n1");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(1.0, p.Histogram[0], 10);
        Assert.Equal(0.08, p.Histogram[11], 10);
    }

    [Fact]
    public void Profile_DateStats_RangeTextAndDistinctDates()
    {
        LensDataset ds = LensCsv.Parse("日期\n2025-01-01\n2025-03-15\n2025-01-01\n2025-02-10");
        ColumnProfile p = ds.Profiles[0];
        Assert.True(p.IsDate);
        Assert.Equal("2025-01-01 → 2025-03-15", p.RangeText);
        Assert.Equal("3 个不同日期", p.StatsText);
        Assert.Null(p.NumericMin);
        Assert.Null(p.NumericMax);
        Assert.Null(p.NumericAverage);
        Assert.Null(p.NumericMedian);
        Assert.Equal(12, p.Histogram.Count);
        Assert.Equal(1.0, p.Histogram.Max(), 10);
        Assert.All(p.Histogram.Where(h => h > 0), h => Assert.True(h >= 0.08));
    }

    [Fact]
    public void Profile_BooleanStats_AndHistogram()
    {
        LensDataset ds = LensCsv.Parse("是否\n是\n是\n是\n否");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(ColumnKind.Boolean, p.Kind);
        Assert.False(p.IsNumeric);
        Assert.Equal("是 3 · 否 1", p.StatsText);
        Assert.Equal(1.0, p.Histogram[0], 10);
        Assert.Equal(1.0 / 3.0, p.Histogram[1], 3);
        Assert.Equal(0.0, p.Histogram[2]);
        Assert.Null(p.RangeText);
    }

    [Fact]
    public void Profile_TextStats_UniqueCountText()
    {
        LensDataset ds = LensCsv.Parse("颜色\n红\n绿\n蓝\n红");
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal("3 个取值", p.StatsText);
        Assert.Equal(3, p.UniqueCount);
        Assert.Null(p.RangeText);
    }

    [Fact]
    public void Profile_Flags_ConstantAndHighCardinality()
    {
        // 常量列
        LensDataset constant = LensCsv.Parse("a,b\n1,x\n1,x\n1,x");
        Assert.Contains("常量列", constant.Profiles[0].Flags);
        Assert.Contains("常量列", constant.Profiles[1].Flags);
        Assert.DoesNotContain("常量列", LensCsv.Parse("a\n1").Profiles[0].Flags); // 只有 1 行不算常量列

        // 高基数：rows > 20 且 unique > max(20, rows*0.5)
        var sb = new System.Text.StringBuilder("文本\n");
        for (int i = 0; i < 30; i++) sb.Append("v").Append(i).Append('\n');
        LensDataset high = LensCsv.Parse(sb.ToString());
        Assert.Contains("高基数", high.Profiles[0].Flags);

        // 15 个取值 / 30 行 → 不高基数
        var sb2 = new System.Text.StringBuilder("文本\n");
        for (int i = 0; i < 30; i++) sb2.Append("v").Append(i % 15).Append('\n');
        LensDataset mid = LensCsv.Parse(sb2.ToString());
        Assert.DoesNotContain("高基数", mid.Profiles[0].Flags);

        // 行数 <= 20 不触发高基数
        var sb3 = new System.Text.StringBuilder("文本\n");
        for (int i = 0; i < 20; i++) sb3.Append("v").Append(i).Append('\n');
        LensDataset small = LensCsv.Parse(sb3.ToString());
        Assert.DoesNotContain("高基数", small.Profiles[0].Flags);
    }

    [Fact]
    public void Profile_Flags_OrderIsDeterministic()
    {
        // 8 空 + 10 个 1 + 2 个 N/A：非空里 10/12=83% 是整数 → Integer；缺失 40% + 混合类型
        var sb = new System.Text.StringBuilder("值,占位\n");
        for (int i = 0; i < 8; i++) sb.Append(",o\n");
        for (int i = 0; i < 10; i++) sb.Append("1,o\n");
        sb.Append("N/A,o\nN/A,o\n");
        LensDataset ds = LensCsv.Parse(sb.ToString());
        ColumnProfile p = ds.Profiles[0];
        Assert.Equal(ColumnKind.Integer, p.Kind);
        Assert.Equal(["缺失 40%", "混合类型"], p.Flags);
    }
}
