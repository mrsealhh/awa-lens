using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class SampleCatalogTests
{
    [Fact]
    public void Samples_ContainsFourDatasetsWithMetadata()
    {
        IReadOnlyList<DatasetInfo> samples = LensCatalog.Samples;
        Assert.Equal(4, samples.Count);
        Assert.Equal(["orders", "saas", "weather", "live"], samples.Select(s => s.Id).ToArray());

        DatasetInfo orders = samples[0];
        Assert.Contains("电商订单", orders.Name);
        Assert.Equal("零售", orders.Badge);
        Assert.Equal("#D97706", orders.AccentHex);
        Assert.Equal(620, orders.Rows);
        Assert.Equal(12, orders.Columns);
        Assert.Contains("620", orders.Subtitle);
        Assert.False(string.IsNullOrWhiteSpace(orders.Description));

        DatasetInfo saas = samples[1];
        Assert.Contains("SaaS", saas.Name);
        Assert.Equal("订阅", saas.Badge);
        Assert.Equal("#0F766E", saas.AccentHex);
        Assert.Equal(72, saas.Rows);
        Assert.Equal(9, saas.Columns);
        Assert.Contains("72", saas.Subtitle);

        DatasetInfo weather = samples[2];
        Assert.Contains("气温", weather.Name);
        Assert.Equal("气象", weather.Badge);
        Assert.Equal("#3F7D4E", weather.AccentHex);
        Assert.Equal(905, weather.Rows);
        Assert.Equal(8, weather.Columns);
        Assert.Contains("5 城", weather.Subtitle);
        Assert.Contains("905", weather.Subtitle);

        DatasetInfo live = samples[3];
        Assert.Equal("门店流水 · 分钟级明细", live.Name);
        Assert.Equal("2025-06-18 ~ 06-20 · 4,320 条", live.Subtitle);
        Assert.Equal("某门店 618 大促三天的分钟级销售、客流与客单价流水（含大促 / 周末时段）。", live.Description);
        Assert.Equal("零售", live.Badge);
        Assert.Equal(4320, live.Rows);
        Assert.Equal(5, live.Columns);
        Assert.Equal("#B94A3D", live.AccentHex);
        Assert.Equal("live", LensCatalog.LiveId);

        Assert.Equal(orders, LensCatalog.SampleInfo("orders"));
        Assert.Equal(saas, LensCatalog.SampleInfo("saas"));
        Assert.Equal(weather, LensCatalog.SampleInfo("weather"));
        Assert.Equal(live, LensCatalog.SampleInfo("live"));
        Assert.Same(LensCatalog.Samples, LensCatalog.Samples);
    }

    [Fact]
    public void LoadSample_Live_ColumnsKindsAndInsights()
    {
        LensDataset ds = LensCatalog.LoadSample("live");
        Assert.Equal("live", ds.Id);
        Assert.Equal(["时间", "销售额", "客流量", "客单价", "促销标识"], ds.Columns);
        Assert.Equal(
            [ColumnKind.Date, ColumnKind.Decimal, ColumnKind.Integer, ColumnKind.Decimal, ColumnKind.Text],
            ds.Kinds);
        Assert.Equal(4320, ds.RowCount);
        Assert.Equal(5, ds.ColumnCount);
        Assert.Equal(0, ds.ParseWarnings);
        Assert.InRange(ds.Insights.Count, 1, 5);
        var tags = new HashSet<string>();
        for (int r = 0; r < ds.RowCount; r++) tags.Add(ds.GetRaw(r, 4));
        Assert.Equal(3, tags.Count);
        Assert.Contains("618大促", tags);
        Assert.Contains("周末", tags);
    }

    [Fact]
    public void SampleInfo_UnknownId_ThrowsFriendlyException()
    {
        var ex = Assert.Throws<CsvImportException>(() => LensCatalog.SampleInfo("nope"));
        Assert.Contains("未找到示例数据集", ex.Message);
        var ex2 = Assert.Throws<CsvImportException>(() => LensCatalog.LoadSample("nope"));
        Assert.Contains("未找到示例数据集", ex2.Message);
        Assert.Throws<CsvImportException>(() => LensCatalog.LoadSample(""));
    }

    [Fact]
    public void LoadSample_Orders_ColumnsKindsAndRows()
    {
        LensDataset ds = LensCatalog.LoadSample("orders");
        Assert.Equal("orders", ds.Id);
        Assert.Equal("电商订单 · 区域销售", ds.Name);
        Assert.Equal(
            ["订单号", "下单日期", "区域", "城市", "品类", "渠道", "数量", "单价", "销售额", "评分", "是否退货", "备注"],
            ds.Columns);
        Assert.Equal(
            [
                ColumnKind.Text, ColumnKind.Date, ColumnKind.Text, ColumnKind.Text, ColumnKind.Text, ColumnKind.Text,
                ColumnKind.Integer, ColumnKind.Decimal, ColumnKind.Decimal, ColumnKind.Decimal, ColumnKind.Boolean, ColumnKind.Text,
            ],
            ds.Kinds);
        Assert.Equal(620, ds.RowCount);
        Assert.Equal(12, ds.ColumnCount);
        Assert.Equal(12, ds.Profiles.Count);
        Assert.Equal(620, ds.Info.Rows);
        Assert.Equal(12, ds.Info.Columns);
        Assert.Equal(6, ds.DuplicateRowCount);
        Assert.Equal(0, ds.ParseWarnings);
        Assert.All(ds.Rows, r => Assert.Equal(12, r.Length));
    }

    [Fact]
    public void LoadSample_Orders_QualityAndInsights()
    {
        LensDataset ds = LensCatalog.LoadSample("orders");
        Assert.InRange(ds.QualityScore, 70, 92);
        Assert.Equal("良好", ds.QualityLabel);
        // 缺失（备注）与重复行（6 行）合并为一张质量卡 → 共 4 条洞察
        Assert.Equal(4, ds.Insights.Count);
        Assert.Equal(["missing", "trend", "concentration", "outliers"], ds.Insights.Select(i => i.Id).ToArray());
        Assert.DoesNotContain("duplicate", ds.Insights.Select(i => i.Id));

        Insight missing = ds.Insights[0];
        Assert.Equal("备注缺失 18%，另有 6 行重复", missing.Title);
        Assert.Equal(InsightTone.Warning, missing.Tone);
        Assert.Equal("shield", missing.Icon);
        Assert.Contains("备注", missing.Detail);
        Assert.Contains("18.1%", missing.Detail);
        Assert.Contains("6 行完全重复", missing.Detail);
        Assert.Contains("去重", missing.Detail);

        Insight trend = ds.Insights[1];
        Assert.Equal("3 月销售额较 2 月下降 25%", trend.Title);
        Assert.Equal(InsightTone.Warning, trend.Tone);
        Assert.Equal("trend-down", trend.Icon);

        Insight concentration = ds.Insights[2];
        Assert.Equal("华东贡献了 42% 的销售额", concentration.Title);
        Assert.Equal(InsightTone.Positive, concentration.Tone);
        Assert.Equal("pie", concentration.Icon);

        Insight outliers = ds.Insights[3];
        Assert.StartsWith("单价有 ", outliers.Title);
        Assert.EndsWith(" 个离群值", outliers.Title);
        Assert.Equal("alert", outliers.Icon);
        Assert.Contains("最高为", outliers.Detail);
        Assert.Contains("倍", outliers.Detail);
    }

    [Fact]
    public void LoadSample_Orders_DataDesignNumbers()
    {
        LensDataset ds = LensCatalog.LoadSample("orders");
        int regionIdx = ds.ColumnIndex("区域");
        int salesIdx = ds.ColumnIndex("销售额");
        int priceIdx = ds.ColumnIndex("单价");
        int noteIdx = ds.ColumnIndex("备注");
        int returnedIdx = ds.ColumnIndex("是否退货");

        double totalSales = 0, eastSales = 0;
        int returnedYes = 0;
        for (int r = 0; r < ds.RowCount; r++)
        {
            string raw = ds.GetRaw(r, salesIdx);
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) continue;
            totalSales += v;
            if (ds.GetRaw(r, regionIdx) == "华东") eastSales += v;
            if (ds.GetRaw(r, returnedIdx) == "是") returnedYes++;
        }
        Assert.InRange(eastSales / totalSales, 0.35, 0.50);
        Assert.InRange(returnedYes / (double)ds.RowCount, 0.03, 0.14);

        ColumnProfile note = ds.Profiles[noteIdx];
        Assert.True(note.MissingRate >= 0.15, $"备注缺失率仅 {note.MissingRate}");
        Assert.Contains(note.Flags, f => f.StartsWith("缺失"));

        // 单价含 N/A 混合值；数量和评分也有混合值
        Assert.Equal(ColumnKind.Decimal, ds.Kinds[priceIdx]);
        Assert.Contains("混合类型", ds.Profiles[priceIdx].Flags);
        Assert.Contains("混合类型", ds.Profiles[ds.ColumnIndex("数量")].Flags);
        Assert.Contains("混合类型", ds.Profiles[ds.ColumnIndex("评分")].Flags);
        Assert.Contains(ds.Rows, r => r[priceIdx] == "N/A");
        Assert.Contains(ds.Rows, r => r[ds.ColumnIndex("评分")] == "—");

        // 销售额 ≈ 数量 × 单价（除混合值行外）
        int qtyIdx = ds.ColumnIndex("数量");
        int checkedRows = 0;
        for (int r = 0; r < ds.RowCount; r++)
        {
            if (!int.TryParse(ds.GetRaw(r, qtyIdx), out int qty)) continue;
            if (!double.TryParse(ds.GetRaw(r, priceIdx), NumberStyles.Float, CultureInfo.InvariantCulture, out double price)) continue;
            double sales = double.Parse(ds.GetRaw(r, salesIdx), CultureInfo.InvariantCulture);
            Assert.Equal(Math.Round(qty * price, 2), sales, 2);
            checkedRows++;
        }
        Assert.True(checkedRows > 600);
    }

    [Fact]
    public void LoadSample_Saas_ColumnsKindsAndInsights()
    {
        LensDataset ds = LensCatalog.LoadSample("saas");
        Assert.Equal("saas", ds.Id);
        Assert.Equal(["月份", "套餐", "地区", "新增客户", "流失客户", "MRR", "工单数", "首响分钟", "NPS"], ds.Columns);
        Assert.Equal(
            [
                ColumnKind.Date, ColumnKind.Text, ColumnKind.Text, ColumnKind.Integer, ColumnKind.Integer,
                ColumnKind.Integer, ColumnKind.Integer, ColumnKind.Decimal, ColumnKind.Integer,
            ],
            ds.Kinds);
        Assert.Equal(72, ds.RowCount);
        Assert.Equal(9, ds.ColumnCount);
        Assert.Equal(0, ds.ParseWarnings);
        Assert.InRange(ds.QualityScore, 80, 95);

        Assert.Equal(5, ds.Insights.Count);
        Assert.Equal(["missing", "trend", "concentration", "outliers", "correlation"], ds.Insights.Select(i => i.Id).ToArray());
        Assert.Contains("NPS", ds.Insights[0].Detail);
        Assert.Equal("4 月 MRR 较 3 月下降 14%", ds.Insights[1].Title);
        Assert.Equal("trend-down", ds.Insights[1].Icon);
        Assert.Equal("旗舰版贡献了 51% 的MRR", ds.Insights[2].Title);
        Assert.StartsWith("工单数有 ", ds.Insights[3].Title);
        Assert.Contains("工单数 与 首响分钟 高度相关", ds.Insights[4].Title);
        Assert.Matches(@"r=0\.\d\d\)", ds.Insights[4].Title);
        Assert.Equal("sparkle", ds.Insights[4].Icon);

        // NPS 缺失约 12%
        ColumnProfile nps = ds.Profiles[ds.ColumnIndex("NPS")];
        Assert.Contains("缺失", string.Join(",", nps.Flags));
        Assert.True(nps.MissingCount >= 8 && nps.MissingCount <= 11, $"NPS 缺失行数 {nps.MissingCount}");
    }

    [Fact]
    public void LoadSample_Saas_MrrDropsInApril_AndCorrelationIsStrong()
    {
        LensDataset ds = LensCatalog.LoadSample("saas");
        var byMonth = new Dictionary<string, double>();
        int mIdx = ds.ColumnIndex("月份");
        int mrrIdx = ds.ColumnIndex("MRR");
        for (int r = 0; r < ds.RowCount; r++)
        {
            string month = ds.GetRaw(r, mIdx);
            double mrr = double.Parse(ds.GetRaw(r, mrrIdx), CultureInfo.InvariantCulture);
            byMonth[month] = byMonth.GetValueOrDefault(month) + mrr;
        }
        Assert.Equal(6, byMonth.Count);
        Assert.True(byMonth["2025-04"] < byMonth["2025-03"] * 0.92, "4 月 MRR 应明显回落");
        Assert.True(byMonth["2025-06"] > byMonth["2025-04"] * 1.1, "5-6 月应恢复增长");

        // 旗舰版占 MRR 主导
        int pkgIdx = ds.ColumnIndex("套餐");
        double flagship = 0, total = 0;
        for (int r = 0; r < ds.RowCount; r++)
        {
            double mrr = double.Parse(ds.GetRaw(r, mrrIdx), CultureInfo.InvariantCulture);
            total += mrr;
            if (ds.GetRaw(r, pkgIdx) == "旗舰版") flagship += mrr;
        }
        Assert.InRange(flagship / total, 0.45, 0.65);

        // 工单数 与 首响分钟 强正相关（跳过 N/A 混合值）
        int ticketIdx = ds.ColumnIndex("工单数");
        int respIdx = ds.ColumnIndex("首响分钟");
        var xs = new List<double>();
        var ys = new List<double>();
        for (int r = 0; r < ds.RowCount; r++)
        {
            if (double.TryParse(ds.GetRaw(r, respIdx), NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
            {
                xs.Add(double.Parse(ds.GetRaw(r, ticketIdx), CultureInfo.InvariantCulture));
                ys.Add(y);
            }
        }
        double rValue = Pearson(xs, ys);
        Assert.True(rValue >= 0.85, $"r={rValue}");
    }

    [Fact]
    public void LoadSample_Weather_ColumnsKindsAndInsights()
    {
        LensDataset ds = LensCatalog.LoadSample("weather");
        Assert.Equal("weather", ds.Id);
        Assert.Equal(["日期", "城市", "最低温", "最高温", "天气", "降水量mm", "空气质量", "湿度"], ds.Columns);
        Assert.Equal(
            [
                ColumnKind.Date, ColumnKind.Text, ColumnKind.Integer, ColumnKind.Integer,
                ColumnKind.Text, ColumnKind.Decimal, ColumnKind.Text, ColumnKind.Integer,
            ],
            ds.Kinds);
        Assert.Equal(905, ds.RowCount);
        Assert.Equal(8, ds.ColumnCount);
        Assert.Equal(3, ds.ParseWarnings); // 3 行带多余的行尾逗号，被截断修复
        Assert.InRange(ds.QualityScore, 88, 92);
        Assert.InRange(ds.Insights.Count, 3, 5);
        Assert.Equal("missing", ds.Insights[0].Id);
        Assert.Contains("空气质量", ds.Insights[0].Detail);

        string[] ids = ds.Insights.Select(i => i.Id).ToArray();
        Assert.Contains("trend", ids);
        Assert.Contains("outliers", ids);
        Assert.Contains("correlation", ids);

        Insight trend = ds.Insights.First(i => i.Id == "trend");
        Assert.Contains("最高温", trend.Title);
        Assert.Equal("trend-up", trend.Icon);

        Insight outliers = ds.Insights.First(i => i.Id == "outliers");
        Assert.StartsWith("降水量mm有 ", outliers.Title);
        Assert.EndsWith(" 个离群值", outliers.Title);
        Assert.Equal("alert", outliers.Icon);
        Assert.Contains("最高为", outliers.Detail);

        Insight correlation = ds.Insights.First(i => i.Id == "correlation");
        Assert.Contains("最高温", correlation.Title);
        Assert.Contains("最低温", correlation.Title);
        Assert.Contains("高度相关", correlation.Title);
        Assert.Equal("sparkle", correlation.Icon);
    }

    [Fact]
    public void LoadSample_Weather_SeasonalTemperatures_RainAndMissingAirQuality()
    {
        LensDataset ds = LensCatalog.LoadSample("weather");
        int dateIdx = ds.ColumnIndex("日期");
        int cityIdx = ds.ColumnIndex("城市");
        int lowIdx = ds.ColumnIndex("最低温");
        int highIdx = ds.ColumnIndex("最高温");
        int rainIdx = ds.ColumnIndex("降水量mm");
        int aqIdx = ds.ColumnIndex("空气质量");

        var cities = new HashSet<string>();
        var cityHigh = new Dictionary<string, List<double>>();
        var janHigh = new List<double>();
        var junHigh = new List<double>();
        double maxRain = 0;
        int missingAq = 0;

        for (int r = 0; r < ds.RowCount; r++)
        {
            string city = ds.GetRaw(r, cityIdx);
            cities.Add(city);
            double high = double.Parse(ds.GetRaw(r, highIdx), CultureInfo.InvariantCulture);
            if (!cityHigh.TryGetValue(city, out var list)) cityHigh[city] = list = [];
            list.Add(high);
            string date = ds.GetRaw(r, dateIdx);
            if (date.StartsWith("2025-06")) junHigh.Add(high);
            if (date.StartsWith("2025-01")) janHigh.Add(high);
            if (double.TryParse(ds.GetRaw(r, rainIdx), NumberStyles.Float, CultureInfo.InvariantCulture, out double rainValue))
            {
                if (rainValue > maxRain) maxRain = rainValue;
            }
            if (string.IsNullOrWhiteSpace(ds.GetRaw(r, aqIdx))) missingAq++;
        }

        Assert.Equal(5, cities.Count);
        Assert.Equal(5 * 181, ds.RowCount);
        Assert.All(cityHigh.Values, l => Assert.Equal(181, l.Count));
        Assert.True(junHigh.Average() > janHigh.Average() + 10, "6 月应明显比 1 月热");
        Assert.True(cityHigh["广州"].Average() > cityHigh["哈尔滨"].Average() + 10, "广州应明显比哈尔滨热");
        Assert.True(maxRain >= 40 && maxRain <= 95, $"maxRain={maxRain}");
        Assert.InRange(missingAq / (double)ds.RowCount, 0.05, 0.10);

        // 最低温恒低于最高温
        for (int r = 0; r < ds.RowCount; r++)
        {
            double low = double.Parse(ds.GetRaw(r, lowIdx), CultureInfo.InvariantCulture);
            double high = double.Parse(ds.GetRaw(r, highIdx), CultureInfo.InvariantCulture);
            Assert.True(low < high, $"row {r}: low={low} high={high}");
        }

        ColumnProfile rain = ds.Profiles[rainIdx];
        Assert.True(rain.NumericMax > 40);
        Assert.True(rain.NumericMedian < 5);
    }

    [Fact]
    public void LoadSample_ReturnsNewInstanceEachTime_AndIsDeterministic()
    {
        LensDataset a = LensCatalog.LoadSample("orders");
        LensDataset b = LensCatalog.LoadSample("orders");
        Assert.NotSame(a, b);
        Assert.NotSame(a.Rows, b.Rows);
        Assert.NotSame(a.Insights, b.Insights);
        Assert.NotSame(a.Profiles, b.Profiles);
        Assert.Equal(a.QualityScore, b.QualityScore);
        Assert.Equal(a.Insights.Select(i => (i.Id, i.Title, i.Detail, i.Tone, i.Icon)), b.Insights.Select(i => (i.Id, i.Title, i.Detail, i.Tone, i.Icon)));

        // 修改第一个实例的行数据，不应影响第二个实例
        a.Rows[0][0] = "被修改";
        Assert.NotEqual("被修改", b.Rows[0][0]);
        LensDataset c = LensCatalog.LoadSample("orders");
        Assert.NotEqual("被修改", c.Rows[0][0]);
    }

    [Fact]
    public void AllSamples_ProfilesHistogramsAndApproxBytes_AreWellFormed()
    {
        foreach (DatasetInfo info in LensCatalog.Samples)
        {
            LensDataset ds = LensCatalog.LoadSample(info.Id);
            Assert.Equal(info.Rows, ds.RowCount);
            Assert.Equal(info.Columns, ds.ColumnCount);
            Assert.Equal(ds.ColumnCount, ds.Profiles.Count);
            Assert.Equal(ds.ColumnCount, ds.Kinds.Count);
            Assert.True(ds.ApproxBytes > 0);
            Assert.InRange(ds.QualityScore, 0, 100);
            Assert.InRange(ds.Insights.Count, 1, 5);
            for (int c = 0; c < ds.ColumnCount; c++)
            {
                ColumnProfile p = ds.Profiles[c];
                Assert.Equal(c, p.Index);
                Assert.Equal(ds.Columns[c], p.Name);
                Assert.Equal(ds.Kinds[c], p.Kind);
                Assert.Equal(12, p.Histogram.Count);
                Assert.All(p.Histogram, h => Assert.InRange(h, 0.0, 1.0));
                Assert.True(p.TopValues.Count <= 6);
                Assert.InRange(p.MissingRate, 0.0, 1.0);
            }
        }
    }

    [Fact]
    public void Samples_EarlyInsightIdsAreUniqueAndIconsValid()
    {
        var allowed = new HashSet<string> { "pie", "trend-up", "trend-down", "alert", "sparkle", "shield", "layers" };
        foreach (DatasetInfo info in LensCatalog.Samples)
        {
            LensDataset ds = LensCatalog.LoadSample(info.Id);
            var ids = ds.Insights.Select(i => i.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.InRange(ids.Count, 3, 5);
            foreach (Insight i in ds.Insights)
            {
                Assert.Contains(i.Icon, allowed);
                Assert.False(string.IsNullOrWhiteSpace(i.Title));
                Assert.False(string.IsNullOrWhiteSpace(i.Detail));
            }
        }
    }

    [Fact]
    public void Samples_LoadAndParsePerformance_IsReasonable()
    {
        // 20k 行 × 15 列：解析 + 画像 + 洞察应在宽松预算内完成（宽松阈值避免 CI 抖动）
        var sb = new System.Text.StringBuilder();
        string[] cols = ["编号", "日期", "区域", "城市", "品类", "渠道", "数量", "单价", "销售额", "评分", "是否退货", "备注", "折扣", "权重", "等级"];
        sb.Append(string.Join(",", cols)).Append('\n');
        for (int i = 0; i < 20000; i++)
        {
            sb.Append("SO").Append(i).Append(",2025-0").Append(i % 6 + 1).Append("-15,华东,上海,数码,线上,")
              .Append(i % 5 + 1).Append(',').Append(100 + i % 50).Append(',').Append((i % 5 + 1) * (100 + i % 50))
              .Append(",4.5,否,备注").Append(i % 7).Append(",0.9,1,A\n");
        }
        string csv = sb.ToString();
        var sw = Stopwatch.StartNew();
        LensDataset ds = LensCsv.Parse(csv, "性能", "测试");
        sw.Stop();
        Assert.Equal(20000, ds.RowCount);
        Assert.Equal(15, ds.ColumnCount);
        Assert.True(sw.ElapsedMilliseconds < 8000, $"20k×15 解析耗时 {sw.ElapsedMilliseconds}ms");

        var sw2 = Stopwatch.StartNew();
        foreach (DatasetInfo info in LensCatalog.Samples) LensCatalog.LoadSample(info.Id);
        sw2.Stop();
        Assert.True(sw2.ElapsedMilliseconds < 6000, $"四个示例加载耗时 {sw2.ElapsedMilliseconds}ms");
    }

    private static double Pearson(List<double> xs, List<double> ys)
    {
        int n = xs.Count;
        double sx = xs.Sum(), sy = ys.Sum();
        double sxx = xs.Sum(x => x * x), syy = ys.Sum(y => y * y);
        double sxy = 0;
        for (int i = 0; i < n; i++) sxy += xs[i] * ys[i];
        return (n * sxy - sx * sy) / Math.Sqrt((n * sxx - sx * sx) * (n * syy - sy * sy));
    }
}
