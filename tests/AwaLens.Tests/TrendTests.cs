using System;
using System.Collections.Generic;
using System.Linq;
using AwaLens;
using AwaLens.Core;
using AwaLens.Pages;
using AwAUI;
using AwAUI.UI;
using Xunit;

namespace AwaLens.Tests;

/// <summary>趋势对比页：多指标同轴、时段叠加、LOD 缩放、归一化与重合度卡片的无头 UI 测试。</summary>
public sealed class TrendTests
{
    static (UIRoot Root, MainView View) Mount()
    {
        var root = new UIRoot();
        var store = new LensStore();
        var view = new MainView { Store = store, PlatformLabel = "HeadlessCI" };
        root.Mount(view);
        root.RunFrame();
        return (root, view);
    }

    static Element? FindByClass(Element root, string className)
    {
        foreach (var child in root.ElementChildren)
        {
            if (child.Classes.Contains(className)) return child;
            var hit = FindByClass(child, className);
            if (hit is not null) return hit;
        }
        return null;
    }

    static List<Element> FindAllByClass(Element root, string className)
    {
        var list = new List<Element>();
        Collect(root, className, list);
        return list;
    }

    static void Collect(Element root, string className, List<Element> into)
    {
        foreach (var child in root.ElementChildren)
        {
            if (child.Classes.Contains(className)) into.Add(child);
            Collect(child, className, into);
        }
    }

    static void Click(UIRoot root, Element el)
    {
        Assert.True(root.Input.DispatchClick(el));
        root.RunFrame();
        root.RunFrame();
    }

    [Fact]
    public void Orders_trend_tab_renders_multi_metric_chart_and_similarity()
    {
        var (root, view) = Mount();
        var store = view.Store;
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        string text = root.RootElement.TextContent;
        Assert.Contains("趋势对比", text);
        Assert.Contains("多指标同轴", text);
        Assert.Contains("时段叠加", text);
        Assert.Contains("曲线重合度", text);

        var tr = store.TrendResult.Value;
        Assert.True(tr.HasData);
        Assert.Equal(TrendKind.Metrics, tr.Mode);
        Assert.True(tr.LineCount >= 2);
        Assert.True(tr.PointCount > 10);
        Assert.NotEmpty(tr.Similarities);
        Assert.Equal(TimeGrain.Day, tr.EffectiveGrain);
        Assert.Contains("按天", tr.Title);
    }

    [Fact]
    public void Live_minute_sample_zooms_with_lod_refinement_and_quick_range()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);

        var full = store.TrendResult.Value;
        Assert.True(full.HasData);
        // 3 天分钟数据 = 4320 个桶 > AutoMax 1800 → 自动合并为按小时（72 个桶）
        Assert.Equal(TimeGrain.Hour, full.EffectiveGrain);
        Assert.InRange(full.PointCount, 60, 80);
        Assert.False(full.IsZoomed);

        // 缩放到最近 1 天：窗口内分钟桶 1441 <= 1800 → 自动细化到分钟
        store.TrendQuickRange(1);
        var day = store.TrendResult.Value;
        Assert.Equal(TimeGrain.Minute, day.EffectiveGrain);
        Assert.InRange(day.PointCount, 1300, 1500);
        Assert.True(day.IsZoomed);
        Assert.Equal(1, store.TrendQuickDays.Value);

        // 继续放大与平移仍保持分钟粒度且数据有效
        store.TrendZoomIn();
        var zoomed = store.TrendResult.Value;
        Assert.True(zoomed.HasData);
        Assert.True(zoomed.ViewEnd - zoomed.ViewStart < day.ViewEnd - day.ViewStart);
        double before = zoomed.ViewStart;
        store.TrendPanLeft();
        Assert.True(store.TrendResult.Value.ViewStart < before);

        store.TrendResetZoom();
        Assert.False(store.TrendResult.Value.IsZoomed);
        Assert.Equal(TimeGrain.Hour, store.TrendResult.Value.EffectiveGrain);
        Assert.Equal(0, store.TrendQuickDays.Value);
    }

    [Fact]
    public void Normalize_modes_and_metric_toggles_refresh_snapshot()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);

        store.SetTrendNormalize(SeriesNormalize.Raw);
        Assert.Equal(SeriesNormalize.Raw, store.TrendNormalize.Value);
        Assert.Contains("原始数值", store.TrendResult.Value.FootHint);
        store.SetTrendNormalize(SeriesNormalize.MinMax);
        Assert.Contains("0–100", store.TrendResult.Value.FootHint);
        store.SetTrendNormalize(SeriesNormalize.ZScore);
        Assert.Contains("Z-Score", store.TrendResult.Value.FootHint);

        int before = store.TrendValueColumns.Value.Count;
        string numeric = store.TrendNumericColumns().First(c => !store.TrendValueColumns.Value.Contains(c));
        store.ToggleTrendValueColumn(numeric);
        Assert.Equal(before + 1, store.TrendValueColumns.Value.Count);
        Assert.True(store.TrendResult.Value.LineCount >= before + 1);
        store.ToggleTrendValueColumn(numeric);
        Assert.Equal(before, store.TrendValueColumns.Value.Count);

        // 至少保留一个数值指标
        foreach (var col in store.TrendValueColumns.Value.Skip(1).ToList())
        {
            store.ToggleTrendValueColumn(col);
        }
        string last = store.TrendValueColumns.Value.Single();
        store.ToggleTrendValueColumn(last);
        Assert.Single(store.TrendValueColumns.Value);
        Assert.NotNull(store.Toast.Value);
    }

    [Fact]
    public void Periods_mode_generates_default_windows_and_clock_alignment()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTrendMode(TrendKind.Periods);

        Assert.Equal(2, store.TrendPeriods.Value.Count);
        var rel = store.TrendResult.Value;
        Assert.True(rel.HasData);
        Assert.Equal(TrendKind.Periods, rel.Mode);
        Assert.Equal(2, rel.LineCount);
        Assert.Equal(TimeGrain.Hour, rel.EffectiveGrain);
        Assert.NotEmpty(rel.Similarities);
        Assert.Contains("相对位置", rel.Subtitle);
        Assert.Contains(rel.Lines, l => l.Name.StartsWith("时段", StringComparison.Ordinal));

        store.SetTrendAlign(PeriodAlignMode.Clock);
        var clock = store.TrendResult.Value;
        Assert.True(clock.HasData);
        Assert.Equal(24, clock.Labels.Count);
        Assert.Contains("0时", clock.Labels[0]);
        Assert.Contains("同钟点", clock.Subtitle);

        // 添加 / 删除时段
        store.TrendAddPeriod();
        Assert.Equal(3, store.TrendPeriods.Value.Count);
        store.TrendRemovePeriod(2);
        Assert.Equal(2, store.TrendPeriods.Value.Count);
        store.TrendRemovePeriod(1);
        Assert.Single(store.TrendPeriods.Value);

        // 非法时间给出可读空态而不是崩溃
        store.TrendSetPeriodBound(0, true, "not-a-date");
        store.TrendSetPeriodBound(0, false, "also-bad");
        Assert.False(store.TrendResult.Value.HasData);
        Assert.Contains("时段", store.TrendResult.Value.EmptyDesc);
    }

    [Fact]
    public void Period_bound_edit_updates_result_and_filters_feed_trend()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTrendMode(TrendKind.Periods);

        store.TrendSetPeriodBound(0, true, "2025-06-18 10:00");
        store.TrendSetPeriodBound(0, false, "2025-06-18 23:59");
        var edited = store.TrendResult.Value;
        Assert.True(edited.HasData);
        Assert.Equal(2, edited.LineCount);

        // 筛选：只保留大促行后趋势仍应可用，且来源行数下降
        int beforeRows = store.TrendResult.Value.PointCount;
        store.AddFilter(new FilterCondition("促销标识", FilterOperator.Equals, "618大促"));
        Assert.Single(store.Filters.Value);
        var filtered = store.TrendResult.Value;
        Assert.True(filtered.HasData);
        Assert.True(filtered.LineCount >= 1);

        store.ClearFilters();
        Assert.Equal(beforeRows, store.TrendResult.Value.PointCount);
    }

    [Fact]
    public void Dataset_without_date_column_shows_friendly_trend_empty_state()
    {
        var (root, view) = Mount();
        var store = view.Store;
        Assert.True(store.ImportCsv("名称,数量\n甲,2\n乙,5", "无时间数据"));
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        var tr = store.TrendResult.Value;
        Assert.False(tr.HasData);
        Assert.Contains("时间列", tr.EmptyTitle + tr.EmptyDesc);
        Assert.Contains("没有可用的时间列", root.RootElement.TextContent);

        // 切回带时间列的示例后恢复
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);
        root.RunFrame();
        Assert.True(store.TrendResult.Value.HasData);
    }

    [Fact]
    public void Clicking_trend_tab_quick_range_and_normalize_drives_ui()
    {
        var (root, view) = Mount();
        var store = view.Store;

        var tabs = FindAllByClass(root.RootElement, "tab-item");
        var trendTab = tabs.FirstOrDefault(t => t.TextContent.Contains("趋势对比"));
        Assert.NotNull(trendTab);
        Click(root, trendTab!);
        Assert.Equal(LensTab.Trend, store.Tab.Value);
        Assert.Contains("曲线重合度", root.RootElement.TextContent);

        var quick = FindAllByClass(root.RootElement, "quick-range").FirstOrDefault(q => q.TextContent.Contains("近 1 天"));
        Assert.NotNull(quick);
        Click(root, quick!);
        Assert.Equal(1, store.TrendQuickDays.Value);
        Assert.True(store.TrendResult.Value.IsZoomed);

        var norms = FindAllByClass(root.RootElement, "seg-item");
        var raw = norms.FirstOrDefault(s => s.TextContent.Contains("原始值"));
        Assert.NotNull(raw);
        Click(root, raw!);
        Assert.Equal(SeriesNormalize.Raw, store.TrendNormalize.Value);

        var modes = FindAllByClass(root.RootElement, "seg-item");
        var periods = modes.FirstOrDefault(s => s.TextContent.Contains("时段叠加"));
        Assert.NotNull(periods);
        Click(root, periods!);
        Assert.Equal(TrendKind.Periods, store.TrendMode.Value);
        Assert.Contains("对比时段", root.RootElement.TextContent);
        Assert.True(store.TrendResult.Value.HasData);
    }
}
