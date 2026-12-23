using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AwaLens;
using AwaLens.Core;
using AwaLens.Pages;
using AwAUI;
using AwAUI.UI;
using Xunit;

namespace AwaLens.Tests;

/// <summary>超大样本自适应：字段画像上限、查看全部、透视列折叠、图表系列 / 分类上限与滚动容器。</summary>
public sealed class AdaptiveTests
{
    static (UIRoot Root, MainView View) Mount(LensStore store)
    {
        var root = new UIRoot();
        var view = new MainView { Store = store, PlatformLabel = "HeadlessCI" };
        root.Mount(view);
        root.RunFrame();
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

    static string WideCsv(int columns, int rows)
    {
        var sb = new StringBuilder();
        sb.Append("行号");
        for (int c = 1; c <= columns; c++) sb.Append(",指标").Append(c);
        sb.Append('\n');
        for (int r = 1; r <= rows; r++)
        {
            sb.Append(r);
            for (int c = 1; c <= columns; c++) sb.Append(',').Append(r * c + (r % 7));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    static string PivotCsv(int regions, int stores)
    {
        var sb = new StringBuilder();
        sb.Append("区域,门店,金额\n");
        for (int r = 1; r <= regions; r++)
        {
            for (int s = 1; s <= stores; s++)
            {
                int amount = (regions - r + 1) * 100 + (stores - s + 1) * 7 + (r * s) % 11;
                sb.Append('R').Append(r.ToString("00")).Append(",S").Append(s.ToString("00")).Append(',').Append(amount).Append('\n');
            }
        }
        return sb.ToString();
    }

    [Fact]
    public void Overview_caps_profile_cards_and_loads_more_with_scroll_container()
    {
        var (root, _) = Mount(new LensStore());
        // 默认示例 12 列 ≤ 15：全部展示，不出现查看更多
        Assert.Equal(12, FindAllByClass(root.RootElement, "profile-card").Count);
        Assert.Null(FindByClass(root.RootElement, "profile-more"));
        Assert.NotNull(FindByClass(root.RootElement, "profile-scroll"));

        using var store = new LensStore();
        Assert.True(store.ImportCsv(WideCsv(50, 12), "宽表 51 列"));
        var (wideRoot, _) = Mount(store);
        Assert.Equal(15, FindAllByClass(wideRoot.RootElement, "profile-card").Count);
        var scroll = FindByClass(wideRoot.RootElement, "profile-scroll");
        Assert.NotNull(scroll);
        var moreBox = FindByClass(wideRoot.RootElement, "profile-more");
        Assert.NotNull(moreBox);
        Assert.Contains("已显示 15 / 51 列", moreBox!.TextContent);

        // 每次 +15，直到全部 51 列
        foreach (int expected in new[] { 30, 45, 51 })
        {
            var more = FindAllByClass(wideRoot.RootElement, "btn").FirstOrDefault(b => b.TextContent.Contains("再显示"));
            Assert.NotNull(more);
            Click(wideRoot, more!);
            Assert.Equal(expected, FindAllByClass(wideRoot.RootElement, "profile-card").Count);
        }
        Assert.Equal(51, FindAllByClass(wideRoot.RootElement, "profile-card").Count);
        var fullBox = FindByClass(wideRoot.RootElement, "profile-more");
        Assert.NotNull(fullBox);
        Assert.Contains("已显示 51 / 51 列", fullBox!.TextContent);
        Assert.DoesNotContain("再显示", fullBox.TextContent);

        var collapse = FindAllByClass(wideRoot.RootElement, "btn").FirstOrDefault(b => b.TextContent.Contains("收起字段画像"));
        Assert.NotNull(collapse);
        Click(wideRoot, collapse!);
        Assert.Equal(15, FindAllByClass(wideRoot.RootElement, "profile-card").Count);

        // 超过 60 列：最多渲染 60 张画像并给出说明
        using var huge = new LensStore();
        Assert.True(huge.ImportCsv(WideCsv(70, 8), "巨型宽表 71 列"));
        var (hugeRoot, _) = Mount(huge);
        Assert.Equal(15, FindAllByClass(hugeRoot.RootElement, "profile-card").Count);
        var hugeNote = FindByClass(hugeRoot.RootElement, "profile-more");
        Assert.NotNull(hugeNote);
        Assert.Contains("共 71 列 · 已按超大样本优化，最多渲染前 60 列画像", hugeNote!.TextContent);
        for (int i = 0; i < 5; i++)
        {
            var more = FindAllByClass(hugeRoot.RootElement, "btn").FirstOrDefault(b => b.TextContent.Contains("再显示"));
            if (more is not null) Click(hugeRoot, more);
        }
        Assert.Equal(60, FindAllByClass(hugeRoot.RootElement, "profile-card").Count);
        var hugeNote60 = FindByClass(hugeRoot.RootElement, "profile-more");
        Assert.NotNull(hugeNote60);
        Assert.Contains("最多渲染前 60 列画像", hugeNote60!.TextContent);
        Assert.DoesNotContain("再显示", hugeNote60.TextContent);

        // 切换回小数据集不会残留旧上限 / 不再显示更多
        var sample = FindAllByClass(hugeRoot.RootElement, "sample-row").FirstOrDefault(s => s.TextContent.Contains("电商订单"));
        Assert.NotNull(sample);
        Click(hugeRoot, sample!);
        Assert.Equal(12, FindAllByClass(hugeRoot.RootElement, "profile-card").Count);
        Assert.Null(FindByClass(hugeRoot.RootElement, "profile-more"));
    }

    [Fact]
    public void Table_page_renders_inside_scroll_container_with_50_rows()
    {
        var sb = new StringBuilder("序号,分数,分组\n");
        for (int i = 1; i <= 120; i++) sb.Append(i).Append(',').Append(i * 3 % 17).Append(",G").Append(i % 5).Append('\n');
        using var store = new LensStore();
        Assert.True(store.ImportCsv(sb.ToString(), "分页表"));
        store.SetTab(LensTab.Table);
        var (root, _) = Mount(store);
        Assert.NotNull(FindByClass(root.RootElement, "table-scroll"));
        Assert.Equal(LensStore.TablePageSize, FindAllByClass(root.RootElement, "dt-row").Count);
        Assert.Contains("1–50", root.RootElement.TextContent);
    }

    [Fact]
    public void Pivot_caps_columns_and_chart_elements_with_clear_notes()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(PivotCsv(15, 30), "多门店"));
        store.SetPivotRow("区域");
        store.SetPivotColumn("门店");
        store.SetPivotMeasure("金额");
        store.SetPivotAggregate(MeasureAggregate.Sum);
        store.SetTopN(20);
        var pv = store.PivotData.Value;
        // Core 上限 24 列，其余 6 列折叠；行保留全部 15 组
        Assert.Equal(24, pv.ColumnKeys.Count);
        Assert.Equal(6, pv.TruncatedColumns);
        Assert.Equal(15, pv.RowKeys.Count);

        store.SetChart(ChartKind.Bar);
        store.SetTab(LensTab.Pivot);
        var (root, _) = Mount(store);
        Assert.NotNull(FindByClass(root.RootElement, "pivot-scroll"));
        string text = root.RootElement.TextContent;
        Assert.Contains("列维度仅显示前 24 列", text);
        Assert.Contains("其余 6 列已折叠", text);
        Assert.Contains("图表仅展示前 12 个分类", text);
        Assert.Contains("图表仅展示前 8 个系列", text);
        // 透视表仍渲染全部 15 行 + 表头 + 合计行 = 17 行
        Assert.Equal(17, FindAllByClass(root.RootElement, "pv-row").Count);

        // 环形图：超过 8 个正值分类时合并为「其他」
        store.SetChart(ChartKind.Pie);
        root.RunFrame();
        root.RunFrame();
        text = root.RootElement.TextContent;
        Assert.Contains("合并为「其他」", text);
        Assert.Contains("其余 7 项已合并为「其他」", text);
    }

    [Fact]
    public void Pivot_column_exactly_at_cap_is_not_marked_truncated()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(PivotCsv(3, 24), "刚好 24 列"));
        store.SetPivotRow("区域");
        store.SetPivotColumn("门店");
        store.SetPivotMeasure("金额");
        store.SetTab(LensTab.Pivot);
        var pv = store.PivotData.Value;
        Assert.Equal(24, pv.ColumnKeys.Count);
        Assert.Equal(0, pv.TruncatedColumns);
        var (root, _) = Mount(store);
        Assert.DoesNotContain("列维度仅显示前", root.RootElement.TextContent);
        Assert.Contains("图表仅展示前 8 个系列（共 24 个）", root.RootElement.TextContent);
    }

    [Fact]
    public void Trend_uses_scroll_containers_for_similarity_cards_and_metric_chips()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);
        var (root, _) = Mount(store);
        Assert.NotNull(FindByClass(root.RootElement, "sim-scroll"));
        Assert.NotNull(FindByClass(root.RootElement, "metric-chips"));
        Assert.True(FindAllByClass(root.RootElement, "sim-card").Count >= 1);
        // 指标芯片全部在横向滚动容器中
        Assert.True(FindAllByClass(root.RootElement, "metric-chip").Count >= 2);
    }

    [Fact]
    public void Filter_chips_live_in_bounded_scroll_area()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.OrdersId, announce: false);
        store.AddFilter(new FilterCondition("区域", FilterOperator.Equals, "华东"));
        store.AddFilter(new FilterCondition("城市", FilterOperator.Equals, "上海"));
        store.SetTab(LensTab.Table);
        var (root, _) = Mount(store);
        Assert.NotNull(FindByClass(root.RootElement, "filter-chips"));
        Assert.True(FindAllByClass(root.RootElement, "filter-chip").Count >= 2);
    }
}
