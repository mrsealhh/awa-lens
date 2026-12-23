using System;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void EndToEnd_Xlsx_EqualsCsvPipelineForSameData()
    {
        LensDataset xlsx = LensWorkbook.Parse(FixtureBytes("xlsx_basic.xlsx"), "xlsx_basic.xlsx", "基础表", "Excel 导入");
        string csv = "姓名,年龄,销售额,是否VIP,入职日期,更新时间\n"
            + "张三,28,1234.5,true,2023-05-01,2023-05-01 09:30\n"
            + "李四,35,98765.25,false,2024-01-15,2024-01-15 14:05:06\n"
            + "王五,42,500,true,2022-12-31,2022-12-31\n";
        LensDataset fromCsv = LensCsv.Parse(csv, "基础表", "Excel 导入");
        Assert.Equal(fromCsv.Columns, xlsx.Columns);
        Assert.Equal(fromCsv.Kinds, xlsx.Kinds);
        Assert.Equal(fromCsv.Rows, xlsx.Rows);
        Assert.Equal(fromCsv.QualityScore, xlsx.QualityScore);
        Assert.Equal(fromCsv.DuplicateRowCount, xlsx.DuplicateRowCount);
        Assert.Equal(
            fromCsv.Profiles.Select(p => (p.Name, p.Kind, p.MissingCount, p.UniqueCount, p.StatsText)),
            xlsx.Profiles.Select(p => (p.Name, p.Kind, p.MissingCount, p.UniqueCount, p.StatsText)));
        Assert.Equal(fromCsv.Insights.Count, xlsx.Insights.Count);
    }
}
