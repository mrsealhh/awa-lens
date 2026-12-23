using System;
using System.Linq;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public class SuggestColumnsTests
{
    [Fact]
    public void SuggestMeasureColumns_Orders_PreferredNamesFirst()
    {
        LensDataset ds = LensCatalog.LoadSample("orders");
        Assert.Equal(["销售额", "数量", "单价", "评分"], LensQuery.SuggestMeasureColumns(ds));
    }

    [Fact]
    public void SuggestMeasureColumns_SaasAndWeather()
    {
        LensDataset saas = LensCatalog.LoadSample("saas");
        Assert.Equal(["MRR", "工单数", "新增客户", "流失客户", "首响分钟", "NPS"], LensQuery.SuggestMeasureColumns(saas));

        LensDataset weather = LensCatalog.LoadSample("weather");
        Assert.Equal(["最高温", "最低温", "降水量mm", "湿度"], LensQuery.SuggestMeasureColumns(weather));
    }

    [Fact]
    public void SuggestMeasureColumns_ExcludesIdLikeAndNonNumericColumns()
    {
        LensDataset ds = LensCsv.Parse(
            "ID,订单号,数值,金额,代码,名称\n" +
            "1,1001,10,20,7,甲\n" +
            "2,1002,11,21,8,乙\n" +
            "3,1003,12,22,9,丙\n");
        Assert.Equal(ColumnKind.Integer, ds.Kinds[0]);
        Assert.Equal(ColumnKind.Integer, ds.Kinds[1]);
        Assert.Equal(["金额", "数值", "代码"], LensQuery.SuggestMeasureColumns(ds));
    }

    [Fact]
    public void SuggestMeasureColumns_NoNumericColumns_ReturnsEmpty()
    {
        LensDataset ds = LensCsv.Parse("名称,城市\n甲,上海\n乙,北京");
        Assert.Empty(LensQuery.SuggestMeasureColumns(ds));
    }

    [Fact]
    public void SuggestRowColumns_Orders_CategoriesThenDatesThenRest()
    {
        LensDataset ds = LensCatalog.LoadSample("orders");
        var rows = LensQuery.SuggestRowColumns(ds);
        Assert.Equal(["区域", "城市", "品类", "渠道", "是否退货", "备注", "下单日期"], rows);
        Assert.DoesNotContain("订单号", rows);
        Assert.DoesNotContain("销售额", rows);
        Assert.DoesNotContain("数量", rows);
    }

    [Fact]
    public void SuggestRowColumns_SaasAndWeather()
    {
        LensDataset saas = LensCatalog.LoadSample("saas");
        Assert.Equal(["套餐", "地区", "月份"], LensQuery.SuggestRowColumns(saas));

        LensDataset weather = LensCatalog.LoadSample("weather");
        Assert.Equal(["城市", "天气", "空气质量", "日期"], LensQuery.SuggestRowColumns(weather));
    }

    [Fact]
    public void SuggestRowColumns_SkipsNumericAndIdLike_AndOrdersDateAfterCategories()
    {
        LensDataset ds = LensCsv.Parse(
            "编号,类别,状态,创建日期,备注文本,金额\n" +
            "A1,甲,启用,2025-01-01,备注一,10\n" +
            "A2,乙,停用,2025-01-02,备注二,20\n" +
            "A3,丙,启用,2025-01-03,备注三,30\n");
        var rows = LensQuery.SuggestRowColumns(ds);
        // 编号 以「号」结尾（ID 类）被排除；类别/状态为低基数类别；创建日期为日期列；其余文本列最后
        Assert.Equal(["类别", "状态", "创建日期", "备注文本"], rows);
        Assert.DoesNotContain("金额", rows);
        Assert.DoesNotContain("编号", rows);
    }

    [Fact]
    public void SuggestRowColumns_ConstantColumn_GoesToTail()
    {
        LensDataset ds = LensCsv.Parse(
            "常量,类别,日期\n同,甲,2025-01-01\n同,乙,2025-01-02\n同,丙,2025-01-03\n");
        var rows = LensQuery.SuggestRowColumns(ds);
        Assert.Equal(["类别", "日期", "常量"], rows);
    }
}
