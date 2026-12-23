using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using AwaLens;
using AwaLens.Core;
using AwaLens.Pages;
using AwAUI;
using AwAUI.UI;
using Xunit;

namespace AwaLens.Tests;

/// <summary>
/// 趋势页快捷区间回归测试：真实无头 UI 点击 + 大数据性能采样。
/// 覆盖：全部 / 近 90 天 / 近 30 天 / 近 7 天 / 近 1 天 的选中态（快捷天数与 active 样式）、
/// 短数据（3 天）下 近 90 天 仍选中被点击的芯片、重复点击同一芯片不重复计算且保持选中、
/// 缩放 / 平移 / 重置会清空 QuickDays，以及 12 万行数据集连续点击的耗时门限。
/// </summary>
public sealed class TrendQuickRangeFixTests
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

    static void Collect(Element root, string className, List<Element> into)
    {
        foreach (var child in root.ElementChildren)
        {
            if (child.Classes.Contains(className)) into.Add(child);
            Collect(child, className, into);
        }
    }

    static List<Element> FindAllByClass(Element root, string className)
    {
        var list = new List<Element>();
        Collect(root, className, list);
        return list;
    }

    static Element QuickChip(UIRoot root, string label)
    {
        var hit = FindAllByClass(root.RootElement, "quick-range").FirstOrDefault(e => e.TextContent.Trim() == label);
        Assert.NotNull(hit);
        return hit!;
    }

    static void AssertActiveChip(UIRoot root, string label)
    {
        var chips = FindAllByClass(root.RootElement, "quick-range");
        Assert.NotEmpty(chips);
        foreach (var chip in chips)
        {
            bool active = chip.Classes.Contains("active");
            if (chip.TextContent.Trim() == label) Assert.True(active, $"芯片「{label}」应处于 active 状态");
            else Assert.False(active, $"芯片「{chip.TextContent.Trim()}」不应处于 active 状态（期望「{label}」）");
        }
    }

    static void ClickQuick(UIRoot root, LensStore store, string label)
    {
        var chip = QuickChip(root, label);
        Assert.True(root.Input.DispatchClick(chip), $"点击快捷区间「{label}」失败");
        root.RunFrame();
    }

    static string BuildLargeCsv(int rows)
    {
        var sb = new StringBuilder(rows * 64);
        sb.Append("时间,指标A,指标B,指标C\n");
        var t0 = new DateTime(2025, 1, 1, 0, 0, 0);
        for (int i = 0; i < rows; i++)
        {
            string ts = t0.AddMinutes(i).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            double a = 100 + 20 * Math.Sin(i * 0.011) + (i % 17) * 0.3;
            double b = 50 + 10 * Math.Cos(i * 0.007) + (i % 13) * 0.2;
            double c = 30 + 5 * Math.Sin(i * 0.019 + 1.2);
            sb.Append(ts).Append(',')
              .Append(a.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(b.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(c.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
        }
        return sb.ToString();
    }

    [Fact]
    public void Weather_sample_quick_range_chips_select_window_and_active_style()
    {
        var (root, view) = Mount();
        var store = view.Store;
        store.LoadSample(LensCatalog.WeatherId, announce: false);
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        var full = store.TrendResult.Value;
        Assert.True(full.HasData);
        Assert.False(full.IsZoomed);
        Assert.Equal(181, full.PointCount);
        Assert.Equal(0, store.TrendQuickDays.Value);
        AssertActiveChip(root, "全部");

        // 逐一点击：近 90 天 → 近 30 天 → 近 7 天 → 近 1 天 → 全部，同一帧内选中态必须切换到位。
        (string Label, int Days, int MinPts, int MaxPts, bool Zoomed)[] steps =
        [
            ("近 90 天", 90, 90, 92, true),
            ("近 30 天", 30, 30, 32, true),
            ("近 7 天", 7, 7, 9, true),
            ("近 1 天", 1, 2, 3, true),
            ("全部", 0, 181, 181, false),
        ];
        foreach (var step in steps)
        {
            ClickQuick(root, store, step.Label);

            Assert.Equal(step.Days, store.TrendQuickDays.Value);
            AssertActiveChip(root, step.Label);

            var tr = store.TrendResult.Value;
            Assert.True(tr.HasData);
            Assert.Equal(step.Zoomed, tr.IsZoomed);
            Assert.InRange(tr.PointCount, step.MinPts, step.MaxPts);
            Assert.Equal(tr.PointCount, tr.Labels.Count);
            Assert.Equal(TimeGrain.Day, tr.EffectiveGrain);
            Assert.Contains($"{tr.PointCount} 个时间点", tr.WindowLabel);
            if (step.Zoomed) Assert.Contains("缩放至", tr.WindowLabel);
            else Assert.DoesNotContain("缩放至", tr.WindowLabel);
        }
    }

    [Fact]
    public void Short_live_sample_full_range_quick_chip_stays_active_when_clicked()
    {
        var (root, view) = Mount();
        var store = view.Store;
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        var full = store.TrendResult.Value;
        Assert.True(full.HasData);
        Assert.False(full.IsZoomed);
        Assert.Equal(TimeGrain.Hour, full.EffectiveGrain);
        Assert.InRange(full.PointCount, 60, 80);
        AssertActiveChip(root, "全部");

        // 3 天数据点「近 90 天」：窗口就是全部范围，但被点击的芯片必须选中，不能再回到「全部」。
        ClickQuick(root, store, "近 90 天");
        Assert.Equal(90, store.TrendQuickDays.Value);
        AssertActiveChip(root, "近 90 天");
        var wide = store.TrendResult.Value;
        Assert.True(wide.HasData);
        Assert.False(wide.IsZoomed);
        Assert.Equal(TimeGrain.Hour, wide.EffectiveGrain);
        Assert.InRange(wide.PointCount, 60, 80);

        // 再点「近 1 天」：窗口缩到最近 1 天并细化到分钟，选中态切到近 1 天。
        ClickQuick(root, store, "近 1 天");
        Assert.Equal(1, store.TrendQuickDays.Value);
        AssertActiveChip(root, "近 1 天");
        var day = store.TrendResult.Value;
        Assert.True(day.HasData);
        Assert.True(day.IsZoomed);
        Assert.Equal(TimeGrain.Minute, day.EffectiveGrain);
        Assert.InRange(day.PointCount, 1300, 1500);

        // 点「全部」：回到完整范围并清除快捷选中。
        ClickQuick(root, store, "全部");
        Assert.Equal(0, store.TrendQuickDays.Value);
        AssertActiveChip(root, "全部");
        var back = store.TrendResult.Value;
        Assert.True(back.HasData);
        Assert.False(back.IsZoomed);
        Assert.Equal(TimeGrain.Hour, back.EffectiveGrain);
    }

    [Fact]
    public void Repeated_click_on_same_quick_chip_is_noop_and_keeps_active_state()
    {
        var (root, view) = Mount();
        var store = view.Store;
        store.LoadSample(LensCatalog.WeatherId, announce: false);
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        ClickQuick(root, store, "近 90 天");
        var firstSnap = store.TrendResult.Value;
        Assert.Equal(90, store.TrendQuickDays.Value);
        AssertActiveChip(root, "近 90 天");

        // 连点同一芯片：不重算快照（引用不变），选中态保持。
        ClickQuick(root, store, "近 90 天");
        Assert.Equal(90, store.TrendQuickDays.Value);
        AssertActiveChip(root, "近 90 天");
        Assert.Same(firstSnap, store.TrendResult.Value);

        store.TrendQuickRange(90);
        Assert.Equal(90, store.TrendQuickDays.Value);
        Assert.Same(firstSnap, store.TrendResult.Value);
        AssertActiveChip(root, "近 90 天");

        // 短数据上「全部」与覆盖全范围的近 90 天来回切换：窗口不变时仍正确更新选中态。
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);
        root.RunFrame();
        ClickQuick(root, store, "近 90 天");
        Assert.Equal(90, store.TrendQuickDays.Value);
        AssertActiveChip(root, "近 90 天");
        ClickQuick(root, store, "全部");
        Assert.Equal(0, store.TrendQuickDays.Value);
        AssertActiveChip(root, "全部");
    }

    [Fact]
    public void Zoom_pan_wheel_reset_and_config_resets_clear_quick_days()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);

        store.TrendQuickRange(1);
        Assert.Equal(1, store.TrendQuickDays.Value);
        Assert.True(store.TrendResult.Value.IsZoomed);

        // 滚轮缩放：清空快捷选中
        store.TrendZoomBy(0.82);
        Assert.Equal(0, store.TrendQuickDays.Value);
        Assert.True(store.TrendResult.Value.IsZoomed);

        // 平移：清空快捷选中
        store.TrendQuickRange(1);
        Assert.Equal(1, store.TrendQuickDays.Value);
        store.TrendPanByFraction(-0.15);
        Assert.Equal(0, store.TrendQuickDays.Value);

        // 重置：回到完整范围且清空快捷选中
        store.TrendQuickRange(1);
        Assert.Equal(1, store.TrendQuickDays.Value);
        store.TrendResetZoom();
        Assert.Equal(0, store.TrendQuickDays.Value);
        Assert.False(store.TrendResult.Value.IsZoomed);
        Assert.Equal(TimeGrain.Hour, store.TrendResult.Value.EffectiveGrain);

        // 显式设置窗口（含与当前相同窗口）：清空快捷选中
        store.TrendQuickRange(90);
        Assert.Equal(90, store.TrendQuickDays.Value);
        store.TrendSetWindow(0d, 1d);
        Assert.Equal(0, store.TrendQuickDays.Value);

        // 粒度 / 模式改变重置视窗时同步清空快捷选中
        store.TrendQuickRange(1);
        Assert.Equal(1, store.TrendQuickDays.Value);
        store.SetTrendGrain(TimeGrain.Minute);
        Assert.Equal(0, store.TrendQuickDays.Value);

        store.SetTrendMode(TrendKind.Periods);
        store.TrendQuickRange(7);
        Assert.Equal(7, store.TrendQuickDays.Value);
        store.SetTrendMode(TrendKind.Metrics);
        Assert.Equal(0, store.TrendQuickDays.Value);
        Assert.False(store.TrendResult.Value.IsZoomed);
    }

    [Fact]
    public void Large_dataset_quick_range_clicks_stay_active_and_responsive()
    {
        var (root, view) = Mount();
        var store = view.Store;
        string csv = BuildLargeCsv(120_000);
        Assert.True(store.ImportCsv(csv, "120k 分钟级压力样本"));
        store.SetTab(LensTab.Trend);
        root.RunFrame();

        var full = store.TrendResult.Value;
        Assert.True(full.HasData);
        Assert.False(full.IsZoomed);
        Assert.Equal(TimeGrain.Day, full.EffectiveGrain);
        Assert.InRange(full.PointCount, 80, 86);
        AssertActiveChip(root, "全部");

        // 预热一次时间序列来源与趋势快照（不计入下面的性能门限）。
        store.TrendQuickRange(7);
        root.RunFrame();
        store.TrendQuickRange(0);
        root.RunFrame();
        Assert.Equal(0, store.TrendQuickDays.Value);
        AssertActiveChip(root, "全部");

        int[] daySeq = [90, 30, 7, 1, 0];
        string[] labels = ["近 90 天", "近 30 天", "近 7 天", "近 1 天", "全部"];

        // (1) Store 连续 5 次快捷区间调用耗时（排除首次来源构建）。
        var swStore = Stopwatch.StartNew();
        foreach (int days in daySeq) store.TrendQuickRange(days);
        swStore.Stop();
        Assert.Equal(0, store.TrendQuickDays.Value);

        // 再切回「全部」状态，准备真实 UI 点击序列。
        root.RunFrame();
        AssertActiveChip(root, "全部");

        // (2) 真实无头 UI 点击（DispatchClick + 一帧渲染）耗时，并逐帧校验选中态与聚合结果。
        var log = new StringBuilder();
        var swUi = Stopwatch.StartNew();
        for (int i = 0; i < labels.Length; i++)
        {
            var chip = QuickChip(root, labels[i]);
            var swClick = Stopwatch.StartNew();
            Assert.True(root.Input.DispatchClick(chip), $"点击「{labels[i]}」失败");
            root.RunFrame();
            swClick.Stop();

            Assert.Equal(daySeq[i], store.TrendQuickDays.Value);
            AssertActiveChip(root, labels[i]);

            var tr = store.TrendResult.Value;
            Assert.True(tr.HasData);
            Assert.Equal(i == 0 || i == 4, !tr.IsZoomed);
            if (i == 0)
            {
                // 120k 分钟 = 约 83 天，近 90 天覆盖全部数据：窗口不缩放但仍选中近 90 天。
                Assert.False(tr.IsZoomed);
                Assert.Equal(TimeGrain.Day, tr.EffectiveGrain);
                Assert.InRange(tr.PointCount, 80, 86);
            }
            else if (i == 1)
            {
                Assert.True(tr.IsZoomed);
                Assert.Equal(TimeGrain.Hour, tr.EffectiveGrain);
                Assert.InRange(tr.PointCount, 715, 735);
            }
            else if (i == 2)
            {
                Assert.True(tr.IsZoomed);
                Assert.Equal(TimeGrain.Hour, tr.EffectiveGrain);
                Assert.InRange(tr.PointCount, 165, 175);
            }
            else if (i == 3)
            {
                Assert.True(tr.IsZoomed);
                Assert.Equal(TimeGrain.Minute, tr.EffectiveGrain);
                Assert.InRange(tr.PointCount, 1435, 1450);
            }
            else
            {
                Assert.Equal(TimeGrain.Day, tr.EffectiveGrain);
                Assert.InRange(tr.PointCount, 80, 86);
            }
            log.AppendLine($"{labels[i]}: {swClick.Elapsed.TotalMilliseconds:0.0} ms · {tr.EffectiveGrain} · {tr.PointCount} 点 · {store.TrendPerf.Value}");
        }
        swUi.Stop();

        Assert.True(swStore.Elapsed.TotalMilliseconds < 800d,
            $"120k 行数据 5 次 TrendQuickRange 总耗时 {swStore.Elapsed.TotalMilliseconds:0.0} ms，超过 800 ms 门限。\n{log}");
        Assert.True(swUi.Elapsed.TotalMilliseconds < 1200d,
            $"120k 行数据 5 次快捷区间 UI 点击 + 渲染总耗时 {swUi.Elapsed.TotalMilliseconds:0.0} ms，超过 1200 ms 门限。\n{log}");
    }
}
