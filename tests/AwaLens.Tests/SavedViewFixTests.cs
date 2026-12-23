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

/// <summary>导入数据集保存视图的恢复（内存缓存 / 唯一 ID / 旧版 custom 兼容 / 筛选草稿重置）。</summary>
public sealed class SavedViewFixTests
{
    const string CsvA = "订单号,城市,金额,日期\nA001,上海,120,2025-01-02\nA002,北京,80,2025-01-03\nA003,上海,200,2025-01-04";
    const string CsvB = "商品,类别,数量\n笔,文具,3\n本子,文具,5\n尺子,文具,2";

    static SavedView ViewByName(LensStore store, string name)
        => store.SavedViews.Value.First(v => v.Name == name);

    static (UIRoot Root, MainView View) Mount(LensStore store)
    {
        var root = new UIRoot();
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
    public void Imported_dataset_view_restores_cached_dataset_after_switching_to_sample()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(CsvA, "A 数据"));
        string importedId = store.Data.Value.Id;
        Assert.StartsWith("custom", importedId);
        Assert.NotEqual("custom", importedId);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);

        store.SetTab(LensTab.Pivot);
        store.SetPivotRow("城市");
        store.SetPivotMeasure("金额");
        store.SetPivotAggregate(MeasureAggregate.Sum);
        store.SetChart(ChartKind.Pie);
        store.AddFilter(new FilterCondition("城市", FilterOperator.Contains, "上"));
        store.SaveView("A 视图");

        var saved = ViewByName(store, "A 视图");
        Assert.StartsWith("custom", saved.DatasetId);
        Assert.NotEqual("custom", saved.DatasetId);
        Assert.Equal(importedId, saved.DatasetId);
        Assert.Equal("城市", saved.RowColumn);
        Assert.Equal("金额", saved.MeasureColumn);
        Assert.Equal(MeasureAggregate.Sum, saved.Aggregate);
        Assert.Equal(LensTab.Pivot, saved.Tab);

        store.LoadSample(LensCatalog.OrdersId, announce: false);
        Assert.Equal(LensCatalog.OrdersId, store.Data.Value.Id);
        Assert.Equal(LensTab.Overview, store.Tab.Value);

        store.ApplyView(saved);
        Assert.Equal(importedId, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(3, store.Data.Value.RowCount);
        Assert.True(store.Data.Value.ColumnIndex("金额") >= 0);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal(ChartKind.Pie, store.Chart.Value);
        Assert.Equal("城市", store.PivotConfig.Value.RowColumn);
        Assert.Equal("金额", store.PivotConfig.Value.MeasureColumn);
        Assert.Equal(MeasureAggregate.Sum, store.PivotConfig.Value.Aggregate);
        Assert.Single(store.Filters.Value);
        Assert.Equal("城市", store.Filters.Value[0].Column);
        Assert.Contains("已应用", store.Toast.Value);
        Assert.DoesNotContain("不匹配", store.Toast.Value ?? string.Empty);
    }

    [Fact]
    public void Multiple_imported_datasets_keep_unique_ids_and_restore_independently()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(CsvA, "A 数据"));
        string idA = store.Data.Value.Id;
        store.SetTab(LensTab.Pivot);
        store.SetPivotRow("城市");
        store.SetPivotMeasure("金额");
        store.SaveView("A 视图");

        Assert.True(store.ImportCsv(CsvB, "B 数据"));
        string idB = store.Data.Value.Id;
        Assert.StartsWith("custom", idB);
        Assert.NotEqual("custom", idB);
        Assert.NotEqual(idA, idB);
        Assert.Equal("B 数据", store.Data.Value.Name);

        store.SetTab(LensTab.Table);
        store.SetPivotRow("类别");
        store.SetPivotMeasure("数量");
        store.SaveView("B 视图");

        var savedA = ViewByName(store, "A 视图");
        var savedB = ViewByName(store, "B 视图");
        Assert.Equal(idA, savedA.DatasetId);
        Assert.Equal(idB, savedB.DatasetId);

        store.LoadSample(LensCatalog.WeatherId, announce: false);
        store.ApplyView(savedA);
        Assert.Equal(idA, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal("城市", store.PivotConfig.Value.RowColumn);

        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.ApplyView(savedB);
        Assert.Equal(idB, store.Data.Value.Id);
        Assert.Equal("B 数据", store.Data.Value.Name);
        Assert.Equal(LensTab.Table, store.Tab.Value);
        Assert.Equal("类别", store.PivotConfig.Value.RowColumn);
        Assert.Equal("数量", store.PivotConfig.Value.MeasureColumn);

        store.LoadSample(LensCatalog.OrdersId, announce: false);
        store.ApplyView(savedA);
        Assert.Equal(idA, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal("金额", store.PivotConfig.Value.MeasureColumn);
        Assert.Contains("已应用", store.Toast.Value);
    }

    [Fact]
    public void Legacy_custom_view_applies_on_current_import_and_rejects_on_sample()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(CsvA, "A 数据"));
        string importedId = store.Data.Value.Id;

        var legacy = new SavedView("旧视图", "custom", LensTab.Pivot, ChartKind.Pie, "城市", null, "金额",
            MeasureAggregate.Sum, DateGrain.None, DateGrain.None, Array.Empty<FilterCondition>());
        store.ApplyView(legacy);
        Assert.Equal(importedId, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal(ChartKind.Pie, store.Chart.Value);
        Assert.Equal("城市", store.PivotConfig.Value.RowColumn);
        Assert.Equal("金额", store.PivotConfig.Value.MeasureColumn);
        Assert.Contains("已应用", store.Toast.Value);

        var badColumns = legacy with { Name = "坏视图", RowColumn = "不存在的列" };
        store.ApplyView(badColumns);
        Assert.Equal(importedId, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal("城市", store.PivotConfig.Value.RowColumn);
        Assert.Contains("列与当前数据集不匹配", store.Toast.Value);
        Assert.Contains("坏视图", store.Toast.Value);

        store.LoadSample(LensCatalog.WeatherId, announce: false);
        store.SetTab(LensTab.Table);
        string sampleId = store.Data.Value.Id;
        int filtersBefore = store.Filters.Value.Count;

        store.ApplyView(legacy);
        Assert.Equal(sampleId, store.Data.Value.Id);
        Assert.Equal(LensCatalog.WeatherId, store.Data.Value.Id);
        Assert.Equal(LensTab.Table, store.Tab.Value);
        Assert.Equal(filtersBefore, store.Filters.Value.Count);
        Assert.Contains("不在当前会话", store.Toast.Value);
        Assert.Contains("重新导入", store.Toast.Value);
        Assert.NotEqual("该视图与当前数据集不匹配", store.Toast.Value);
        Assert.DoesNotContain("已应用", store.Toast.Value);
    }

    [Fact]
    public void Sample_view_switching_restores_sample_dataset_and_tab()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.WeatherId, announce: false);
        store.SetTab(LensTab.Pivot);
        store.SetChart(ChartKind.Line);
        store.SaveView("天气视图");
        var saved = ViewByName(store, "天气视图");
        Assert.Equal(LensCatalog.WeatherId, saved.DatasetId);
        Assert.Equal(LensTab.Pivot, saved.Tab);

        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Table);
        Assert.Equal(LensCatalog.LiveId, store.Data.Value.Id);

        store.ApplyView(saved);
        Assert.Equal(LensCatalog.WeatherId, store.Data.Value.Id);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal(ChartKind.Line, store.Chart.Value);
        Assert.Contains("已应用", store.Toast.Value);
        Assert.DoesNotContain("不匹配", store.Toast.Value ?? string.Empty);
    }

    [Fact]
    public void Switching_dataset_resets_stale_filter_draft_state()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.OrdersId, announce: false);
        store.SetDraftColumn("销售额");
        store.SetDraftValue("3000");
        Assert.Equal("销售额", store.DraftColumn.Value);

        store.LoadSample(LensCatalog.WeatherId, announce: false);
        Assert.Equal(string.Empty, store.DraftColumn.Value);
        Assert.Equal(string.Empty, store.DraftValue.Value);
        Assert.Equal(FilterOperator.Equals, store.DraftOp.Value);
        Assert.NotEqual("销售额", store.DraftColumn.Value);

        // 从已保存导入视图恢复数据集时同样清理草稿
        Assert.True(store.ImportCsv(CsvA, "A 数据"));
        store.SetTab(LensTab.Pivot);
        store.SaveView("A 视图");
        var saved = ViewByName(store, "A 视图");

        store.LoadSample(LensCatalog.OrdersId, announce: false);
        store.SetDraftColumn("区域");
        store.SetDraftOp(FilterOperator.Contains);
        store.SetDraftValue("华东");
        Assert.Equal("区域", store.DraftColumn.Value);

        store.ApplyView(saved);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(string.Empty, store.DraftColumn.Value);
        Assert.Equal(string.Empty, store.DraftValue.Value);
        Assert.Equal(FilterOperator.Equals, store.DraftOp.Value);
        Assert.NotEqual("区域", store.DraftColumn.Value);
    }

    [Fact]
    public void Clicking_saved_view_in_sidebar_restores_cached_imported_dataset()
    {
        using var store = new LensStore();
        Assert.True(store.ImportCsv(CsvA, "A 数据"));
        string importedId = store.Data.Value.Id;
        store.SetTab(LensTab.Pivot);
        store.SetPivotRow("城市");
        store.SetPivotMeasure("金额");
        store.SaveView("A 视图");

        store.LoadSample(LensCatalog.WeatherId, announce: false);
        Assert.Equal(LensCatalog.WeatherId, store.Data.Value.Id);

        var (root, _) = Mount(store);
        var main = FindAllByClass(root.RootElement, "view-main").FirstOrDefault(e => e.TextContent.Contains("A 视图"));
        Assert.NotNull(main);
        Click(root, main!);

        Assert.Equal(importedId, store.Data.Value.Id);
        Assert.Equal("A 数据", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal("城市", store.PivotConfig.Value.RowColumn);
        Assert.Equal("金额", store.PivotConfig.Value.MeasureColumn);
        Assert.Contains("已应用", store.Toast.Value);
        Assert.DoesNotContain("不匹配", store.Toast.Value ?? string.Empty);
        Assert.Contains("A 数据", root.RootElement.TextContent);
    }
}
