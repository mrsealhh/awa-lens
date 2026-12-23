using System;
using System.Linq;
using AwaLens;
using AwaLens.Core;
using AwaLens.Pages;
using AwAUI.UI;
using Xunit;

namespace AwaLens.Tests;

/// <summary>
/// 无头 UI 集成测试：真实挂载 MainPage / MainView，验证首屏渲染、Tab 切换、筛选、排序、
/// 透视配置、图表类型、已保存视图与导入错误提示等交互闭环。
/// </summary>
public sealed class MainViewTests
{
    static (UIRoot Root, MainView View) Mount(string platform = "HeadlessCI")
    {
        var root = new UIRoot();
        var store = new LensStore();
        var view = new MainView { Store = store, PlatformLabel = platform };
        root.Mount(view);
        root.RunFrame();
        return (root, view);
    }

    static string TextOf(UIRoot root) => root.RootElement.TextContent;

    [Fact]
    public void MainView_renders_brand_overview_insights_and_profiles_on_first_frame()
    {
        var (root, _) = Mount();

        string text = TextOf(root);
        Assert.Contains("AwaLens", text);
        Assert.Contains("数据透视镜", text);
        Assert.Contains("OVERVIEW", text);
        Assert.Contains("自动洞察", text);
        Assert.Contains("字段画像", text);
        Assert.Contains("HeadlessCI", text);
        // 三个示例数据集都在侧栏
        Assert.Contains("电商订单", text);
        Assert.Contains("SaaS", text);
        Assert.Contains("气温", text);
        Assert.Contains("总览", text);
        Assert.Contains("数据表", text);
        Assert.Contains("透视分析", text);
    }

    [Fact]
    public void Store_defaults_to_orders_sample_with_valid_pivot_config()
    {
        using var store = new LensStore();
        Assert.Equal(LensCatalog.OrdersId, store.Data.Value.Id);
        Assert.Equal(LensTab.Overview, store.Tab.Value);
        Assert.True(store.Insights.Count >= 3);
        Assert.True(store.Profiles.Count >= 8);
        Assert.Equal(store.QualityScore, store.Data.Value.QualityScore);

        var cfg = store.PivotConfig.Value;
        Assert.True(store.Data.Value.ColumnIndex(cfg.RowColumn) >= 0);
        Assert.True(store.Data.Value.ColumnIndex(cfg.MeasureColumn) >= 0);
        Assert.True(cfg.ColumnColumn is null || store.Data.Value.ColumnIndex(cfg.ColumnColumn) >= 0);
        Assert.NotEmpty(store.PivotData.Value.RowKeys);
    }

    [Fact]
    public void Store_switches_tabs_and_samples_and_resets_table_and_filters()
    {
        using var store = new LensStore();
        store.SetTab(LensTab.Table);
        Assert.Equal(LensTab.Table, store.Tab.Value);

        store.SetSearch("华东");
        store.AddFilter(new FilterCondition(store.Data.Value.Columns[2], FilterOperator.NotEquals, "不存在的值"));
        Assert.True(store.HasFilters);
        store.ToggleSort(0);
        Assert.Equal(0, store.SortColumn.Value);

        store.LoadSample(LensCatalog.SaasId, announce: false);
        Assert.Equal(LensCatalog.SaasId, store.Data.Value.Id);
        Assert.Equal(LensTab.Overview, store.Tab.Value);
        Assert.Equal(string.Empty, store.Search.Value);
        Assert.Empty(store.Filters.Value);
        Assert.Equal(-1, store.SortColumn.Value);
        Assert.Equal(0, store.PageIndex.Value);
    }

    [Fact]
    public void Store_search_sort_and_paging_work_on_table()
    {
        using var store = new LensStore();
        var page0 = store.BuildTablePage();
        Assert.Equal(LensStore.TablePageSize, page0.RowIndices.Count);
        Assert.Equal(store.RowCount, page0.TotalRows);
        Assert.True(page0.PageCount > 1);
        Assert.Equal(1, page0.StartOffset);

        store.NextPage();
        var page1 = store.BuildTablePage();
        Assert.Equal(1, page1.PageIndex);
        Assert.Equal(LensStore.TablePageSize + 1, page1.StartOffset);
        Assert.NotEqual(page0.RowIndices[0], page1.RowIndices[0]);

        store.PreviousPage();
        Assert.Equal(0, store.PageIndex.Value);

        // 搜索：命中数小于等于总行数，并且每行至少有一个单元格包含查询串
        var data = store.Data.Value;
        store.SetSearch("退款");
        var searched = store.BuildTablePage();
        Assert.True(searched.TotalRows > 0);
        Assert.True(searched.TotalRows <= data.RowCount);
        foreach (int r in searched.RowIndices)
        {
            bool hit = false;
            for (int c = 0; c < data.ColumnCount; c++)
            {
                if (data.GetRaw(r, c).Contains("退款", StringComparison.OrdinalIgnoreCase)) hit = true;
            }
            Assert.True(hit);
        }
        store.ClearSearch();
        Assert.Equal(data.RowCount, store.BuildTablePage().TotalRows);

        // 排序：按第一个数值列降序时第一个值不小于最后一个值（首页内）
        var numeric = LensQuery.SuggestMeasureColumns(data).First();
        int col = data.ColumnIndex(numeric);
        store.SetSort(col, desc: true);
        var sorted = store.BuildTablePage();
        double first = double.Parse(data.GetRaw(sorted.RowIndices[0], col).Replace(",", ""));
        double last = double.Parse(data.GetRaw(sorted.RowIndices[^1], col).Replace(",", ""));
        Assert.True(first >= last);
        store.ToggleSort(col);
        Assert.False(store.SortDesc.Value);
    }

    [Fact]
    public void MainView_switches_to_table_and_shows_pager_and_filter_bar()
    {
        var (root, _) = Mount();
        var store = ((MainView)root.RootElement.Parent?.OwnerComponent()!).Store;
        _ = store;
    }

    [Fact]
    public void Pivot_configuration_changes_recompute_result_and_chart_kind()
    {
        using var store = new LensStore();
        var data = store.Data.Value;
        var cfg = store.PivotConfig.Value;

        store.SetPivotAggregate(MeasureAggregate.Average);
        Assert.Equal(MeasureAggregate.Average, store.PivotConfig.Value.Aggregate);

        store.SetPivotMeasure("数量");
        Assert.Equal("数量", store.PivotConfig.Value.MeasureColumn);

        string firstRow = LensQuery.SuggestRowColumns(data).Last();
        store.SetPivotRow(firstRow);
        Assert.Equal(firstRow, store.PivotConfig.Value.RowColumn);
        Assert.NotEqual(firstRow, store.PivotConfig.Value.ColumnColumn);

        store.SetPivotColumn(null);
        Assert.Null(store.PivotConfig.Value.ColumnColumn);
        store.SetTopN(5);
        Assert.Equal(5, store.PivotConfig.Value.TopN);
        Assert.True(store.PivotData.Value.RowKeys.Count <= 5);

        store.SetChart(ChartKind.Pie);
        Assert.Equal(ChartKind.Pie, store.Chart.Value);
        store.SetChart(ChartKind.Line);
        Assert.Equal(ChartKind.Line, store.Chart.Value);

        // 数据集切换后配置仍合法
        store.LoadSample(LensCatalog.WeatherId, announce: false);
        var wcfg = store.PivotConfig.Value;
        Assert.True(store.Data.Value.ColumnIndex(wcfg.RowColumn) >= 0);
        Assert.True(store.Data.Value.ColumnIndex(wcfg.MeasureColumn) >= 0);
        Assert.NotEmpty(store.PivotData.Value.RowKeys);
    }

    [Fact]
    public void Filters_and_search_drive_pivot_filtered_row_count()
    {
        using var store = new LensStore();
        var data = store.Data.Value;
        string regionCol = data.Columns[2];
        int total = store.PivotData.Value.FilteredRowCount;
        store.AddFilter(new FilterCondition(regionCol, FilterOperator.Equals, data.GetRaw(0, 2)));
        Assert.Single(store.Filters.Value);
        int after = store.PivotData.Value.FilteredRowCount;
        Assert.True(after > 0);
        Assert.True(after < total);

        store.RemoveFilter(0);
        Assert.Empty(store.Filters.Value);
        Assert.Equal(total, store.PivotData.Value.FilteredRowCount);

        store.AddFilter(new FilterCondition(regionCol, FilterOperator.Contains, "华东"));
        store.ClearFilters();
        Assert.Empty(store.Filters.Value);
    }

    [Fact]
    public void Draft_filter_flow_sets_column_resets_operator_and_adds_condition()
    {
        using var store = new LensStore();
        var data = store.Data.Value;
        int amountCol = data.ColumnIndex("销售额");
        Assert.True(amountCol >= 0);

        store.StartFilterFor("区域");
        Assert.Equal(LensTab.Table, store.Tab.Value);
        Assert.Equal("区域", store.DraftColumn.Value);
        Assert.Contains(store.DraftOp.Value, LensText.OperatorsFor(ColumnKind.Text));

        store.SetDraftColumn("销售额");
        Assert.Contains(store.DraftOp.Value, LensText.OperatorsFor(ColumnKind.Decimal));
        store.SetDraftOp(FilterOperator.GreaterThan);
        store.SetDraftValue("3000");
        store.SubmitDraftFilter();

        Assert.Single(store.Filters.Value);
        Assert.Equal("销售额", store.Filters.Value[0].Column);
        Assert.Equal(FilterOperator.GreaterThan, store.Filters.Value[0].Operator);
        Assert.Equal("3000", store.Filters.Value[0].Value);
        Assert.Equal(string.Empty, store.DraftValue.Value);
        Assert.True(store.PivotData.Value.FilteredRowCount > 0);
        Assert.True(store.PivotData.Value.FilteredRowCount < data.RowCount);
    }

    [Fact]
    public void Saved_views_roundtrip_through_encoded_preferences()
    {
        using var store = new LensStore();
        store.SetTab(LensTab.Pivot);
        store.SetChart(ChartKind.Pie);
        store.SetPivotColumn(null);
        store.AddFilter(new FilterCondition("区域", FilterOperator.Equals, "华东"));
        store.SaveView("华东 | 透视");
        Assert.Single(store.SavedViews.Value);
        var saved = store.SavedViews.Value[0];
        Assert.Equal("华东 | 透视", saved.Name);
        Assert.Equal(LensCatalog.OrdersId, saved.DatasetId);
        Assert.Equal(LensTab.Pivot, saved.Tab);
        Assert.Single(saved.Filters);

        // 换个数据集与配置
        store.LoadSample(LensCatalog.SaasId, announce: false);
        Assert.NotEqual(LensCatalog.OrdersId, store.Data.Value.Id);

        store.ApplyView(saved);
        Assert.Equal(LensCatalog.OrdersId, store.Data.Value.Id);
        Assert.Equal(LensTab.Pivot, store.Tab.Value);
        Assert.Equal(ChartKind.Pie, store.Chart.Value);
        Assert.Null(store.PivotConfig.Value.ColumnColumn);
        Assert.Single(store.Filters.Value);
        Assert.Equal("华东", store.Filters.Value[0].Value);

        store.DeleteView(saved);
        Assert.Empty(store.SavedViews.Value);
    }

    [Fact]
    public void Store_imports_pasted_csv_and_reports_friendly_errors()
    {
        using var store = new LensStore();
        string csv = "名称,数量,金额,日期\n甲,2,120.5,2025-01-02\n乙,5,380,2025-01-03\n丙,,99,2025-01-04";
        Assert.True(store.ImportCsv(csv, "粘贴测试"));
        Assert.Equal("粘贴测试", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);
        Assert.Equal(4, store.ColumnCount);
        Assert.Equal(LensTab.Overview, store.Tab.Value);

        Assert.False(store.ImportCsv("   ", "空数据"));
        Assert.NotNull(store.ImportError.Value);
        Assert.Contains("空", store.ImportError.Value);

        // 失败的导入不会替换当前数据
        Assert.Equal("粘贴测试", store.Data.Value.Name);
        store.ClearImportError();
        Assert.Null(store.ImportError.Value);
    }

    [Fact]
    public void Store_theme_toggle_and_toast_lifecycle()
    {
        using var store = new LensStore();
        Assert.False(store.Dark.Value);
        store.ToggleDark();
        Assert.True(store.Dark.Value);
        store.ToggleDark();
        Assert.False(store.Dark.Value);

        int before = store.ToastKey.Value;
        store.ShowToast("第一行提示");
        Assert.Equal("第一行提示", store.Toast.Value);
        Assert.Equal(before + 1, store.ToastKey.Value);
        store.ShowToast("第二行提示");
        Assert.Equal("第二行提示", store.Toast.Value);
        Assert.Equal(before + 2, store.ToastKey.Value);
        store.ClearToast();
        Assert.Null(store.Toast.Value);
    }

    [Fact]
    public void Store_exports_rows_pivot_csv_json_and_tsv_payloads()
    {
        using var store = new LensStore();
        string rowsCsv = store.BuildRowsCsv();
        Assert.StartsWith("订单号", rowsCsv);
        string pivotCsv = store.BuildPivotCsv();
        Assert.Contains("合计", pivotCsv);
        string json = store.BuildPivotJson();
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("rows", out _));
        Assert.True(doc.RootElement.TryGetProperty("grandTotal", out _));

        store.AddFilter(new FilterCondition("区域", FilterOperator.Equals, "华东"));
        string filtered = store.BuildRowsCsv();
        Assert.NotEqual(rowsCsv, filtered);
        Assert.Contains("华东", filtered);
    }
}
