using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwaLens;
using AwaLens.Core;
using AwaLens.Pages;
using AwaLens.Updates;
using AwAUI;
using AwAUI.UI;
using Xunit;

namespace AwaLens.Tests;

/// <summary>v1.2 产品化：保存视图（含趋势配置）、数据入口、性能指标、关于与更新（Star 推广 / 更新弹窗）。</summary>
public sealed class ProductTests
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
    public void Perf_metrics_recorded_after_construct_import_and_pivot()
    {
        using var store = new LensStore();
        Assert.Contains("解析", store.ParsePerf.Value);
        Assert.Contains("ms", store.ParsePerf.Value);
        Assert.Contains("计算", store.PivotPerf.Value);
        Assert.Contains("ms", store.PivotPerf.Value);
        Assert.Contains("计算", store.TrendPerf.Value);
        Assert.Contains("ms", store.TrendPerf.Value);

        string csv = "城市,销量,单价\n上海,10,3.5\n北京,20,4.2\n广州,15,2.8";
        Assert.True(store.ImportCsv(csv, "性能"));
        Assert.Contains("解析", store.ParsePerf.Value);
        Assert.Contains("ms", store.ParsePerf.Value);
    }

    [Fact]
    public void ImportBytes_accepts_csv_bytes_and_rejects_empty_or_oversize()
    {
        using var store = new LensStore();
        byte[] csv = Encoding.UTF8.GetBytes("城市,销量\n上海,10\n北京,20\n广州,15");
        Assert.True(store.ImportBytes(csv, "sales.csv", "字节导入"));
        Assert.Equal("字节导入", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);
        Assert.Equal(2, store.ColumnCount);
        Assert.Equal(LensTab.Overview, store.Tab.Value);
        Assert.Null(store.ImportError.Value);
        Assert.Contains("解析", store.ParsePerf.Value);
        Assert.NotNull(store.Toast.Value);
        Assert.Contains("CSV", store.Toast.Value);

        Assert.False(store.ImportBytes(Array.Empty<byte>(), "empty.csv", "空文件"));
        Assert.Contains("空", store.ImportError.Value);

        store.ClearImportError();
        byte[] huge = new byte[LensWorkbook.MaxBytes + 1];
        Assert.False(store.ImportBytes(huge, "huge.csv", "超大"));
        Assert.Contains("MB", store.ImportError.Value);
        // 失败的导入不会替换当前数据
        Assert.Equal("字节导入", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);
    }

    [Fact]
    public void ImportBytes_imports_real_xlsx_through_ui_store()
    {
        using var store = new LensStore();
        string fixture = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "demo.xlsx");
        Assert.True(System.IO.File.Exists(fixture), "xlsx fixture missing: " + fixture);
        byte[] bytes = System.IO.File.ReadAllBytes(fixture);
        Assert.Equal(WorkbookFormat.Xlsx, LensWorkbook.DetectFormat(bytes, "demo.xlsx"));

        Assert.True(store.ImportBytes(bytes, "demo.xlsx", "Excel 测试"));
        Assert.Equal("Excel 测试", store.Data.Value.Name);
        Assert.Equal(3, store.RowCount);
        Assert.Equal(6, store.ColumnCount);
        Assert.Equal("Excel", store.Data.Value.Info.Badge);
        Assert.Equal(LensTab.Overview, store.Tab.Value);
        Assert.Null(store.ImportError.Value);
        Assert.Contains("XLSX", store.Toast.Value);
        Assert.Contains("解析", store.ParsePerf.Value);
        Assert.Contains("ms", store.ParsePerf.Value);
        Assert.True(store.Insights.Count >= 1);
    }

    [Fact]
    public void Saved_view_captures_trend_config_and_restores_it()
    {
        using var store = new LensStore();
        store.LoadSample(LensCatalog.LiveId, announce: false);
        store.SetTab(LensTab.Trend);
        store.SetTrendMode(TrendKind.Periods);
        store.SetTrendAlign(PeriodAlignMode.Clock);
        store.SetTrendNormalize(SeriesNormalize.ZScore);
        store.TrendSetPeriodBound(0, true, "2025-06-18 10:00");
        store.TrendSetPeriodBound(0, false, "2025-06-18 23:59");
        store.AddFilter(new FilterCondition("促销标识", FilterOperator.Contains, "618"));
        Assert.True(store.TrendResult.Value.HasData);
        int beforePoints = store.TrendResult.Value.PointCount;

        store.SaveView("618 时段叠加");
        Assert.Single(store.SavedViews.Value);
        var saved = store.SavedViews.Value[0];
        Assert.NotNull(saved.Trend);
        Assert.Equal(TrendKind.Periods, saved.Trend!.Mode);
        Assert.Equal(TimeGrain.Auto, saved.Trend.Grain);
        Assert.Equal(SeriesNormalize.ZScore, saved.Trend.Normalize);
        Assert.Equal(PeriodAlignMode.Clock, saved.Trend.Align);
        Assert.Equal(2, saved.Trend.Periods.Count);
        Assert.Equal("2025-06-18 10:00", saved.Trend.Periods[0].StartText);

        // 切到另一个数据集与页签
        store.LoadSample(LensCatalog.OrdersId, announce: false);
        store.SetTab(LensTab.Table);
        store.ToggleDark();
        Assert.Equal(LensCatalog.OrdersId, store.Data.Value.Id);

        // 应用视图：恢复数据集、页签、筛选与趋势配置
        store.ApplyView(saved);
        Assert.Equal(LensCatalog.LiveId, store.Data.Value.Id);
        Assert.Equal(LensTab.Trend, store.Tab.Value);
        Assert.Equal(TrendKind.Periods, store.TrendMode.Value);
        Assert.Equal(PeriodAlignMode.Clock, store.TrendAlign.Value);
        Assert.Equal(SeriesNormalize.ZScore, store.TrendNormalize.Value);
        Assert.Equal("2025-06-18 10:00", store.TrendPeriods.Value[0].StartText);
        Assert.Single(store.Filters.Value);
        Assert.True(store.TrendResult.Value.HasData);
        Assert.Equal(beforePoints, store.TrendResult.Value.PointCount);
        Assert.Contains("同钟点", store.TrendResult.Value.Subtitle);

        store.DeleteView(saved);
        Assert.Empty(store.SavedViews.Value);
    }

    [Fact]
    public void Saved_view_from_overview_keeps_tab_and_can_be_reapplied()
    {
        using var store = new LensStore();
        store.SetTab(LensTab.Overview);
        store.SaveView("首页视图");
        Assert.Single(store.SavedViews.Value);
        Assert.Equal(LensTab.Overview, store.SavedViews.Value[0].Tab);
        Assert.Equal(TimeGrain.Auto, store.SavedViews.Value[0].Trend!.Grain);
        store.SetTab(LensTab.Pivot);
        store.ApplyView(store.SavedViews.Value[0]);
        Assert.Equal(LensTab.Overview, store.Tab.Value);
    }

    [Fact]
    public void Topbar_bookmark_opens_save_modal_from_any_tab_and_sidebar_shows_entry()
    {
        var (root, view) = Mount();
        var store = view.Store;

        var bookmark = FindByClass(root.RootElement, "topbar-save");
        Assert.NotNull(bookmark);
        Click(root, bookmark!);
        string text = root.RootElement.TextContent;
        Assert.Contains("保存当前视图", text);
        Assert.Contains("页签", text);
        Assert.Contains("视图名称", text);
        // 取消关闭
        var cancel = FindAllByClass(root.RootElement, "btn-ghost").FirstOrDefault(b => b.TextContent.Contains("取消"));
        Assert.NotNull(cancel);
        Click(root, cancel!);
        Assert.DoesNotContain("视图名称", root.RootElement.TextContent);

        // 空状态提示与侧栏 + 均可打开保存弹窗
        var sideEmpty = FindByClass(root.RootElement, "side-empty-click");
        Assert.NotNull(sideEmpty);
        Click(root, sideEmpty!);
        Assert.Contains("视图名称", root.RootElement.TextContent);
        var cancel2 = FindAllByClass(root.RootElement, "btn-ghost").FirstOrDefault(b => b.TextContent.Contains("取消"));
        Click(root, cancel2!);

        // 在总览页保存后出现在侧栏（名称生成）
        Click(root, bookmark!);
        var save = FindAllByClass(root.RootElement, "btn-primary").FirstOrDefault(b => b.TextContent.Contains("保存视图"));
        Assert.NotNull(save);
        Click(root, save!);
        Assert.Single(store.SavedViews.Value);
        Assert.Equal(LensTab.Overview, store.SavedViews.Value[0].Tab);
        Assert.Contains(store.SavedViews.Value[0].Name, root.RootElement.TextContent);
    }

    [Fact]
    public void Import_modal_mentions_excel_and_unified_file_picker()
    {
        var (root, _) = Mount();
        var importBtn = FindByClass(root.RootElement, "btn-block");
        Assert.NotNull(importBtn);
        Click(root, importBtn!);
        string text = root.RootElement.TextContent;
        Assert.Contains("导入 CSV / Excel 数据", text);
        Assert.Contains("选择文件（CSV / Excel）", text);
        Assert.Contains("XLSX / XLS", text);
        Assert.Contains("保留日期格式", text);
        Assert.Contains("16 MB / 20 万行", text);

        // 保存模态与更新入口在侧栏可见
        Assert.Contains("Star 支持", root.RootElement.TextContent);
        Assert.Contains("v1.2.0", root.RootElement.TextContent);
    }

    [Fact]
    public void Update_center_opens_without_service_and_explains_state()
    {
        UpdateHost.ResetForTests();
        var (root, _) = Mount();
        var version = FindByClass(root.RootElement, "version-btn");
        Assert.NotNull(version);
        Click(root, version!);
        string text = root.RootElement.TextContent;
        Assert.Contains("关于与更新", text);
        Assert.Contains("GitHub", text);
        Assert.Contains("Star 本项目", text);
        Assert.Contains("在线版", text);
        Assert.Contains("AwAUI 框架", text);
        Assert.Contains("检查更新", text);
        Assert.Contains("v1.2.0", text);
        Assert.Contains("GitHub 开源", text);

        var check = FindAllByClass(root.RootElement, "btn-outline").FirstOrDefault(b => b.TextContent.Contains("检查更新"));
        Assert.NotNull(check);
        Click(root, check!);
        Assert.Contains("更新服务未初始化", root.RootElement.TextContent);

        var close = FindAllByClass(root.RootElement, "btn-ghost").FirstOrDefault(b => b.TextContent.Trim() == "关闭");
        Assert.NotNull(close);
        Click(root, close!);
        Assert.DoesNotContain("Star 本项目", root.RootElement.TextContent);
    }

    [Fact]
    public void Update_center_checks_fake_github_release_and_skips_version()
    {
        var handler = new FakeGitHubHandler();
        var installer = new FakeInstaller();
        var svc = new UpdateService(installer, handler)
        {
            AutoCheckEnabled = false,
            InitialDelay = TimeSpan.FromHours(1),
        };
        UpdateHost.Configure(svc);
        try
        {
            var (root, _) = Mount();
            var version = FindByClass(root.RootElement, "version-btn");
            Assert.NotNull(version);
            Click(root, version!);

            var check = FindAllByClass(root.RootElement, "btn-outline").FirstOrDefault(b => b.TextContent.Contains("检查更新"));
            Assert.NotNull(check);
            Click(root, check!);
            root.RunFrame();

            string text = root.RootElement.TextContent;
            Assert.Contains("v9.9.9", text);
            Assert.Contains("Big update notes", text);
            Assert.Contains("下载并验证更新", text);
            Assert.Contains("跳过此版本", text);
            Assert.True(svc.Status.UpdateAvailable);
            Assert.Equal(UpdatePhase.Available, svc.Status.Phase);

            // 跳过此版本 → 持久化状态、按钮切换为取消跳过，不再提示可更新
            var skip = FindAllByClass(root.RootElement, "btn-ghost").FirstOrDefault(b => b.TextContent.Contains("跳过此版本"));
            Assert.NotNull(skip);
            Click(root, skip!);
            root.RunFrame();
            text = root.RootElement.TextContent;
            Assert.Contains("已跳过", text);
            Assert.Contains("取消跳过 v9.9.9", text);
            Assert.True(svc.Status.Skipped);
            Assert.False(svc.Status.UpdateAvailable);
            Assert.Equal("9.9.9", svc.Status.Latest!.Version);

            // 取消跳过 + 再次检查恢复提示
            var unskip = FindAllByClass(root.RootElement, "btn-outline").FirstOrDefault(b => b.TextContent.Contains("取消跳过"));
            Assert.NotNull(unskip);
            Click(root, unskip!);
            root.RunFrame();
            Assert.True(svc.Status.UpdateAvailable);
            Assert.Contains("下载并验证更新", root.RootElement.TextContent);
            Assert.Contains("Star 本项目", root.RootElement.TextContent);
        }
        finally
        {
            UpdateHost.ResetForTests();
        }
    }

    sealed class FakeInstaller : IUpdateInstaller
    {
        public bool CanSelfInstall => true;
        public string GetStagingPath(UpdateReleaseInfo release) => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "awalens-test-" + release.Version + ".exe.new");
        public Task<bool> LaunchReplaceAsync(string stagedExePath, UpdateReleaseInfo release, CancellationToken ct) => Task.FromResult(true);
    }

    sealed class FakeGitHubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.AbsoluteUri ?? string.Empty;
            string body;
            if (url.Contains("/releases/latest", StringComparison.OrdinalIgnoreCase))
            {
                body = """
                {
                  "tag_name": "v9.9.9",
                  "name": "AwaLens v9.9.9",
                  "body": "Big update notes\n- faster trend engine",
                  "published_at": "2026-06-01T08:00:00Z",
                  "html_url": "https://github.com/mrsealhh/awa-lens/releases/tag/v9.9.9",
                  "assets": [
                    { "name": "AwaLens.exe", "size": 15421440, "browser_download_url": "https://github.com/mrsealhh/awa-lens/releases/download/v9.9.9/AwaLens.exe", "digest": "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef" },
                    { "name": "SHA256SUMS.txt", "size": 78, "browser_download_url": "https://github.com/mrsealhh/awa-lens/releases/download/v9.9.9/SHA256SUMS.txt" }
                  ]
                }
                """;
            }
            else if (url.Contains("AwAUI/AwAUI", StringComparison.OrdinalIgnoreCase))
            {
                body = """{ "stargazers_count": 479 }""";
            }
            else
            {
                body = """{ "stargazers_count": 12 }""";
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
