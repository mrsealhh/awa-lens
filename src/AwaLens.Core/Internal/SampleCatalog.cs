using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AwaLens.Core;

internal static class SampleCatalog
{
    private sealed class Meta
    {
        public Meta(string id, string fileName, string name, string description, string badge, string accentHex)
        {
            Id = id;
            FileName = fileName;
            ResourceName = "AwaLens.Core.SampleData." + fileName;
            Name = name;
            Description = description;
            Badge = badge;
            AccentHex = accentHex;
        }

        public string Id { get; }
        public string FileName { get; }
        public string ResourceName { get; }
        public string Name { get; }
        public string Description { get; }
        public string Badge { get; }
        public string AccentHex { get; }
    }

    private sealed class Entry
    {
        public Entry(Meta meta, string csv, DatasetInfo info)
        {
            Meta = meta;
            Csv = csv;
            Info = info;
        }

        public Meta Meta { get; }
        public string Csv { get; }
        public DatasetInfo Info { get; }
    }

    private static readonly Meta[] Metas =
    [
        new(LensCatalog.OrdersId, "orders.csv", "电商订单 · 区域销售",
            "某电商平台 2025 年上半年的订单明细，覆盖区域、城市、品类、渠道、价格与退货情况。",
            "零售", "#D97706"),
        new(LensCatalog.SaasId, "saas.csv", "SaaS 订阅 · 区域月报",
            "某 SaaS 产品按套餐与地区拆分的月度新增、流失、MRR 与服务响应指标。",
            "订阅", "#0F766E"),
        new(LensCatalog.WeatherId, "weather.csv", "城市气温 · 2025 上半年",
            "北京、上海、广州、成都、哈尔滨 2025 年上半年的逐日气温、降水与空气质量。",
            "气象", "#3F7D4E"),
        new(LensCatalog.LiveId, "live.csv", "门店流水 · 分钟级明细",
            "某门店 618 大促三天的分钟级销售、客流与客单价流水（含大促 / 周末时段）。",
            "零售", "#B94A3D"),
    ];

    private static readonly Lazy<Dictionary<string, Entry>> Cache =
        new(LoadAll, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<IReadOnlyList<DatasetInfo>> SamplesCache =
        new(() =>
        {
            var cache = Cache.Value;
            var list = new List<DatasetInfo>(Metas.Length);
            for (int i = 0; i < Metas.Length; i++) list.Add(cache[Metas[i].Id].Info);
            return list.AsReadOnly();
        }, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

    public static IReadOnlyList<DatasetInfo> Samples => SamplesCache.Value;

    public static DatasetInfo SampleInfo(string id)
    {
        if (TryGet(id, out Entry? entry)) return entry.Info;
        throw new CsvImportException($"未找到示例数据集：{id}");
    }

    public static LensDataset LoadSample(string id)
    {
        if (TryGet(id, out Entry? entry))
        {
            return CsvImportImpl.ParseWithInfo(entry.Csv, entry.Info);
        }
        throw new CsvImportException($"未找到示例数据集：{id}");
    }

    private static bool TryGet(string? id, out Entry entry)
    {
        entry = null!;
        if (string.IsNullOrWhiteSpace(id)) return false;
        return Cache.Value.TryGetValue(id.Trim(), out entry!);
    }

    private static Dictionary<string, Entry> LoadAll()
    {
        var assembly = typeof(LensCatalog).Assembly;
        string[]? resourceNames = null;
        var map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        for (int m = 0; m < Metas.Length; m++)
        {
            Meta meta = Metas[m];
            string? csv = ReadResource(assembly, meta, ref resourceNames);
            if (csv is null)
            {
                throw new CsvImportException($"未找到内置示例数据资源：{meta.FileName}");
            }
            ParsedTable table = CsvParser.ParseTable(csv, int.MaxValue);
            DatasetInfo info = BuildInfo(meta, table);
            map[meta.Id] = new Entry(meta, csv, info);
        }
        return map;
    }

    private static string? ReadResource(System.Reflection.Assembly assembly, Meta meta, ref string[]? resourceNames)
    {
        string? csv = TryRead(assembly, meta.ResourceName);
        if (csv is not null) return csv;
        resourceNames ??= assembly.GetManifestResourceNames();
        for (int i = 0; i < resourceNames.Length; i++)
        {
            string rn = resourceNames[i];
            if (rn.EndsWith("." + meta.FileName, StringComparison.OrdinalIgnoreCase) ||
                rn.EndsWith(meta.FileName, StringComparison.OrdinalIgnoreCase))
            {
                csv = TryRead(assembly, rn);
                if (csv is not null) return csv;
            }
        }
        return null;
    }

    private static string? TryRead(System.Reflection.Assembly assembly, string resourceName)
    {
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return null;
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static DatasetInfo BuildInfo(Meta meta, ParsedTable table)
    {
        int rows = table.Rows.Count;
        int cols = table.Columns.Length;
        string subtitle = meta.Id switch
        {
            LensCatalog.OrdersId => $"2025 上半年 · {rows} 笔订单",
            LensCatalog.SaasId => $"2025 上半年 · {rows} 条月度记录",
            LensCatalog.LiveId => $"2025-06-18 ~ 06-20 · {rows.ToString("N0", CultureInfo.InvariantCulture)} 条",
            _ => $"{CountDistinct(table, "城市")} 城 · {rows} 条每日观测",
        };
        return new DatasetInfo(meta.Id, meta.Name, subtitle, meta.Description, meta.Badge, rows, cols, meta.AccentHex);
    }

    private static int CountDistinct(ParsedTable table, string columnName)
    {
        int ci = -1;
        for (int i = 0; i < table.Columns.Length; i++)
        {
            if (string.Equals(table.Columns[i], columnName, StringComparison.Ordinal)) { ci = i; break; }
        }
        if (ci < 0) return 0;
        var set = new HashSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < table.Rows.Count; r++)
        {
            string v = table.Rows[r][ci];
            if (!string.IsNullOrWhiteSpace(v)) set.Add(v);
        }
        return set.Count;
    }
}
