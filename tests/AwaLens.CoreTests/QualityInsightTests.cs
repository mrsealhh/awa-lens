using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class QualityInsightTests
{
    [Fact]
    public void Quality_CleanData_Scores100_LabelExcellent()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,2\n2,4\n3,6\n4,8\n5,10");
        Assert.Equal(0, ds.DuplicateRowCount);
        Assert.Equal(0, ds.ParseWarnings);
        Assert.Equal(100, ds.QualityScore);
        Assert.Equal("优秀", ds.QualityLabel);
    }

    [Fact]
    public void Quality_MixedTypeColumn_SubtractsFourPerColumn()
    {
        LensDataset ds = LensCsv.Parse("值\n1\n2\n3\n4\nN/A");
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
        Assert.Equal(96, ds.QualityScore);
        Assert.Equal("优秀", ds.QualityLabel);
    }

    [Fact]
    public void Quality_DuplicateRows_RatioTimes20()
    {
        // 10 行中第 2、3 行与第 1 行完全重复 → 2 行重复，占 20% → 扣 4 分
        string csv = "a,b\n1,x\n2,y\n3,z\n4,w\n5,v\n6,u\n7,t\n1,x\n1,x\n8,s";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(2, ds.DuplicateRowCount);
        Assert.Equal(96, ds.QualityScore);
    }

    [Fact]
    public void Quality_ParseWarnings_CappedAtFive()
    {
        var sb3 = new StringBuilder("a,b\n1,1\n2,2\n3,3\n4,4\n101,101,9\n102,102,9\n103,103,9\n");
        LensDataset d3 = LensCsv.Parse(sb3.ToString());
        Assert.Equal(3, d3.ParseWarnings);
        Assert.Equal(97, d3.QualityScore);

        var sb8 = new StringBuilder("a,b\n1,1\n2,2\n3,3\n4,4\n");
        for (int i = 0; i < 8; i++) sb8.Append(101 + i).Append(',').Append(201 + i).Append(",9\n");
        LensDataset d8 = LensCsv.Parse(sb8.ToString());
        Assert.Equal(8, d8.ParseWarnings);
        Assert.Equal(95, d8.QualityScore);
    }

    [Fact]
    public void Quality_MissingRate_PerColumnPenaltyAndCap()
    {
        // 10 行中 a 列缺失 5 行（50%）→ round(0.5*15)=8 分
        string csv = "a,b\n1,1\n2,2\n3,3\n4,4\n5,5\n,6\n,7\n,8\n,9\n,10";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.Equal(0.5, ds.Profiles[0].MissingRate, 10);
        Assert.Equal(92, ds.QualityScore);

        // a 列 100% 缺失：每列缺失扣分封顶 12；a/b/d 都是常量列各扣 2；c 列各不相同避免重复行
        var sb = new StringBuilder("a,b,c,d\n");
        for (int i = 0; i < 10; i++) sb.Append(",x,").Append(i + 1).Append(",z\n");
        LensDataset many = LensCsv.Parse(sb.ToString());
        Assert.Equal(0, many.DuplicateRowCount);
        Assert.Equal(100 - 12 - 6, many.QualityScore);
    }

    [Fact]
    public void Quality_ConstantColumn_SubtractsTwo()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,同\n2,同\n3,同");
        Assert.Equal(98, ds.QualityScore);
    }

    [Theory]
    [InlineData(100, "优秀")]
    [InlineData(90, "优秀")]
    [InlineData(89, "良好")]
    [InlineData(75, "良好")]
    [InlineData(74, "一般")]
    [InlineData(60, "一般")]
    [InlineData(59, "需清洗")]
    [InlineData(0, "需清洗")]
    public void QualityLabel_Boundaries(int score, string expected)
    {
        var ds = new LensDataset { QualityScore = score };
        Assert.Equal(expected, ds.QualityLabel);
    }

    [Fact]
    public void Quality_ScoreClampedTo0Through100()
    {
        Assert.InRange(LensCsv.Parse("a\n1\n2\n3").QualityScore, 0, 100);
        LensDataset ds = LensCsv.Parse("a\n1\n2\n3");
        Assert.Equal(100, ds.QualityScore);
    }

    [Fact]
    public void Insights_TinyCleanDataset_ReturnsCleanAndSummary()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,2\n2,4\n3,6\n4,8\n5,10");
        Assert.Equal(["clean", "summary"], ds.Insights.Select(i => i.Id).ToArray());
        Assert.Equal("sparkle", ds.Insights[0].Icon);
        Assert.Contains("数据干净", ds.Insights[0].Title);
        Assert.Equal("layers", ds.Insights[1].Icon);
        Assert.Equal("共 5 行 × 2 列", ds.Insights[1].Title);
        Assert.Equal(InsightTone.Neutral, ds.Insights[0].Tone);
    }

    [Fact]
    public void Insights_Concentration_TopCategoryShareAtLeast25Percent()
    {
        LensDataset ds = LensCsv.Parse("区域,销售额\n甲,80\n乙,20");
        Insight first = ds.Insights[0];
        Assert.Equal("concentration", first.Id);
        Assert.Equal("甲贡献了 80% 的销售额", first.Title);
        Assert.Equal(InsightTone.Positive, first.Tone);
        Assert.Equal("pie", first.Icon);
        Assert.Contains("乙", first.Detail);
        Assert.Contains("求和", first.Detail);
        Assert.Contains("summary", ds.Insights.Select(i => i.Id));
    }

    [Fact]
    public void Insights_Concentration_Below25Percent_DoesNotTrigger()
    {
        // 最高占比 24%（< 25%），且数值分布不产生离群值
        LensDataset ds = LensCsv.Parse("区域,销售额\n甲,24\n乙,21\n丙,20\n丁,18\n戊,17");
        Assert.DoesNotContain("concentration", ds.Insights.Select(i => i.Id));
        Assert.Equal(["clean", "summary"], ds.Insights.Select(i => i.Id).ToArray());
    }

    [Fact]
    public void Insights_Concentration_PrefersKeywordMeasureColumn()
    {
        // 数值列中 销售额 优先于排在前面的 数量
        LensDataset ds = LensCsv.Parse("区域,数量,销售额\n甲,10,80\n乙,90,20");
        Insight first = ds.Insights[0];
        Assert.Equal("concentration", first.Id);
        Assert.Contains("销售额", first.Title);
    }

    [Fact]
    public void Insights_Trend_GrowthIsPositive_TrendUp()
    {
        LensDataset ds = LensCsv.Parse("日期,销售额\n2025-01-10,100\n2025-02-10,100\n2025-03-10,120\n2025-04-10,150");
        Insight trend = ds.Insights.First(i => i.Id == "trend");
        Assert.Equal("4 月销售额较 3 月增长 25%", trend.Title);
        Assert.Equal(InsightTone.Positive, trend.Tone);
        Assert.Equal("trend-up", trend.Icon);
        Assert.Contains("150", trend.Detail);
        Assert.Contains("120", trend.Detail);
    }

    [Fact]
    public void Insights_Trend_DeclineIsWarning_TrendDown()
    {
        // 跨度 59 天 → 按日分桶
        LensDataset ds = LensCsv.Parse("日期,销售额\n2025-01-10,100\n2025-02-10,130\n2025-03-10,90");
        Insight trend = ds.Insights.First(i => i.Id == "trend");
        Assert.Equal("3 月 10 日销售额较 2 月 10 日下降 31%", trend.Title);
        Assert.Equal(InsightTone.Warning, trend.Tone);
        Assert.Equal("trend-down", trend.Icon);
    }

    [Fact]
    public void Insights_Trend_ShortSpanUsesDayBuckets()
    {
        LensDataset ds = LensCsv.Parse("日期,销售额\n2025-01-01,10\n2025-01-05,10\n2025-01-10,20");
        Insight trend = ds.Insights.First(i => i.Id == "trend");
        Assert.Equal("1 月 10 日销售额较 1 月 5 日增长 100%", trend.Title);
    }

    [Fact]
    public void Insights_Trend_BelowThreshold_DoesNotTrigger()
    {
        LensDataset ds = LensCsv.Parse("日期,销售额\n2025-01-10,100\n2025-03-10,105");
        Assert.DoesNotContain("trend", ds.Insights.Select(i => i.Id));
    }

    [Fact]
    public void Insights_Outliers_IqrFenceDetection()
    {
        string csv = "数值,备注\n10,x\n11,x\n12,x\n11,x\n10,x\n12,x\n11,x\n10,x\n100,x";
        LensDataset ds = LensCsv.Parse(csv);
        Insight outl = ds.Insights.First(i => i.Id == "outliers");
        Assert.Equal("数值有 1 个离群值", outl.Title);
        Assert.Equal("alert", outl.Icon);
        Assert.Contains("最高为 100", outl.Detail);
        Assert.Contains("中位数", outl.Detail);
        Assert.Contains("倍", outl.Detail);
    }

    [Fact]
    public void Insights_Outliers_MaxNonPositive_DoesNotTrigger()
    {
        string csv = "数值,备注\n-10,x\n-11,x\n-12,x\n-11,x\n-10,x\n-12,x\n-11,x\n-10,x\n-100,x";
        LensDataset ds = LensCsv.Parse(csv);
        Assert.DoesNotContain("outliers", ds.Insights.Select(i => i.Id));
    }

    [Fact]
    public void Insights_Duplicates_ReportedAsWarningLayers()
    {
        LensDataset ds = LensCsv.Parse("a,b\n1,x\n2,y\n1,x");
        Insight dup = ds.Insights.First(i => i.Id == "duplicate");
        Assert.Equal("发现 1 行重复记录", dup.Title);
        Assert.Equal(InsightTone.Warning, dup.Tone);
        Assert.Equal("layers", dup.Icon);
        Assert.Contains("1/3", dup.Detail);
    }

    [Fact]
    public void Insights_Missing_ReportsWorstColumn()
    {
        string csv = "名称,备注,城市\n甲,a,上海\n乙,,上海\n丙,b,上海\n丁,,上海\n戊,c,上海";
        LensDataset ds = LensCsv.Parse(csv);
        Insight missing = ds.Insights[0];
        Assert.Equal("missing", missing.Id);
        Assert.Equal("1 列存在缺失", missing.Title);
        Assert.Equal(InsightTone.Warning, missing.Tone);
        Assert.Equal("shield", missing.Icon);
        Assert.Contains("备注", missing.Detail);
        Assert.Contains("40%", missing.Detail); // 5 行中缺失 2 行
        Assert.Contains("缺失 2 行", missing.Detail);
    }

    [Fact]
    public void Insights_Correlation_PearsonAbove07()
    {
        var sb = new StringBuilder("x,y\n");
        for (int i = 1; i <= 12; i++) sb.Append(i).Append(',').Append(2 * i + 1).Append('\n');
        LensDataset ds = LensCsv.Parse(sb.ToString());
        Insight corr = ds.Insights.First(i => i.Id == "correlation");
        Assert.Equal("x 与 y 高度相关 (r=1.00)", corr.Title);
        Assert.Equal("sparkle", corr.Icon);
        Assert.Equal(InsightTone.Neutral, corr.Tone);
        Assert.Contains("12 组", corr.Detail);
    }

    [Fact]
    public void Insights_Correlation_RequiresAtLeast10Rows()
    {
        var sb = new StringBuilder("x,y\n");
        for (int i = 1; i <= 9; i++) sb.Append(i).Append(',').Append(2 * i + 1).Append('\n');
        LensDataset ds = LensCsv.Parse(sb.ToString());
        Assert.DoesNotContain("correlation", ds.Insights.Select(i => i.Id));
        Assert.Equal(["clean", "summary"], ds.Insights.Select(i => i.Id).ToArray());
    }

    [Fact]
    public void Insights_NeverEmpty_AndAlwaysHaveValidIconAndText()
    {
        string[] csvs =
        [
            "a\n1",
            "a,b\n1,x\n2,y",
            "x,y\n1,2\n2,4\n3,6\n4,8\n5,10",
            "区域,销售额\n甲,80\n乙,20",
        ];
        var allowedIcons = new HashSet<string> { "pie", "trend-up", "trend-down", "alert", "sparkle", "shield", "layers" };
        foreach (string csv in csvs)
        {
            LensDataset ds = LensCsv.Parse(csv);
            Assert.NotEmpty(ds.Insights);
            Assert.InRange(ds.Insights.Count, 1, 5);
            foreach (Insight i in ds.Insights)
            {
                Assert.False(string.IsNullOrWhiteSpace(i.Id));
                Assert.False(string.IsNullOrWhiteSpace(i.Title));
                Assert.False(string.IsNullOrWhiteSpace(i.Detail));
                Assert.Contains(i.Icon, allowedIcons);
                Assert.True(Enum.IsDefined(i.Tone));
            }
        }
    }

    [Fact]
    public void Insights_QualityLowWithoutMissingColumns_TriggersQualityInsight()
    {
        // 5 个混合类型列（-20）、1 个常量列（-2）、5 行超长被截断（-5）→ 73 分；没有任何缺失列
        var sb = new StringBuilder("c1,c2,c3,c4,c5,c6\n");
        for (int i = 1; i <= 10; i++)
        {
            sb.Append(i).Append(',').Append((i + 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture))
              .Append(',').Append(i).Append(',').Append((i + 0.25).ToString(System.Globalization.CultureInfo.InvariantCulture))
              .Append(",2025-01-").Append(i.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(",同\n");
        }
        sb.Append("N/A,N/A,N/A,N/A,N/A,同\n");
        for (int i = 0; i < 5; i++)
        {
            sb.Append(101 + i).Append(',').Append((101 + i + 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture))
              .Append(',').Append(101 + i).Append(',').Append((101 + i + 0.25).ToString(System.Globalization.CultureInfo.InvariantCulture))
              .Append(",2025-02-").Append((i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(",同,额外字段\n");
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());
        Assert.Equal(73, ds.QualityScore);
        Assert.All(ds.Profiles, p => Assert.DoesNotContain(p.Flags, f => f.StartsWith("缺失")));
        Insight first = ds.Insights[0];
        Assert.Equal("quality", first.Id);
        Assert.Equal("数据质量评分 73 分", first.Title);
        Assert.Equal(InsightTone.Warning, first.Tone);
        Assert.Equal("shield", first.Icon);
        Assert.Contains("混合类型", first.Detail);
    }

    [Fact]
    public void Insights_MaxFive_AndOrderedByImportance()
    {
        // 同时触发：缺失、趋势、集中度、离群值、重复行、相关性 → 最多 5 条，按重要性排序
        var sb = new StringBuilder("日期,区域,销售额,数量\n");
        for (int m = 1; m <= 6; m++)
        {
            for (int k = 0; k < 8; k++)
            {
                double sales = m == 3 ? 20 : 40 + m * 5;
                string region = k < 7 ? "华东" : "华南";
                sb.Append("2025-0").Append(m).Append("-15,").Append(region).Append(',')
                  .Append((sales + k).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(k == 0 ? "" : (k + m).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
        }
        sb.Append("2025-06-15,华东,999,99\n");
        sb.Append("2025-06-15,华东,999,99\n");
        sb.Append("2025-06-15,华东,999,99\n");
        sb.Append("2025-06-15,华东,999,99\n");
        LensDataset ds = LensCsv.Parse(sb.ToString());
        // 缺失（数量，6 行）与重复行（3 行）合并为一张质量卡（占 2 个槽位），不再出现 duplicate 卡
        Assert.Equal(4, ds.Insights.Count);
        Assert.Equal(["missing", "trend", "concentration", "outliers"], ds.Insights.Select(i => i.Id).ToArray());
        Assert.DoesNotContain("duplicate", ds.Insights.Select(i => i.Id));
        Assert.Equal("数量缺失 12%，另有 3 行重复", ds.Insights[0].Title);
        Assert.Contains("3 行完全重复", ds.Insights[0].Detail);
    }

    [Fact]
    public void Insights_MissingAndDuplicates_MergeIntoOneQualityCard()
    {
        // 备注缺失 1/4 = 25%；第 0 行与第 2 行完全重复（1 行重复）；无其他规则触发
        LensDataset ds = LensCsv.Parse("名称,备注,城市\n甲,a,上海\n乙,,上海\n甲,a,上海\n丙,b,北京");
        Assert.Equal(1, ds.DuplicateRowCount);
        Assert.Equal(["missing", "summary"], ds.Insights.Select(i => i.Id).ToArray());
        Insight merged = ds.Insights[0];
        Assert.Equal("备注缺失 25%，另有 1 行重复", merged.Title);
        Assert.Equal(InsightTone.Warning, merged.Tone);
        Assert.Equal("shield", merged.Icon);
        Assert.Contains("“备注”缺失最严重", merged.Detail);
        Assert.Contains("缺失 1 行", merged.Detail);
        Assert.Contains("25%", merged.Detail);
        Assert.Contains("1 行完全重复", merged.Detail);
        Assert.Contains("去重", merged.Detail);
        Assert.DoesNotContain("duplicate", ds.Insights.Select(i => i.Id));
    }

    [Fact]
    public void Insights_Trend_LatinMeasureName_HasSpacesAroundIt()
    {
        LensDataset ds = LensCsv.Parse("月份,MRR\n2025-01,100\n2025-02,100\n2025-03,80\n2025-04,110");
        Insight trend = ds.Insights.First(i => i.Id == "trend");
        Assert.Equal("4 月 MRR 较 3 月增长 38%", trend.Title);
        Assert.Equal(InsightTone.Positive, trend.Tone);
    }
}
