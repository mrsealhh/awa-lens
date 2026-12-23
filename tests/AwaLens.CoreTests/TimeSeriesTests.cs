using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class TimeSeriesMathTests
{
    [Fact]
    public void Normalize_Raw_KeepsValuesAndMapsNullToNaN()
    {
        double[] res = TimeSeriesMath.Normalize([1d, null, 3d, -2d], SeriesNormalize.Raw);
        Assert.Equal(4, res.Length);
        Assert.Equal(1d, res[0]);
        Assert.True(double.IsNaN(res[1]));
        Assert.Equal(3d, res[2]);
        Assert.Equal(-2d, res[3]);
    }

    [Fact]
    public void Normalize_MinMax_ScalesToZeroHundred()
    {
        double[] res = TimeSeriesMath.Normalize([10d, null, 20d, 30d], SeriesNormalize.MinMax);
        Assert.Equal(0d, res[0], 10);
        Assert.True(double.IsNaN(res[1]));
        Assert.Equal(50d, res[2], 10);
        Assert.Equal(100d, res[3], 10);
    }

    [Fact]
    public void Normalize_MinMax_ConstantReturns50()
    {
        double[] res = TimeSeriesMath.Normalize([5d, null, 5d, 5d], SeriesNormalize.MinMax);
        Assert.Equal(50d, res[0], 10);
        Assert.True(double.IsNaN(res[1]));
        Assert.Equal(50d, res[2], 10);
        Assert.Equal(50d, res[3], 10);
    }

    [Fact]
    public void Normalize_ZScore_UsesPopulationStd_AndMapsMissingToNaN()
    {
        double[] res = TimeSeriesMath.Normalize([1d, 2d, 3d, null], SeriesNormalize.ZScore);
        double expected = Math.Sqrt(1.5);
        Assert.Equal(-expected, res[0], 10);
        Assert.Equal(0d, res[1], 10);
        Assert.Equal(expected, res[2], 10);
        Assert.True(double.IsNaN(res[3]));
        Assert.Equal(0d, res[0] + res[1] + res[2], 10);
    }

    [Fact]
    public void Normalize_ZScore_ConstantReturnsZero()
    {
        double[] res = TimeSeriesMath.Normalize([7d, 7d, null], SeriesNormalize.ZScore);
        Assert.Equal(0d, res[0], 10);
        Assert.Equal(0d, res[1], 10);
        Assert.True(double.IsNaN(res[2]));
    }

    [Theory]
    [InlineData(SeriesNormalize.Raw)]
    [InlineData(SeriesNormalize.MinMax)]
    [InlineData(SeriesNormalize.ZScore)]
    public void Normalize_EmptyOrAllNull_ReturnsAllNaN(SeriesNormalize mode)
    {
        Assert.Empty(TimeSeriesMath.Normalize([], mode));
        double[] res = TimeSeriesMath.Normalize([null, null], mode);
        Assert.Equal(2, res.Length);
        Assert.All(res, v => Assert.True(double.IsNaN(v)));
    }

    [Fact]
    public void Pearson_PerfectPositiveAndNegative()
    {
        double? pos = TimeSeriesMath.Pearson([1d, 2d, 3d, 4d], [2d, 4d, 6d, 8d], out int samples);
        Assert.Equal(1d, pos!.Value, 10);
        Assert.Equal(4, samples);

        double? neg = TimeSeriesMath.Pearson([1d, 2d, 3d, 4d], [8d, 6d, 4d, 2d], out int samples2);
        Assert.Equal(-1d, neg!.Value, 10);
        Assert.Equal(4, samples2);
    }

    [Fact]
    public void Pearson_WeakPositive_BetweenZeroAndOne()
    {
        double? r = TimeSeriesMath.Pearson([1d, 2d, 3d, 4d, 5d], [1d, 3d, 2d, 5d, 4d], out int samples);
        Assert.Equal(0.8, r!.Value, 10);
        Assert.Equal(5, samples);
    }

    [Fact]
    public void Pearson_UsesOnlyPairedNonNullSamples()
    {
        double? r = TimeSeriesMath.Pearson(
            [1d, null, 3d, 4d, null, 6d],
            [2d, 100d, 6d, 8d, 999d, 12d],
            out int samples);
        Assert.Equal(1d, r!.Value, 10);
        Assert.Equal(4, samples);
    }

    [Fact]
    public void Pearson_InsufficientSamples_AndNullLists_ReturnNull()
    {
        Assert.Null(TimeSeriesMath.Pearson([1d, null, 3d], [2d, 4d, null], out int s1));
        Assert.Equal(1, s1);
        Assert.Null(TimeSeriesMath.Pearson(null!, [1d, 2d, 3d], out int s2));
        Assert.Equal(0, s2);
        Assert.Null(TimeSeriesMath.Pearson([1d], null!, out int s3));
        Assert.Equal(0, s3);
    }

    [Fact]
    public void Pearson_ZeroVariance_ReturnsNull()
    {
        Assert.Null(TimeSeriesMath.Pearson([5d, 5d, 5d, 5d], [1d, 2d, 3d, 4d], out int samples));
        Assert.Equal(4, samples);
        Assert.Null(TimeSeriesMath.Pearson([5d, 5d, 5d], [7d, 7d, 7d], out _));
    }

    [Fact]
    public void Overlap_IdenticalAndScaledShapes_ReturnOne()
    {
        Assert.Equal(1d, TimeSeriesMath.Overlap([1d, 2d, 3d, 4d], [1d, 2d, 3d, 4d], out int s1), 10);
        Assert.Equal(4, s1);
        Assert.Equal(1d, TimeSeriesMath.Overlap([1d, 2d, 3d], [100d, 200d, 300d], out int s2), 10);
        Assert.Equal(3, s2);
    }

    [Fact]
    public void Overlap_OppositeShapes_IsOneThird()
    {
        double overlap = TimeSeriesMath.Overlap([1d, 2d, 3d, 4d], [4d, 3d, 2d, 1d], out int samples);
        Assert.Equal(4, samples);
        Assert.Equal(1d / 3d, overlap, 10);
    }

    [Fact]
    public void Overlap_ConstantCases()
    {
        Assert.Equal(1d, TimeSeriesMath.Overlap([5d, 5d, 5d], [9d, 9d, 9d], out int s1), 10);
        Assert.Equal(3, s1);
        Assert.Equal(0d, TimeSeriesMath.Overlap([5d, 5d, 5d], [1d, 2d, 3d], out int s2), 10);
        Assert.Equal(3, s2);
        Assert.Equal(0d, TimeSeriesMath.Overlap([1d, 2d, 3d], [9d, 9d, 9d], out _), 10);
    }

    [Fact]
    public void Overlap_InsufficientAndNullInputs_ReturnZero()
    {
        Assert.Equal(0d, TimeSeriesMath.Overlap([1d], [2d], out int s1));
        Assert.Equal(1, s1);
        Assert.Equal(0d, TimeSeriesMath.Overlap(null!, [1d, 2d], out int s2));
        Assert.Equal(0, s2);
        Assert.Equal(0d, TimeSeriesMath.Overlap([1d, null, 2d], [1d, 3d, null], out int s3));
        Assert.Equal(1, s3);
    }

    [Fact]
    public void Compare_PairsIthJInOrder_PreservesLabelsAndCounts()
    {
        var lines = new (string Label, IReadOnlyList<double?> Values)[]
        {
            ("A", [1d, 2d, 3d]),
            ("B", [2d, 4d, 6d]),
            ("C", [3d, 2d, 1d]),
        };
        IReadOnlyList<SimilarityEntry> entries = TimeSeriesMath.Compare(lines);
        Assert.Equal(3, entries.Count);
        Assert.Equal(("A", "B"), (entries[0].LabelA, entries[0].LabelB));
        Assert.Equal(("A", "C"), (entries[1].LabelA, entries[1].LabelB));
        Assert.Equal(("B", "C"), (entries[2].LabelA, entries[2].LabelB));
        Assert.Equal(1d, entries[0].Correlation!.Value, 10);
        Assert.Equal(1d, entries[0].Overlap, 10);
        Assert.Equal(3, entries[0].SampleCount);
        Assert.Equal(-1d, entries[1].Correlation!.Value, 10);
        Assert.Equal(1d / 3d, entries[1].Overlap, 10);
        Assert.Equal(-1d, entries[2].Correlation!.Value, 10);
        Assert.Equal(1d / 3d, entries[2].Overlap, 10);
    }

    [Fact]
    public void Compare_LessThanTwoLines_ReturnsEmpty()
    {
        Assert.Empty(TimeSeriesMath.Compare([]));
        Assert.Empty(TimeSeriesMath.Compare([("only", [1d, 2d, 3d])]));
        Assert.Empty(TimeSeriesMath.Compare(null!));
    }

    [Fact]
    public void Compare_DifferentLengths_UsesMinPrefix()
    {
        var entries = TimeSeriesMath.Compare(
        [
            ("Long", [1d, 2d, 3d, 4d]),
            ("Short", [2d, 4d]),
        ]);
        Assert.Single(entries);
        Assert.Null(entries[0].Correlation);
        Assert.Equal(1d, entries[0].Overlap, 10);
        Assert.Equal(2, entries[0].SampleCount);
    }
}

public class TimeSeriesParsingExtensionTests
{
    private static LensDataset Parse(string csv) => LensCsv.Parse(csv, "测试", "测试");

    private static TimeSeriesSource BuildSource(LensDataset ds, string timeColumn, params string[] valueColumns)
    {
        Assert.True(TimeSeriesSource.TryBuild(ds, timeColumn, valueColumns, null, out TimeSeriesSource? source, out string? error), error);
        return source!;
    }

    [Fact]
    public void DateFormats_MinuteSecondAndCommonVariants_AllParseToExpectedTime()
    {
        (string Text, DateTime Expected)[] cases =
        [
            ("2025-06-18 12:34", new DateTime(2025, 6, 18, 12, 34, 0)),
            ("2025-06-18 12:34:56", new DateTime(2025, 6, 18, 12, 34, 56)),
            ("2025-06-18 12:34:56.789", new DateTime(2025, 6, 18, 12, 34, 56, 789)),
            ("2025-06-18T12:34", new DateTime(2025, 6, 18, 12, 34, 0)),
            ("2025-06-18T12:34:56", new DateTime(2025, 6, 18, 12, 34, 56)),
            ("2025-06-18T12:34:56.789", new DateTime(2025, 6, 18, 12, 34, 56, 789)),
            ("2025-06-18T12:34:56.789Z", new DateTime(2025, 6, 18, 12, 34, 56, 789)),
            ("2025-6-8", new DateTime(2025, 6, 8)),
            ("2025-6-8 9:05", new DateTime(2025, 6, 8, 9, 5, 0)),
            ("2025-6-8 9:05:06", new DateTime(2025, 6, 8, 9, 5, 6)),
            ("2025/6/8 12:34", new DateTime(2025, 6, 8, 12, 34, 0)),
            ("2025/6/8 12:34:56", new DateTime(2025, 6, 8, 12, 34, 56)),
            ("2025年6月8日 9:05", new DateTime(2025, 6, 8, 9, 5, 0)),
            ("2025年6月8日 12:34", new DateTime(2025, 6, 8, 12, 34, 0)),
            ("2025年6月8日 12:34:56", new DateTime(2025, 6, 8, 12, 34, 56)),
            ("2025-01", new DateTime(2025, 1, 1)),
        ];
        foreach (var (text, expected) in cases)
        {
            LensDataset ds = Parse("时间,值\n" + text + ",1\n");
            Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
            TimeSeriesSource source = BuildSource(ds, "时间", "值");
            Assert.Equal(expected, source.MinTime);
            Assert.Equal(expected, source.MaxTime);
        }
    }

    [Fact]
    public void DateFormats_DateOnlyAndMonthOnly_InferAsDateAndKeepMidnight()
    {
        LensDataset ds = Parse("日期,值\n2025-01-01,1\n2025-02-01,2\n2025-03-01,3\n");
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
        TimeSeriesSource source = BuildSource(ds, "日期", "值");
        Assert.False(source.HasSubDayTimes);
        Assert.False(source.HasSubHourTimes);
        Assert.Equal(new DateTime(2025, 1, 1), source.MinTime);

        LensDataset months = Parse("月份,值\n2025-01,1\n2025-02,2\n2025-03,3\n");
        Assert.Equal(ColumnKind.Date, months.Kinds[0]);
    }

    [Fact]
    public void DateFormats_InvalidDateLikeStrings_AreNotInferredAsDate()
    {
        foreach (string bad in new[] { "20250618", "2025-6", "2025-06-18 12:99", "12:34", "abc" })
        {
            LensDataset ds = Parse($"时间,值\n{bad},1\n{bad},2\n{bad},3\n");
            Assert.NotEqual(ColumnKind.Date, ds.Kinds[0]);
        }
    }

    [Fact]
    public void NumberParsing_CurrencySpacesCommasAndSigns_AreAccepted()
    {
        (string Raw, double Expected)[] cases =
        [
            ("1,234.56", 1234.56),
            (" 1,234.56 ", 1234.56),
            ("¥ 1,234.56", 1234.56),
            ("￥88.5", 88.5),
            ("$99", 99),
            ("¥ -12.5", -12.5),
            ("-¥12.5", -12.5),
            ("￥-12.5", -12.5),
            ("¥0", 0),
        ];
        foreach (var (raw, expected) in cases)
        {
            string escaped = raw.Replace("\"", "\"\"");
            LensDataset ds = Parse($"时间,值\n2025-06-01,\"{escaped}\"\n2025-06-02,\"{escaped}\"\n");
            Assert.True(ds.Kinds[1] == ColumnKind.Decimal || ds.Kinds[1] == ColumnKind.Integer, $"raw={raw} kind={ds.Kinds[1]}");
            TimeSeriesSource source = BuildSource(ds, "时间", "值");
            TimeSeriesResult res = source.Query(new DateTime(2025, 6, 1), new DateTime(2025, 6, 2), new TimeSeriesConfig("时间", ["值"], TimeGrain.Day));
            Assert.Equal(expected, res.Lines[0].Values[0]!.Value, 10);
            Assert.Equal(expected, res.Lines[0].Values[1]!.Value, 10);
        }
    }

    [Fact]
    public void NumberParsing_InvalidTextNaNInfinityAndPercent_AreRejected()
    {
        foreach (string bad in new[] { "NaN", "Infinity", "-Infinity", "50%", "abc", "¥", "" })
        {
            string field = bad.Length == 0 ? "" : $"\"{bad}\"";
            LensDataset ds = Parse($"时间,值\n2025-06-01,{field}\n2025-06-02,{field}\n");
            Assert.True(ds.Kinds[1] == ColumnKind.Text, $"raw={bad} kind={ds.Kinds[1]}");
        }
    }
}

public class TimeSeriesSourceTests
{
    private static LensDataset Parse(string csv) => LensCsv.Parse(csv, "测试", "测试");

    private static LensDataset ManualDataset(string[] columns, ColumnKind[] kinds, params string[][] rows)
        => new() { Columns = columns, Kinds = kinds, Rows = rows };

    [Fact]
    public void TryBuild_InvalidTimeColumn_ReturnsFriendlyError()
    {
        LensDataset ds = Parse("日期,值\n2025-06-01,1\n2025-06-02,2\n");
        Assert.False(TimeSeriesSource.TryBuild(ds, "不存在", ["值"], null, out TimeSeriesSource? src, out string? err));
        Assert.Null(src);
        Assert.Contains("时间列不存在或不是日期类型", err);
        Assert.False(TimeSeriesSource.TryBuild(ds, "值", ["值"], null, out _, out string? err2));
        Assert.Contains("时间列不存在或不是日期类型", err2);
        Assert.False(TimeSeriesSource.TryBuild(null!, "日期", ["值"], null, out _, out string? err3));
        Assert.Contains("时间列不存在或不是日期类型", err3);
    }

    [Fact]
    public void TryBuild_EmptyOrUnknownValueColumns_ReturnsNoColumnError()
    {
        LensDataset ds = Parse("日期,值\n2025-06-01,1\n2025-06-02,2\n");
        Assert.False(TimeSeriesSource.TryBuild(ds, "日期", [], null, out TimeSeriesSource? src, out string? err));
        Assert.Null(src);
        Assert.Equal("未选择数值列", err);
        Assert.False(TimeSeriesSource.TryBuild(ds, "日期", ["不存在"], null, out _, out string? err2));
        Assert.Equal("未选择数值列", err2);
        Assert.False(TimeSeriesSource.TryBuild(ds, "日期", ["", "不存在"], null, out _, out string? err3));
        Assert.Equal("未选择数值列", err3);
    }

    [Fact]
    public void TryBuild_NoParseableTimeRows_ReturnsNoTimeError()
    {
        LensDataset ds = ManualDataset(
            ["日期", "值"],
            [ColumnKind.Date, ColumnKind.Decimal],
            ["bad", "1"],
            ["", "2"]);
        Assert.False(TimeSeriesSource.TryBuild(ds, "日期", ["值"], null, out TimeSeriesSource? src, out string? err));
        Assert.Null(src);
        Assert.Equal("没有可解析的时间数据", err);
    }

    [Fact]
    public void TryBuild_DedupesValueColumnsAndDropsUnknown()
    {
        LensDataset ds = Parse("日期,销售额,客流量\n2025-06-01,10,2\n2025-06-02,20,3\n");
        Assert.True(TimeSeriesSource.TryBuild(ds, "日期", ["销售额", "客流量", "销售额", "不存在"], null, out TimeSeriesSource? src, out string? err), err);
        Assert.Equal(["销售额", "客流量"], src!.ValueColumns);
        Assert.Equal("日期", src.TimeColumn);
    }

    [Fact]
    public void TryBuild_RespectsFilters()
    {
        LensDataset ds = Parse(
            "日期,区域,值\n" +
            "2025-06-01,华东,10\n" +
            "2025-06-02,华北,20\n" +
            "2025-06-03,华东,30\n" +
            "2025-06-04,华北,40\n");
        Assert.True(TimeSeriesSource.TryBuild(
            ds,
            "日期",
            ["值"],
            [new FilterCondition("区域", FilterOperator.Equals, "华东")],
            out TimeSeriesSource? src,
            out string? err), err);
        Assert.Equal(2, src!.FilteredRows);
        Assert.Equal(2, src.ValidRows);
        Assert.Equal(new DateTime(2025, 6, 1), src.MinTime);
        Assert.Equal(new DateTime(2025, 6, 3), src.MaxTime);
        TimeSeriesResult res = src.Query(new DateTime(2025, 6, 1), new DateTime(2025, 6, 4), new TimeSeriesConfig("日期", ["值"], TimeGrain.Day));
        Assert.Equal(10 + 30, res.Lines[0].Values.Sum(v => v ?? 0));
    }

    [Fact]
    public void TryBuild_SortsRowsSkipsInvalidTimesAndMissingNumbers()
    {
        LensDataset ds = Parse(
            "时间,值\n" +
            "2025-06-01 02:00,30\n" +
            "bad,5\n" +
            "2025-06-01 00:00,10\n" +
            "2025-06-01 01:00,\n" +
            "2025-06-01 03:00,N/A\n" +
            "2025-06-01 04:00,40\n" +
            "2025-06-01 05:00,50\n" +
            "2025-06-01 06:00,60\n" +
            "2025-06-01 07:00,70\n" +
            "bad,9\n");
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
        Assert.True(TimeSeriesSource.TryBuild(ds, "时间", ["值"], null, out TimeSeriesSource? src, out string? err), err);
        Assert.Equal(10, src!.FilteredRows);
        Assert.Equal(8, src.ValidRows);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), src.MinTime);
        Assert.Equal(new DateTime(2025, 6, 1, 7, 0, 0), src.MaxTime);
        Assert.Equal(60d, src.MinStepMinutes);
        Assert.True(src.HasSubDayTimes);
        Assert.False(src.HasSubHourTimes);

        TimeSeriesResult res = src.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 7, 0, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(8, res.Times.Count);
        Assert.Equal([10d, 0d, 30d, 0d, 40d, 50d, 60d, 70d], res.Lines[0].Values.Select(v => v ?? -1).ToArray());
    }

    [Fact]
    public void TryBuild_MinStepMinutes_HandlesDuplicatesSingleAndDifferentResolutions()
    {
        LensDataset dup = Parse("时间,值\n2025-06-01 00:00,1\n2025-06-01 00:00,2\n2025-06-01 00:01,3\n");
        Assert.True(TimeSeriesSource.TryBuild(dup, "时间", ["值"], null, out TimeSeriesSource? s1, out _));
        Assert.Equal(1d, s1!.MinStepMinutes, 10);

        LensDataset single = Parse("时间,值\n2025-06-01 00:00,1\n");
        Assert.True(TimeSeriesSource.TryBuild(single, "时间", ["值"], null, out TimeSeriesSource? s2, out _));
        Assert.Equal(0d, s2!.MinStepMinutes, 10);

        LensDataset hourly = Parse("时间,值\n2025-06-01 00:00,1\n2025-06-01 01:00,2\n");
        Assert.True(TimeSeriesSource.TryBuild(hourly, "时间", ["值"], null, out TimeSeriesSource? s3, out _));
        Assert.Equal(60d, s3!.MinStepMinutes, 10);

        LensDataset daily = Parse("日期,值\n2025-06-01,1\n2025-06-02,2\n");
        Assert.True(TimeSeriesSource.TryBuild(daily, "日期", ["值"], null, out TimeSeriesSource? s4, out _));
        Assert.Equal(1440d, s4!.MinStepMinutes, 10);
    }

    [Fact]
    public void TryBuild_SubDayAndSubHourFlags()
    {
        (string Csv, bool SubDay, bool SubHour)[] cases =
        [
            ("日期,值\n2025-06-01,1\n2025-06-02,2\n", false, false),
            ("时间,值\n2025-06-01 01:00,1\n2025-06-01 02:00,2\n", true, false),
            ("时间,值\n2025-06-01 01:30,1\n2025-06-01 02:30,2\n", true, true),
            ("时间,值\n2025-06-01 01:00:30,1\n2025-06-01 02:00:30,2\n", true, true),
        ];
        foreach (var (csv, subDay, subHour) in cases)
        {
            LensDataset ds = Parse(csv);
            Assert.True(TimeSeriesSource.TryBuild(ds, ds.Columns[0], ["值"], null, out TimeSeriesSource? src, out string? err), err);
            Assert.Equal(subDay, src!.HasSubDayTimes);
            Assert.Equal(subHour, src.HasSubHourTimes);
        }
    }
}

public class TimeSeriesQueryTests
{
    private static LensDataset Parse(string csv) => LensCsv.Parse(csv, "测试", "测试");

    private static TimeSeriesSource BuildSource(LensDataset ds, string timeColumn, params string[] valueColumns)
    {
        Assert.True(TimeSeriesSource.TryBuild(ds, timeColumn, valueColumns, null, out TimeSeriesSource? source, out string? error), error);
        return source!;
    }

    private static string BuildMinuteCsv(DateTime start, int count, Func<int, string> value)
    {
        var sb = new StringBuilder("时间,值\n");
        for (int i = 0; i < count; i++)
        {
            DateTime t = start.AddMinutes(i);
            sb.Append(t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(',').Append(value(i)).Append('\n');
        }
        return sb.ToString();
    }

    private const string DailyCsv =
        "日期,销售额,客流量\n" +
        "2025-06-01,100,10\n" +
        "2025-06-02,150,20\n" +
        "2025-06-03,200,30\n" +
        "2025-06-04,50,5\n" +
        "2025-06-05,300,40\n";

    [Fact]
    public void Query_AutoGrain_DailyData_SelectsDayWithSumsAndStats()
    {
        TimeSeriesSource source = BuildSource(Parse(DailyCsv), "日期", "销售额", "客流量");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 5),
            new TimeSeriesConfig("日期", ["销售额", "客流量"], TimeGrain.Auto, MeasureAggregate.Sum));

        Assert.Equal("日期", res.TimeColumn);
        Assert.Equal(TimeGrain.Auto, res.RequestedGrain);
        Assert.Equal(TimeGrain.Day, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["06-01", "06-02", "06-03", "06-04", "06-05"], res.Labels);
        Assert.Equal(
            [
                new DateTime(2025, 6, 1), new DateTime(2025, 6, 2), new DateTime(2025, 6, 3),
                new DateTime(2025, 6, 4), new DateTime(2025, 6, 5),
            ],
            res.Times);
        Assert.Equal(5, res.FilteredRows);
        Assert.Equal(5, res.ValidRows);
        Assert.Equal(new DateTime(2025, 6, 1), res.MinTime);
        Assert.Equal(new DateTime(2025, 6, 5), res.MaxTime);

        Assert.Equal(2, res.Lines.Count);
        TimeSeriesLine sales = res.Lines[0];
        Assert.Equal("销售额", sales.Column);
        Assert.Equal([100d, 150d, 200d, 50d, 300d], sales.Values.Select(v => v!.Value).ToArray());
        Assert.Equal(50d, sales.Min);
        Assert.Equal(300d, sales.Max);
        Assert.Equal(160d, sales.Average);
        Assert.Equal("客流量", res.Lines[1].Column);
        Assert.Equal(21d, res.Lines[1].Average);
    }

    [Fact]
    public void Query_AutoGrain_MonthlyData_SelectsMonth()
    {
        LensDataset ds = Parse("月份,MRR\n2025-01,100\n2025-02,120\n2025-03,90\n2025-04,150\n");
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
        TimeSeriesSource source = BuildSource(ds, "月份", "MRR");
        Assert.True(source.MinStepMinutes >= 20 * 1440, $"minStep={source.MinStepMinutes}");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 1, 1),
            new DateTime(2025, 4, 30),
            new TimeSeriesConfig("月份", ["MRR"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Month, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["2025-01", "2025-02", "2025-03", "2025-04"], res.Labels);
        Assert.Equal(
            [new DateTime(2025, 1, 1), new DateTime(2025, 2, 1), new DateTime(2025, 3, 1), new DateTime(2025, 4, 1)],
            res.Times);
        Assert.Equal([100d, 120d, 90d, 150d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_AutoGrain_HourlyData_SelectsHour()
    {
        LensDataset ds = Parse("时间,值\n2025-06-01 00:00,10\n2025-06-01 01:00,20\n2025-06-01 02:00,30\n2025-06-01 03:00,40\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 3, 0, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["00:00", "01:00", "02:00", "03:00"], res.Labels);
        Assert.Equal([10d, 20d, 30d, 40d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_AutoGrain_TwelveHourData_SelectsDay()
    {
        LensDataset ds = Parse("时间,值\n2025-06-01 00:00,10\n2025-06-01 12:00,20\n2025-06-02 00:00,30\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        Assert.Equal(720d, source.MinStepMinutes, 10);
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 2, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Day, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["06-01", "06-02"], res.Labels);
        Assert.Equal([30d, 30d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_AutoGrain_WeeklyData_SelectsWeekWithMondayFloor()
    {
        LensDataset ds = Parse("日期,值\n2025-01-05,10\n2025-01-12,20\n2025-01-19,30\n");
        TimeSeriesSource source = BuildSource(ds, "日期", "值");
        Assert.Equal(10080d, source.MinStepMinutes, 10);
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 1, 1),
            new DateTime(2025, 1, 31),
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Week, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["12-30", "01-06", "01-13"], res.Labels);
        Assert.Equal(
            [new DateTime(2024, 12, 30), new DateTime(2025, 1, 6), new DateTime(2025, 1, 13)],
            res.Times);
        Assert.Equal([10d, 20d, 30d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_AutoGrain_MinuteData_CoarsensWhenTooManyBuckets()
    {
        string csv = BuildMinuteCsv(new DateTime(2025, 6, 1, 0, 0, 0), 180, i => (i + 1).ToString(CultureInfo.InvariantCulture));
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 2, 59, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum, MaxBuckets: 4000, MaxAutoBuckets: 100));
        Assert.Equal(TimeGrain.Auto, res.RequestedGrain);
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.True(res.Coarsened);
        Assert.Equal(["00:00", "01:00", "02:00"], res.Labels);
        Assert.Equal(180, res.ValidRows);
        Assert.Equal([1830d, 5430d, 9030d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(16290d, res.Lines[0].Values.Sum(v => v!.Value));
    }

    [Fact]
    public void Query_ClampsMaxAutoBucketsToAtLeast100()
    {
        string csv = BuildMinuteCsv(new DateTime(2025, 6, 1, 0, 0, 0), 80, _ => "1");
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 1, 19, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum, MaxAutoBuckets: 10));
        Assert.Equal(TimeGrain.Minute, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(80, res.Times.Count);
        Assert.Equal("00:00", res.Labels[0]);
        Assert.Equal("01:19", res.Labels[79]);
    }

    [Fact]
    public void Query_ExplicitGrain_CoarsensOverMaxBucketsAndClampsMinimum50()
    {
        string csv = BuildMinuteCsv(new DateTime(2025, 6, 1, 0, 0, 0), 180, _ => "1");
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 2, 59, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 50));
        Assert.Equal(TimeGrain.Minute, res.RequestedGrain);
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.True(res.Coarsened);

        string csv40 = BuildMinuteCsv(new DateTime(2025, 6, 1, 0, 0, 0), 40, _ => "1");
        TimeSeriesSource source40 = BuildSource(Parse(csv40), "时间", "值");
        TimeSeriesResult res40 = source40.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 1, 0, 39, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 10));
        Assert.Equal(TimeGrain.Minute, res40.Grain);
        Assert.False(res40.Coarsened);
        Assert.Equal(40, res40.Times.Count);
    }

    [Fact]
    public void Query_ExplicitGrain_CoarsensMultipleSteps()
    {
        string csv = BuildMinuteCsv(new DateTime(2025, 6, 1, 0, 0, 0), 3 * 1440, _ => "1");
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 0, 0, 0),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 50));
        Assert.Equal(TimeGrain.Minute, res.RequestedGrain);
        Assert.Equal(TimeGrain.Day, res.Grain);
        Assert.True(res.Coarsened);
        Assert.Equal(3, res.Times.Count);
    }

    [Fact]
    public void Query_BucketFlooring_MinuteHourDayWeekMonth()
    {
        TimeSeriesSource source = BuildSource(Parse("时间,值\n2025-06-01 10:37:45,5\n"), "时间", "值");
        TimeSeriesResult minute = source.Query(
            new DateTime(2025, 6, 1, 10, 37, 45),
            new DateTime(2025, 6, 1, 10, 37, 45),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute));
        Assert.Equal(new DateTime(2025, 6, 1, 10, 37, 0), minute.Times[0]);
        Assert.Equal("10:37", minute.Labels[0]);

        TimeSeriesResult hour = source.Query(
            new DateTime(2025, 6, 1, 10, 37, 45),
            new DateTime(2025, 6, 1, 10, 37, 45),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour));
        Assert.Equal(new DateTime(2025, 6, 1, 10, 0, 0), hour.Times[0]);
        Assert.Equal("10:00", hour.Labels[0]);

        TimeSeriesResult day = source.Query(
            new DateTime(2025, 6, 1, 10, 37, 45),
            new DateTime(2025, 6, 1, 10, 37, 45),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Day));
        Assert.Equal(new DateTime(2025, 6, 1), day.Times[0]);
        Assert.Equal("06-01", day.Labels[0]);

        TimeSeriesResult month = source.Query(
            new DateTime(2025, 6, 1, 10, 37, 45),
            new DateTime(2025, 6, 1, 10, 37, 45),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Month));
        Assert.Equal(new DateTime(2025, 6, 1), month.Times[0]);
        Assert.Equal("2025-06", month.Labels[0]);

        TimeSeriesSource weekly = BuildSource(Parse("日期,值\n2025-01-05,1\n2025-01-20,2\n"), "日期", "值");
        TimeSeriesResult week = weekly.Query(
            new DateTime(2025, 1, 1),
            new DateTime(2025, 1, 31),
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Week));
        Assert.Equal(
            [new DateTime(2024, 12, 30), new DateTime(2025, 1, 6), new DateTime(2025, 1, 13), new DateTime(2025, 1, 20)],
            week.Times);
        Assert.Equal([1d, 0d, 0d, 2d], week.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_ContiguousEmptyBuckets_AndSumZero()
    {
        LensDataset ds = Parse("日期,值\n2025-06-01,10\n2025-06-03,20\n");
        TimeSeriesSource source = BuildSource(ds, "日期", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3),
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Day, MeasureAggregate.Sum));
        Assert.Equal(["06-01", "06-02", "06-03"], res.Labels);
        Assert.Equal([10d, 0d, 20d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(0d, res.Lines[0].Min);
        Assert.Equal(20d, res.Lines[0].Max);
        Assert.Equal(10d, res.Lines[0].Average);
    }

    private const string AggregateCsv =
        "时间,值A,值B\n" +
        "2025-06-01 08:00,10,4\n" +
        "2025-06-01 20:00,,6\n" +
        "2025-06-03 08:00,20,5\n" +
        "2025-06-03 20:00,30,\n";

    [Fact]
    public void Query_Aggregation_Sum_SkipsMissingAndEmptyBucketIsZero()
    {
        TimeSeriesSource source = BuildSource(Parse(AggregateCsv), "时间", "值A", "值B");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值A", "值B"], TimeGrain.Day, MeasureAggregate.Sum));
        Assert.Equal(["06-01", "06-02", "06-03"], res.Labels);
        Assert.Equal([10d, 0d, 50d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal([10d, 0d, 5d], res.Lines[1].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(20d, res.Lines[0].Average);
    }

    [Fact]
    public void Query_Aggregation_Average_NullForEmptyBuckets()
    {
        TimeSeriesSource source = BuildSource(Parse(AggregateCsv), "时间", "值A", "值B");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值A", "值B"], TimeGrain.Day, MeasureAggregate.Average));
        Assert.Equal([10d, null, 25d], res.Lines[0].Values.ToArray());
        Assert.Equal([5d, null, 5d], res.Lines[1].Values.ToArray());
        Assert.Equal(10d, res.Lines[0].Min);
        Assert.Equal(25d, res.Lines[0].Max);
        Assert.Equal(17.5d, res.Lines[0].Average);
    }

    [Fact]
    public void Query_Aggregation_Count_CountsRowsForEveryColumn()
    {
        TimeSeriesSource source = BuildSource(Parse(AggregateCsv), "时间", "值A", "值B");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值A", "值B"], TimeGrain.Day, MeasureAggregate.Count));
        Assert.Equal([2d, 0d, 2d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal([2d, 0d, 2d], res.Lines[1].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(0d, res.Lines[1].Min);
        Assert.Equal(2d, res.Lines[1].Max);
        Assert.Equal(4d / 3d, res.Lines[1].Average!.Value, 10);
    }

    [Fact]
    public void Query_Aggregation_MinAndMax_NullForEmptyBuckets()
    {
        TimeSeriesSource source = BuildSource(Parse(AggregateCsv), "时间", "值A", "值B");
        TimeSeriesResult minRes = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值A", "值B"], TimeGrain.Day, MeasureAggregate.Min));
        Assert.Equal([10d, null, 20d], minRes.Lines[0].Values.ToArray());
        Assert.Equal([4d, null, 5d], minRes.Lines[1].Values.ToArray());

        TimeSeriesResult maxRes = source.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 3, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值A", "值B"], TimeGrain.Day, MeasureAggregate.Max));
        Assert.Equal([10d, null, 30d], maxRes.Lines[0].Values.ToArray());
        Assert.Equal([6d, null, 5d], maxRes.Lines[1].Values.ToArray());
    }

    [Fact]
    public void Query_BucketWithAllValuesMissing_DependsOnAggregate()
    {
        LensDataset ds = Parse("时间,值\n2025-06-01 08:00,N/A\n2025-06-01 09:00,N/A\n2025-06-01 10:00,5\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        var windowStart = new DateTime(2025, 6, 1, 8, 0, 0);
        var windowEnd = new DateTime(2025, 6, 1, 10, 0, 0);

        TimeSeriesResult sum = source.Query(windowStart, windowEnd, new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal([0d, 0d, 5d], sum.Lines[0].Values.Select(v => v!.Value).ToArray());
        TimeSeriesResult avg = source.Query(windowStart, windowEnd, new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Average));
        Assert.Equal([null, null, 5d], avg.Lines[0].Values.ToArray());
        TimeSeriesResult count = source.Query(windowStart, windowEnd, new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Count));
        Assert.Equal([1d, 1d, 1d], count.Lines[0].Values.Select(v => v!.Value).ToArray());
        TimeSeriesResult min = source.Query(windowStart, windowEnd, new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Min));
        Assert.Equal([null, null, 5d], min.Lines[0].Values.ToArray());
        TimeSeriesResult max = source.Query(windowStart, windowEnd, new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Max));
        Assert.Equal([null, null, 5d], max.Lines[0].Values.ToArray());
    }

    [Fact]
    public void Query_WindowBoundaryIsInclusive()
    {
        LensDataset ds = Parse("时间,值\n2025-06-01 00:00,10\n2025-06-01 01:00,20\n2025-06-01 02:00,30\n2025-06-01 03:00,40\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 1, 1, 0, 0),
            new DateTime(2025, 6, 1, 2, 0, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(["01:00", "02:00"], res.Labels);
        Assert.Equal([20d, 30d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(4, res.FilteredRows);
        Assert.Equal(2, res.ValidRows);
        Assert.Equal(new DateTime(2025, 6, 1, 1, 0, 0), res.MinTime);
        Assert.Equal(new DateTime(2025, 6, 1, 2, 0, 0), res.MaxTime);

        TimeSeriesResult single = source.Query(
            new DateTime(2025, 6, 1, 1, 0, 0),
            new DateTime(2025, 6, 1, 1, 0, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Single(single.Times);
        Assert.Equal(20d, single.Lines[0].Values[0]);
        Assert.Equal(1, single.ValidRows);
    }

    [Fact]
    public void Query_ZeroRowWindow_ReturnsEmptyWithResolvedGrainAndDefaults()
    {
        TimeSeriesSource source = BuildSource(Parse(DailyCsv), "日期", "销售额", "客流量");
        TimeSeriesResult res = source.Query(
            new DateTime(2020, 1, 1),
            new DateTime(2020, 12, 31),
            new TimeSeriesConfig("日期", ["销售额"], TimeGrain.Auto));
        Assert.Empty(res.Times);
        Assert.Empty(res.Labels);
        Assert.Empty(res.Lines);
        Assert.Equal(TimeGrain.Auto, res.RequestedGrain);
        Assert.Equal(TimeGrain.Day, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(5, res.FilteredRows);
        Assert.Equal(0, res.ValidRows);
        Assert.Equal(default, res.MinTime);
        Assert.Equal(default, res.MaxTime);
        Assert.Equal("日期", res.TimeColumn);
    }

    [Fact]
    public void Query_PreservesRequestedColumnOrderAndCountsWindowRows()
    {
        TimeSeriesSource source = BuildSource(Parse(DailyCsv), "日期", "销售额", "客流量");
        TimeSeriesResult res = source.Query(
            new DateTime(2025, 6, 2),
            new DateTime(2025, 6, 4),
            new TimeSeriesConfig("日期", ["客流量", "销售额"], TimeGrain.Day, MeasureAggregate.Sum));
        Assert.Equal(["客流量", "销售额"], res.Lines.Select(l => l.Column).ToArray());
        Assert.Equal(3, res.ValidRows);
        Assert.Equal(5, res.FilteredRows);
        Assert.Equal([20d, 30d, 5d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void Query_Labels_ReflectSpanDependentFormats()
    {
        TimeSeriesSource minuteLong = BuildSource(
            Parse("时间,值\n2025-06-01 00:00,1\n2025-06-04 00:00,2\n"),
            "时间",
            "值");
        TimeSeriesResult minuteRes = minuteLong.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 4),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 10000));
        Assert.Equal(TimeGrain.Minute, minuteRes.Grain);
        Assert.Equal("06-01 00:00", minuteRes.Labels[0]);

        TimeSeriesSource hourLong = BuildSource(
            Parse("时间,值\n2025-06-01 08:00,1\n2025-06-05 08:00,2\n"),
            "时间",
            "值");
        TimeSeriesResult hourRes = hourLong.Query(
            new DateTime(2025, 6, 1),
            new DateTime(2025, 6, 5, 23, 59, 0),
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Hour, hourRes.Grain);
        Assert.Equal("06-01 08时", hourRes.Labels[0]);

        TimeSeriesSource dayLong = BuildSource(
            Parse("日期,值\n2024-01-01,1\n2025-06-01,2\n"),
            "日期",
            "值");
        TimeSeriesResult dayRes = dayLong.Query(
            new DateTime(2024, 1, 1),
            new DateTime(2025, 6, 1),
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Day, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Day, dayRes.Grain);
        Assert.Equal("2024-01-01", dayRes.Labels[0]);
        Assert.Equal("2025-06-01", dayRes.Labels[^1]);
    }

    [Fact]
    public void Query_ZoomRefinement_ThreeDayMinuteDataSwitchesHourToMinute()
    {
        string csv = BuildMinuteCsv(new DateTime(2025, 6, 18, 0, 0, 0), 3 * 1440, _ => "1");
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        var cfg = new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum, MaxBuckets: 4000, MaxAutoBuckets: 1500);

        TimeSeriesResult full = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 20, 23, 59, 0),
            cfg);
        Assert.Equal(TimeGrain.Hour, full.Grain);
        Assert.True(full.Coarsened);
        Assert.Equal(72, full.Times.Count);
        Assert.Equal(4320, full.ValidRows);
        Assert.Equal(4320d, full.Lines[0].Values.Sum(v => v!.Value));

        TimeSeriesResult zoomed = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 18, 23, 59, 0),
            cfg);
        Assert.Equal(TimeGrain.Minute, zoomed.Grain);
        Assert.False(zoomed.Coarsened);
        Assert.Equal(1440, zoomed.Times.Count);
        Assert.Equal(1440, zoomed.ValidRows);
        Assert.Equal("00:00", zoomed.Labels[0]);
        Assert.Equal("23:59", zoomed.Labels[^1]);
        Assert.Equal(1440d, zoomed.Lines[0].Values.Sum(v => v!.Value));
    }
}

public class TimeSeriesComparePeriodsTests
{
    private static LensDataset Parse(string csv) => LensCsv.Parse(csv, "测试", "测试");

    private static TimeSeriesSource BuildSource(LensDataset ds, string timeColumn, params string[] valueColumns)
    {
        Assert.True(TimeSeriesSource.TryBuild(ds, timeColumn, valueColumns, null, out TimeSeriesSource? source, out string? error), error);
        return source!;
    }

    private static string BuildHourlyCsv(DateTime start, int hours, Func<int, string> value)
    {
        var sb = new StringBuilder("时间,值\n");
        for (int i = 0; i < hours; i++)
        {
            DateTime t = start.AddHours(i);
            sb.Append(t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(',').Append(value(i)).Append('\n');
        }
        return sb.ToString();
    }

    private const string HourlyTwoDaysCsv =
        "时间,值\n" +
        "2025-06-01 00:00,10\n" +
        "2025-06-01 01:00,20\n" +
        "2025-06-01 02:00,30\n" +
        "2025-06-02 00:00,5\n" +
        "2025-06-02 01:00,7\n";

    [Fact]
    public void ComparePeriods_Relative_LabelsValuesStatsAndCounts()
    {
        TimeSeriesSource source = BuildSource(Parse(HourlyTwoDaysCsv), "时间", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("A", "2025-06-01 00:00", "2025-06-01 02:00"),
            new("B", "2025-06-02 00:00", "2025-06-02 01:00"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));

        Assert.Equal(MeasureAggregate.Sum, res.Aggregate);
        Assert.Equal(PeriodAlignMode.Relative, res.Align);
        Assert.Equal(TimeGrain.Auto, res.RequestedGrain);
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(["第1小时", "第2小时", "第3小时"], res.Labels);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), res.MinTime);
        Assert.Equal(new DateTime(2025, 6, 2, 1, 0, 0), res.MaxTime);
        Assert.Empty(res.Warnings);

        Assert.Equal(2, res.Lines.Count);
        PeriodLine a = res.Lines[0];
        Assert.Equal("A", a.Label);
        Assert.Equal([10d, 20d, 30d], a.Values.Select(v => v!.Value).ToArray());
        Assert.Equal(10d, a.Min);
        Assert.Equal(30d, a.Max);
        Assert.Equal(20d, a.Average);
        Assert.Equal(3, a.RowCount);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), a.ActualStart);
        Assert.Equal(new DateTime(2025, 6, 1, 2, 0, 0), a.ActualEnd);

        PeriodLine b = res.Lines[1];
        Assert.Equal("B", b.Label);
        Assert.Equal([5d, 7d], b.Values.Select(v => v!.Value).ToArray());
        Assert.Equal(2, b.RowCount);
        Assert.Equal(new DateTime(2025, 6, 2, 0, 0, 0), b.ActualStart);
        Assert.Equal(new DateTime(2025, 6, 2, 1, 0, 0), b.ActualEnd);
    }

    [Fact]
    public void ComparePeriods_AllAggregates_ProduceExpectedValues()
    {
        LensDataset ds = Parse(
            "时间,值\n" +
            "2025-06-01 08:00,10\n" +
            "2025-06-01 20:00,\n" +
            "2025-06-02 08:00,20\n" +
            "2025-06-02 20:00,30\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        IReadOnlyList<PeriodText> periods = [new("P", "2025-06-01 00:00", "2025-06-02 23:59")];
        double?[][] expected =
        [
            [10d, 50d],
            [10d, 25d],
            [2d, 2d],
            [10d, 20d],
            [10d, 30d],
        ];
        MeasureAggregate[] aggregates =
        [
            MeasureAggregate.Sum,
            MeasureAggregate.Average,
            MeasureAggregate.Count,
            MeasureAggregate.Min,
            MeasureAggregate.Max,
        ];
        for (int i = 0; i < aggregates.Length; i++)
        {
            PeriodComparisonResult res = source.ComparePeriods(
                "值",
                periods,
                PeriodAlignMode.Relative,
                new TimeSeriesConfig("时间", ["值"], TimeGrain.Day, aggregates[i]));
            Assert.Equal(["第1天", "第2天"], res.Labels);
            Assert.Single(res.Lines);
            Assert.Equal(expected[i], res.Lines[0].Values.ToArray());
            Assert.Equal(4, res.Lines[0].RowCount);
        }
    }

    [Fact]
    public void ComparePeriods_Warnings_DedupeAndSkipInvalidEmptyPeriods()
    {
        TimeSeriesSource source = BuildSource(Parse(HourlyTwoDaysCsv), "时间", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("坏", "not-a-date", "2025-06-01"),
            new("坏", "not-a-date", "2025-06-01"),
            new("倒", "2025-06-02", "2025-06-01"),
            new("空", "2025-05-01", "2025-05-02"),
            new("好", "2025-06-01 00:00", "2025-06-01 01:00"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(
            [
                "时段 坏 时间格式无法识别，已跳过",
                "时段 倒 结束早于开始，已跳过",
                "时段 空 在所选窗口内没有数据，已跳过",
            ],
            res.Warnings);
        Assert.Single(res.Lines);
        Assert.Equal("好", res.Lines[0].Label);
        Assert.Equal(["第1小时", "第2小时"], res.Labels);
        Assert.Equal([10d, 20d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void ComparePeriods_AllInvalidOrEmpty_ReturnsEmptyLinesWithWarnings()
    {
        TimeSeriesSource source = BuildSource(Parse(HourlyTwoDaysCsv), "时间", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("坏", "bad", "2025-06-01"),
            new("空", "2020-01-01", "2020-01-02"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Empty(res.Labels);
        Assert.Empty(res.Lines);
        Assert.Equal(2, res.Warnings.Count);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), res.MinTime);
        Assert.Equal(new DateTime(2025, 6, 2, 1, 0, 0), res.MaxTime);
    }

    [Fact]
    public void ComparePeriods_DateOnlyEnd_IsInclusiveWholeDay()
    {
        string csv = BuildHourlyCsv(new DateTime(2025, 6, 1, 0, 0, 0), 24, i => (i + 1).ToString(CultureInfo.InvariantCulture));
        TimeSeriesSource source = BuildSource(Parse(csv), "时间", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("全天", "2025-06-01", "2025-06-01"),
            new("半天", "2025-06-01 00:00", "2025-06-01 12:00"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Equal(24, res.Labels.Count);
        Assert.Equal("第24小时", res.Labels[^1]);
        Assert.Equal(24, res.Lines[0].RowCount);
        Assert.Equal(24, res.Lines[0].Values.Count);
        Assert.Equal(new DateTime(2025, 6, 1, 23, 0, 0), res.Lines[0].ActualEnd);
        Assert.Equal(13, res.Lines[1].RowCount);
        Assert.Equal(13, res.Lines[1].Values.Count);
        Assert.Equal(new DateTime(2025, 6, 1, 12, 0, 0), res.Lines[1].ActualEnd);
        Assert.Equal(24d * 25d / 2d, res.Lines[0].Values.Sum(v => v!.Value));
    }

    [Fact]
    public void ComparePeriods_ClockHour_Uses24SlotsAggregatedAcrossDays()
    {
        LensDataset ds = Parse(
            "时间,值\n" +
            "2025-06-01 00:00,1\n" +
            "2025-06-01 08:00,10\n" +
            "2025-06-01 23:00,5\n" +
            "2025-06-02 08:00,20\n" +
            "2025-06-02 12:00,7\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("两天", "2025-06-01 00:00", "2025-06-02 23:59"),
            new("第二天", "2025-06-02 00:00", "2025-06-02 23:59"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Clock, res.Align);
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.Empty(res.Warnings);
        Assert.Equal(24, res.Labels.Count);
        Assert.Equal("0时", res.Labels[0]);
        Assert.Equal("8时", res.Labels[8]);
        Assert.Equal("23时", res.Labels[23]);

        PeriodLine all = res.Lines[0];
        Assert.Equal(5, all.RowCount);
        Assert.Equal(1d, all.Values[0]);
        Assert.Equal(30d, all.Values[8]);
        Assert.Equal(7d, all.Values[12]);
        Assert.Equal(5d, all.Values[23]);
        Assert.Equal(0d, all.Values[1]);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), all.ActualStart);
        Assert.Equal(new DateTime(2025, 6, 2, 12, 0, 0), all.ActualEnd);

        PeriodLine day2 = res.Lines[1];
        Assert.Equal(2, day2.RowCount);
        Assert.Equal(0d, day2.Values[0]);
        Assert.Equal(20d, day2.Values[8]);
        Assert.Equal(7d, day2.Values[12]);
    }

    [Fact]
    public void ComparePeriods_ClockHour_AverageEmptySlotsAreNull()
    {
        LensDataset ds = Parse(
            "时间,值\n" +
            "2025-06-01 08:00,10\n" +
            "2025-06-02 08:00,20\n" +
            "2025-06-02 12:00,7\n");
        TimeSeriesSource source = BuildSource(ds, "时间", "值");
        IReadOnlyList<PeriodText> periods = [new("第二天", "2025-06-02 00:00", "2025-06-02 23:59")];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Average));
        PeriodLine line = res.Lines[0];
        Assert.Equal(24, line.Values.Count);
        Assert.Null(line.Values[0]);
        Assert.Equal(20d, line.Values[8]);
        Assert.Equal(7d, line.Values[12]);
        Assert.Null(line.Values[23]);
        Assert.Equal(7d, line.Min);
        Assert.Equal(20d, line.Max);
        Assert.Equal(13.5d, line.Average);
    }

    [Fact]
    public void ComparePeriods_ClockDay_UsesSortedMonthDayUnionAcrossYears()
    {
        LensDataset ds = Parse(
            "日期,值\n" +
            "2024-06-19,10\n" +
            "2025-06-18,1\n" +
            "2025-06-19,2\n" +
            "2025-06-20,3\n");
        TimeSeriesSource source = BuildSource(ds, "日期", "值");
        IReadOnlyList<PeriodText> periods =
        [
            new("今年", "2025-06-18", "2025-06-20"),
            new("去年", "2024-06-19", "2024-06-19"),
        ];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Day, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Clock, res.Align);
        Assert.Equal(TimeGrain.Day, res.Grain);
        Assert.False(res.Coarsened);
        Assert.Empty(res.Warnings);
        Assert.Equal(["06-18", "06-19", "06-20"], res.Labels);
        Assert.Equal([1d, 2d, 3d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(3, res.Lines[0].RowCount);
        Assert.Equal([0d, 10d, 0d], res.Lines[1].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(1, res.Lines[1].RowCount);

        PeriodComparisonResult avg = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Day, MeasureAggregate.Average));
        Assert.Equal([1d, 2d, 3d], avg.Lines[0].Values.ToArray());
        Assert.Equal([null, 10d, null], avg.Lines[1].Values.ToArray());
    }

    [Fact]
    public void ComparePeriods_ClockMonth_UsesTwelveMonthSlotsAcrossYears()
    {
        LensDataset ds = Parse(
            "日期,值\n" +
            "2024-01-15,5\n" +
            "2025-01-20,7\n" +
            "2025-03-10,3\n");
        TimeSeriesSource source = BuildSource(ds, "日期", "值");
        IReadOnlyList<PeriodText> periods = [new("全部", "2024-01-01", "2025-03-31")];
        PeriodComparisonResult res = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Month, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Clock, res.Align);
        Assert.Equal(TimeGrain.Month, res.Grain);
        Assert.Equal(12, res.Labels.Count);
        Assert.Equal("1月", res.Labels[0]);
        Assert.Equal("12月", res.Labels[11]);
        PeriodLine line = res.Lines[0];
        Assert.Equal(12, line.Values.Count);
        Assert.Equal(12d, line.Values[0]);
        Assert.Equal(0d, line.Values[1]);
        Assert.Equal(3d, line.Values[2]);
        Assert.Equal(3, line.RowCount);
        Assert.Equal(new DateTime(2024, 1, 15), line.ActualStart);
        Assert.Equal(new DateTime(2025, 3, 10), line.ActualEnd);
    }

    [Fact]
    public void ComparePeriods_ClockMinuteAndWeek_FallBackToRelativeWithWarning()
    {
        string minuteCsv = "时间,值\n";
        var sb = new StringBuilder(minuteCsv);
        for (int i = 0; i < 10; i++)
        {
            DateTime t = new DateTime(2025, 6, 1, 0, 0, 0).AddMinutes(i);
            sb.Append(t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(',').Append(i + 1).Append('\n');
        }
        TimeSeriesSource minuteSource = BuildSource(Parse(sb.ToString()), "时间", "值");
        PeriodComparisonResult minuteRes = minuteSource.ComparePeriods(
            "值",
            [new PeriodText("P", "2025-06-01 00:00", "2025-06-01 00:09")],
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Relative, minuteRes.Align);
        Assert.Equal(TimeGrain.Minute, minuteRes.Grain);
        Assert.Equal(["同钟点对齐仅支持小时 / 天 / 月粒度，已改用相对位置对齐"], minuteRes.Warnings);
        Assert.Equal(["第1分钟", "第2分钟", "第3分钟", "第4分钟", "第5分钟", "第6分钟", "第7分钟", "第8分钟", "第9分钟", "第10分钟"], minuteRes.Labels);
        Assert.Equal(10, minuteRes.Lines[0].Values.Count);

        TimeSeriesSource weekSource = BuildSource(Parse("日期,值\n2025-01-05,5\n2025-01-12,7\n"), "日期", "值");
        PeriodComparisonResult weekRes = weekSource.ComparePeriods(
            "值",
            [new PeriodText("P", "2025-01-01", "2025-01-31")],
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("日期", ["值"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Relative, weekRes.Align);
        Assert.Equal(TimeGrain.Week, weekRes.Grain);
        Assert.Equal(["同钟点对齐仅支持小时 / 天 / 月粒度，已改用相对位置对齐"], weekRes.Warnings);
        Assert.Equal(["第1周", "第2周"], weekRes.Labels);
        Assert.Equal([5d, 7d], weekRes.Lines[0].Values.Select(v => v!.Value).ToArray());
    }

    [Fact]
    public void ComparePeriods_CoarsensGrainUsingCommonMaxSpan()
    {
        var sb = new StringBuilder("时间,值\n");
        DateTime start = new DateTime(2025, 6, 1, 0, 0, 0);
        for (int i = 0; i < 180; i++)
        {
            sb.Append(start.AddMinutes(i).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
              .Append(',').Append(i + 1).Append('\n');
        }
        TimeSeriesSource source = BuildSource(Parse(sb.ToString()), "时间", "值");
        IReadOnlyList<PeriodText> periods = [new("全", "2025-06-01 00:00", "2025-06-01 02:59")];

        PeriodComparisonResult autoRes = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Auto, MeasureAggregate.Sum, MaxBuckets: 4000, MaxAutoBuckets: 100));
        Assert.Equal(TimeGrain.Hour, autoRes.Grain);
        Assert.True(autoRes.Coarsened);
        Assert.Equal(["第1小时", "第2小时", "第3小时"], autoRes.Labels);
        Assert.Equal([1830d, 5430d, 9030d], autoRes.Lines[0].Values.Select(v => v!.Value).ToArray());

        PeriodComparisonResult explicitRes = source.ComparePeriods(
            "值",
            periods,
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 50));
        Assert.Equal(TimeGrain.Minute, explicitRes.RequestedGrain);
        Assert.Equal(TimeGrain.Hour, explicitRes.Grain);
        Assert.True(explicitRes.Coarsened);
        Assert.Equal(180, explicitRes.Lines[0].RowCount);

        PeriodComparisonResult fits = source.ComparePeriods(
            "值",
            [new PeriodText("小", "2025-06-01 00:00", "2025-06-01 00:09")],
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Minute, MeasureAggregate.Sum, MaxBuckets: 4000));
        Assert.Equal(TimeGrain.Minute, fits.Grain);
        Assert.False(fits.Coarsened);
        Assert.Equal(10, fits.Labels.Count);
    }

    [Fact]
    public void ComparePeriods_MissingValueColumn_ReturnsWarningAndEmptyResult()
    {
        TimeSeriesSource source = BuildSource(Parse(HourlyTwoDaysCsv), "时间", "值");
        PeriodComparisonResult res = source.ComparePeriods(
            "不存在",
            [new PeriodText("A", "2025-06-01 00:00", "2025-06-01 02:00")],
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Empty(res.Labels);
        Assert.Empty(res.Lines);
        Assert.Single(res.Warnings);
        Assert.Contains("不存在", res.Warnings[0]);
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), res.MinTime);
        Assert.Equal(new DateTime(2025, 6, 2, 1, 0, 0), res.MaxTime);
    }

    [Fact]
    public void ComparePeriods_RespectsSourceFilters()
    {
        LensDataset ds = Parse(
            "时间,区域,值\n" +
            "2025-06-01 00:00,华东,10\n" +
            "2025-06-01 01:00,华北,99\n" +
            "2025-06-01 02:00,华东,30\n");
        Assert.True(TimeSeriesSource.TryBuild(
            ds,
            "时间",
            ["值"],
            [new FilterCondition("区域", FilterOperator.Equals, "华东")],
            out TimeSeriesSource? source,
            out string? error), error);
        PeriodComparisonResult res = source!.ComparePeriods(
            "值",
            [new PeriodText("P", "2025-06-01 00:00", "2025-06-01 02:00")],
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Single(res.Lines);
        Assert.Equal(2, res.Lines[0].RowCount);
        Assert.Equal([10d, 0d, 30d], res.Lines[0].Values.Select(v => v!.Value).ToArray());
        Assert.Equal(new DateTime(2025, 6, 1, 0, 0, 0), res.Lines[0].ActualStart);
        Assert.Equal(new DateTime(2025, 6, 1, 2, 0, 0), res.Lines[0].ActualEnd);
    }
}

public class LiveSampleTimeSeriesTests
{
    private static TimeSeriesSource BuildLiveSource(out LensDataset ds, params string[] valueColumns)
    {
        ds = LensCatalog.LoadSample(LensCatalog.LiveId);
        Assert.True(TimeSeriesSource.TryBuild(ds, "时间", valueColumns, null, out TimeSeriesSource? source, out string? error), error);
        return source!;
    }

    [Fact]
    public void Live_SourceBuild_ParsesAllRowsWithMinuteResolution()
    {
        TimeSeriesSource source = BuildLiveSource(out LensDataset ds, "销售额", "客流量", "客单价");
        Assert.Equal(4320, ds.RowCount);
        Assert.Equal(4320, source.FilteredRows);
        Assert.Equal(4320, source.ValidRows);
        Assert.Equal(new DateTime(2025, 6, 18, 0, 0, 0), source.MinTime);
        Assert.Equal(new DateTime(2025, 6, 20, 23, 59, 0), source.MaxTime);
        Assert.Equal(1d, source.MinStepMinutes, 10);
        Assert.True(source.HasSubDayTimes);
        Assert.True(source.HasSubHourTimes);
        Assert.Equal(["销售额", "客流量", "客单价"], source.ValueColumns);
        Assert.Equal(ColumnKind.Date, ds.Kinds[0]);
        Assert.Equal(["时间", "销售额", "客流量", "客单价", "促销标识"], ds.Columns);
    }

    [Fact]
    public void Live_PromoTags_AndBoundaryTimes()
    {
        LensDataset ds = LensCatalog.LoadSample(LensCatalog.LiveId);
        Assert.Equal("2025-06-18 00:00", ds.GetRaw(0, 0));
        Assert.Equal("2025-06-20 23:59", ds.GetRaw(ds.RowCount - 1, 0));
        var tags = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < ds.RowCount; r++)
        {
            string tag = ds.GetRaw(r, 4);
            tags[tag] = tags.GetValueOrDefault(tag) + 1;
        }
        Assert.Equal(3, tags.Count);
        Assert.Equal(240, tags["618大促"]);
        Assert.Equal(1440, tags["周末"]);
        Assert.Equal(2640, tags[""]);
    }

    [Fact]
    public void Live_AutoQuery_FullWindowHour_ThenOneDayZoomMinute()
    {
        TimeSeriesSource source = BuildLiveSource(out _, "销售额", "客流量");
        var cfg = new TimeSeriesConfig("时间", ["销售额", "客流量"], TimeGrain.Auto, MeasureAggregate.Sum);
        TimeSeriesResult full = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 20, 23, 59, 0),
            cfg);
        Assert.Equal(TimeGrain.Auto, full.RequestedGrain);
        Assert.Equal(TimeGrain.Hour, full.Grain);
        Assert.True(full.Coarsened);
        Assert.Equal(72, full.Times.Count);
        Assert.Equal(72, full.Labels.Count);
        Assert.Equal(4320, full.ValidRows);
        Assert.Equal(4320, full.FilteredRows);
        Assert.Equal(2, full.Lines.Count);
        Assert.True(full.Lines[0].Values.All(v => v.HasValue && v.Value > 0));

        TimeSeriesResult day = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 18, 23, 59, 0),
            cfg);
        Assert.Equal(TimeGrain.Minute, day.Grain);
        Assert.False(day.Coarsened);
        Assert.Equal(1440, day.Times.Count);
        Assert.Equal(1440, day.Labels.Count);
        Assert.Equal(1440, day.ValidRows);
        Assert.Equal("00:00", day.Labels[0]);
        Assert.Equal("23:59", day.Labels[^1]);
        double daySum = day.Lines[0].Values.Sum(v => v!.Value);
        double hourDaySum = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 18, 23, 59, 0),
            new TimeSeriesConfig("时间", ["销售额"], TimeGrain.Hour, MeasureAggregate.Sum)).Lines[0].Values.Sum(v => v!.Value);
        Assert.Equal(hourDaySum, daySum, 6);
    }

    [Fact]
    public void Live_Correlation_SalesAndCustomers_AtLeast097()
    {
        TimeSeriesSource source = BuildLiveSource(out _, "销售额", "客流量", "客单价");
        TimeSeriesResult hourly = source.Query(
            new DateTime(2025, 6, 18, 0, 0, 0),
            new DateTime(2025, 6, 20, 23, 59, 0),
            new TimeSeriesConfig("时间", ["销售额", "客流量", "客单价"], TimeGrain.Hour, MeasureAggregate.Sum));
        double? rHourly = TimeSeriesMath.Pearson(hourly.Lines[0].Values, hourly.Lines[1].Values, out int samples);
        Assert.Equal(72, samples);
        Assert.NotNull(rHourly);
        Assert.True(rHourly!.Value >= 0.97, $"hourly r={rHourly}");

        LensDataset ds = LensCatalog.LoadSample(LensCatalog.LiveId);
        int salesIdx = ds.ColumnIndex("销售额");
        int customersIdx = ds.ColumnIndex("客流量");
        int priceIdx = ds.ColumnIndex("客单价");
        var sales = new double?[ds.RowCount];
        var customers = new double?[ds.RowCount];
        var prices = new double?[ds.RowCount];
        for (int r = 0; r < ds.RowCount; r++)
        {
            sales[r] = double.Parse(ds.GetRaw(r, salesIdx), CultureInfo.InvariantCulture);
            customers[r] = double.Parse(ds.GetRaw(r, customersIdx), CultureInfo.InvariantCulture);
            prices[r] = double.Parse(ds.GetRaw(r, priceIdx), CultureInfo.InvariantCulture);
        }
        double? rRaw = TimeSeriesMath.Pearson(sales, customers, out int rawSamples);
        Assert.Equal(4320, rawSamples);
        Assert.True(rRaw!.Value >= 0.97, $"raw r={rRaw}");

        double? rPrice = TimeSeriesMath.Pearson(sales, prices, out _);
        Assert.True(rPrice!.Value < rRaw!.Value - 0.2, $"sales~price r={rPrice}");
    }

    [Fact]
    public void Live_ComparePeriods_ClockHourPromoDays()
    {
        TimeSeriesSource source = BuildLiveSource(out _, "销售额");
        PeriodComparisonResult res = source.ComparePeriods(
            "销售额",
            [
                new PeriodText("618", "2025-06-18", "2025-06-18"),
                new PeriodText("平日", "2025-06-19", "2025-06-19"),
            ],
            PeriodAlignMode.Clock,
            new TimeSeriesConfig("时间", ["销售额"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(PeriodAlignMode.Clock, res.Align);
        Assert.Equal(TimeGrain.Hour, res.Grain);
        Assert.Equal(24, res.Labels.Count);
        Assert.Equal(2, res.Lines.Count);
        Assert.Equal(1440, res.Lines[0].RowCount);
        Assert.Equal(1440, res.Lines[1].RowCount);
        // 618 在 10-11 / 20-21 点时段促销，对应小时销售额应明显高于平日。
        Assert.True(res.Lines[0].Values[10] > res.Lines[1].Values[10] * 1.8);
        Assert.True(res.Lines[0].Values[20] > res.Lines[1].Values[20] * 1.8);
    }

    [Fact]
    public void Live_SampleInsights_AreStable()
    {
        LensDataset ds = LensCatalog.LoadSample(LensCatalog.LiveId);
        Assert.InRange(ds.Insights.Count, 1, 5);
        Assert.Equal(["missing", "trend", "concentration", "outliers", "correlation"], ds.Insights.Select(i => i.Id).ToArray());
        Assert.Equal("1 列存在缺失", ds.Insights[0].Title);
        Assert.Contains("促销标识", ds.Insights[0].Detail);
        Assert.Equal("6 月 19 日销售额较 6 月 18 日下降 28%", ds.Insights[1].Title);
        Assert.Equal("周末贡献了 61% 的销售额", ds.Insights[2].Title);
        Assert.Equal("销售额有 128 个离群值", ds.Insights[3].Title);
        Assert.Contains("销售额 与 客流量 高度相关", ds.Insights[4].Title);
        Assert.Equal("sparkle", ds.Insights[4].Icon);
    }
}

public class TimeSeriesPerformanceTests
{
    [Fact]
    public void Perf_120kRows_ImportBuildQueryCompare_WithinBudget()
    {
        const int rows = 120_000;
        var sb = new StringBuilder(rows * 40);
        sb.Append("时间,值A,值B,值C\n");
        DateTime start = new DateTime(2025, 1, 1, 0, 0, 0);
        for (int i = 0; i < rows; i++)
        {
            DateTime t = start.AddMinutes(i);
            sb.Append(t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
              .Append(',')
              .Append((i % 100) + 1)
              .Append(',')
              .Append(((i * 7) % 50) + 1)
              .Append(',')
              .Append(((i * 3) % 20) + 1.5)
              .Append('\n');
        }
        string csv = sb.ToString();

#if DEBUG
        const int budgetMs = 15000;
#else
        const int budgetMs = 4000;
#endif
        var sw = Stopwatch.StartNew();
        LensDataset ds = LensCsv.Parse(csv, "性能", "测试");
        Assert.Equal(rows, ds.RowCount);
        Assert.True(TimeSeriesSource.TryBuild(ds, "时间", ["值A", "值B", "值C"], null, out TimeSeriesSource? source, out string? error), error);
        Assert.Equal(rows, source!.ValidRows);
        Assert.Equal(1d, source.MinStepMinutes, 10);

        TimeSeriesResult full = source.Query(
            new DateTime(2025, 1, 1, 0, 0, 0),
            start.AddMinutes(rows - 1),
            new TimeSeriesConfig("时间", ["值A", "值B", "值C"], TimeGrain.Auto, MeasureAggregate.Sum));
        Assert.Equal(TimeGrain.Hour, full.Grain);
        Assert.Equal(2000, full.Times.Count);
        Assert.Equal(rows, full.ValidRows);
        Assert.Equal(3, full.Lines.Count);

        PeriodComparisonResult cmp = source.ComparePeriods(
            "值A",
            [
                new PeriodText("一月", "2025-01-01", "2025-01-02"),
                new PeriodText("一月二", "2025-01-03", "2025-01-04"),
            ],
            PeriodAlignMode.Relative,
            new TimeSeriesConfig("时间", ["值A"], TimeGrain.Hour, MeasureAggregate.Sum));
        Assert.Equal(2, cmp.Lines.Count);
        Assert.Equal(48, cmp.Labels.Count);
        Assert.Equal(2880, cmp.Lines[0].RowCount);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds <= budgetMs, $"120k 行解析+趋势查询+时段对比耗时 {sw.ElapsedMilliseconds}ms（预算 {budgetMs}ms）");
    }
}
