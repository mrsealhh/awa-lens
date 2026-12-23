using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class PivotAdaptiveTests
{
    [Fact]
    public void Pivot_TextColumnDimension_OverCap_KeepsTop24ByAggregateDesc()
    {
        var sb = new StringBuilder("区域,渠道,销售额\n");
        for (int i = 1; i <= 60; i++)
        {
            sb.Append("华东,C").Append(i.ToString("00", CultureInfo.InvariantCulture))
              .Append(',').Append(i.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额"));

        Assert.Equal(24, p.ColumnKeys.Count);
        Assert.Equal(36, p.TruncatedColumns);
        var expected = Enumerable.Range(37, 24).Reverse()
            .Select(i => "C" + i.ToString("00", CultureInfo.InvariantCulture))
            .ToArray();
        Assert.Equal(expected, p.ColumnKeys.ToArray());
        Assert.Equal(24, p.ColumnTotals.Count);
        Assert.Equal(24, p.Values[0].Count);
        Assert.Equal(p.RowKeys.Count, p.Values.Count);
        Assert.Equal(p.RowKeys.Count, p.RowTotals.Count);
        Assert.Equal(1164, p.ColumnTotals.Sum());
        Assert.Equal(60, p.MaxCell);
        Assert.Equal(1830, p.RowTotals[0]);
        Assert.Equal(1830, p.GrandTotal);
        Assert.Equal(1, p.GroupCount);
        Assert.Equal(0, p.TruncatedRows);
        Assert.Equal(60, p.FilteredRowCount);
    }

    [Fact]
    public void Pivot_DateColumnDimension_OverCap_KeepsFirst24Chronological()
    {
        var sb = new StringBuilder("区域,月份,销售额\n");
        int year = 2022;
        int month = 1;
        for (int i = 1; i <= 36; i++)
        {
            string date = year.ToString("0000", CultureInfo.InvariantCulture) + "-" +
                month.ToString("00", CultureInfo.InvariantCulture) + "-15";
            sb.Append("华东,").Append(date).Append(',')
              .Append(i.ToString(CultureInfo.InvariantCulture)).Append('\n');
            month++;
            if (month > 12) { month = 1; year++; }
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "月份", "销售额"));

        Assert.Equal(24, p.ColumnKeys.Count);
        Assert.Equal(12, p.TruncatedColumns);
        Assert.Equal("2022-01", p.ColumnKeys[0]);
        Assert.Equal("2023-12", p.ColumnKeys[^1]);
        Assert.Equal(p.ColumnKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray(), p.ColumnKeys.ToArray());
        Assert.Equal(24, p.ColumnTotals.Count);
        Assert.Equal(24, p.Values[0].Count);
        Assert.Equal(666, p.GrandTotal);
        Assert.Equal(666, p.RowTotals[0]);
        Assert.Equal(300, p.ColumnTotals.Sum());
    }

    [Fact]
    public void Pivot_NoColumnDimension_TruncatedColumnsZero()
    {
        LensDataset ds = LensCsv.Parse("区域,销售额\n华东,10\n华南,20\n");
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", null, "销售额"));

        Assert.False(p.HasColumnSplit);
        Assert.Equal(0, p.TruncatedColumns);
        Assert.Equal([""], p.ColumnKeys);
        Assert.Equal([20, 10], p.RowTotals);
        Assert.Equal(30, p.GrandTotal);
    }

    [Fact]
    public void Pivot_Exactly24ColumnKeys_NotTruncated()
    {
        var sb = new StringBuilder("区域,渠道,销售额\n");
        for (int i = 1; i <= 24; i++)
        {
            sb.Append("华东,C").Append(i.ToString("00", CultureInfo.InvariantCulture))
              .Append(',').Append(i.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额"));

        Assert.True(p.HasColumnSplit);
        Assert.Equal(24, p.ColumnKeys.Count);
        Assert.Equal(0, p.TruncatedColumns);
        Assert.Equal(300, p.GrandTotal);
    }

    [Fact]
    public void Pivot_HighCardinality2000UniqueColumns_BuildsFastAndCapsAt24()
    {
        var sb = new StringBuilder("区域,渠道,销售额\n");
        for (int i = 0; i < 2000; i++)
        {
            sb.Append("华东,K").Append(i.ToString("0000", CultureInfo.InvariantCulture))
              .Append(',').Append(((i % 100) + 1).ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        LensDataset ds = LensCsv.Parse(sb.ToString());

        var sw = Stopwatch.StartNew();
        PivotResult p = LensQuery.Pivot(ds, null, new PivotConfig("区域", "渠道", "销售额"));
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 1000, $"Pivot took {sw.ElapsedMilliseconds}ms");
        Assert.Equal(24, p.ColumnKeys.Count);
        Assert.Equal(1976, p.TruncatedColumns);
        Assert.Equal(24, p.ColumnTotals.Count);
        Assert.Equal(24, p.Values[0].Count);
        Assert.Equal(2000, p.FilteredRowCount);
        int expectedTotal = 0;
        for (int i = 0; i < 2000; i++) expectedTotal += (i % 100) + 1;
        Assert.Equal(expectedTotal, p.GrandTotal);
        Assert.Equal(expectedTotal, p.RowTotals[0]);
    }
}
