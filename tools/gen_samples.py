#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Deterministic generator for AwaLens embedded sample datasets.

Usage:  python tools/gen_samples.py
Output: src/AwaLens.Core/SampleData/{orders,saas,weather,live}.csv  (UTF-8, no BOM, LF)

The generator uses fixed seeds and a fixed call order so the committed CSV files
are byte-for-byte reproducible.
"""
from __future__ import annotations

import csv
import datetime as dt
import os
import random

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "src", "AwaLens.Core", "SampleData")


def write_csv(name: str, header: list[str], rows: list[list[str]]) -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    with open(path, "w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f, lineterminator="\n", quoting=csv.QUOTE_MINIMAL)
        writer.writerow(header)
        writer.writerows(rows)
    print(f"wrote {path}: {len(rows)} rows x {len(header)} cols")


def money(v: float) -> str:
    return f"{v:.2f}"


# ---------------------------------------------------------------------------
# 1) orders : 电商订单 · 2025 上半年 (620 rows)
# ---------------------------------------------------------------------------
def gen_orders() -> None:
    rng = random.Random(20250601)
    header = ["订单号", "下单日期", "区域", "城市", "品类", "渠道", "数量", "单价", "销售额", "评分", "是否退货", "备注"]

    regions = [
        ("华东", 0.42, ["上海", "杭州", "南京", "苏州"]),
        ("华南", 0.18, ["广州", "深圳", "厦门"]),
        ("华北", 0.16, ["北京", "天津", "青岛"]),
        ("西南", 0.12, ["成都", "重庆", "昆明"]),
        ("华中", 0.12, ["武汉", "长沙", "郑州"]),
    ]
    region_names = [r[0] for r in regions]
    region_weights = [r[1] for r in regions]

    categories = [
        ("数码", 0.22, (899.0, 1499.0), (1, 1)),
        ("家居", 0.20, (89.0, 899.0), (1, 2)),
        ("服饰", 0.22, (79.0, 499.0), (1, 3)),
        ("美妆", 0.18, (59.0, 399.0), (1, 3)),
        ("食品", 0.18, (19.0, 129.0), (2, 6)),
    ]
    cat_names = [c[0] for c in categories]
    cat_weights = [c[1] for c in categories]
    cat_info = {c[0]: c for c in categories}

    channels = ["自营APP", "小程序", "第三方平台", "直播间", "线下门店"]
    channel_weights = [0.36, 0.22, 0.20, 0.14, 0.08]
    notes = [
        "加急发货", "礼品包装", "周末送达", "放快递柜", "需要发票", "老客复购",
        "易碎品轻放", "电话联系", "送货上门", "工作日送达", "环保包装", "生日礼物",
        "公司采购", "二次购买", "请勿放驿站", "无接触配送",
    ]

    # 月份订单量：3 月明显下滑（环比约 -25%），之后逐月恢复。
    monthly_counts = [118, 108, 81, 91, 104, 118]
    rows = []
    for m_idx, count in enumerate(monthly_counts):
        month = m_idx + 1
        days_in_month = 30 if month == 6 else (31 if month in (1, 3, 5) else (28 if month == 2 else 30))
        for _ in range(count):
            day = rng.randint(1, days_in_month)
            date = dt.date(2025, month, day).isoformat()
            region = rng.choices(region_names, weights=region_weights, k=1)[0]
            cities = next(r[2] for r in regions if r[0] == region)
            city = rng.choice(cities)
            category = rng.choices(cat_names, weights=cat_weights, k=1)[0]
            _, _, (pmin, pmax), (qmin, qmax) = cat_info[category]
            channel = rng.choices(channels, weights=channel_weights, k=1)[0]
            qty = rng.randint(qmin, qmax)
            price = round(rng.uniform(pmin, pmax), 2)
            rating = round(min(5.0, max(1.0, rng.gauss(4.3, 0.45))), 1)
            returned = "是" if rng.random() < 0.08 else "否"
            note = "" if rng.random() < 0.16 else rng.choice(notes)
            rows.append([date, region, city, category, channel, qty, price, rating, returned, note])

    # 日期排序，保持自然外观。
    rows.sort(key=lambda r: r[0])

    # 少量高单价数码商品（形成 单价 的 IQR 离群值），每月固定 2 件，避免月度合计被随机拉偏。
    digital_by_month = {}
    for i, r in enumerate(rows):
        if r[3] == "数码":
            digital_by_month.setdefault(r[0][:7], []).append(i)
    for month_key in sorted(digital_by_month):
        picks = sorted(rng.sample(digital_by_month[month_key], 2))
        for i in picks:
            rows[i][6] = round(rng.uniform(5200.0, 8900.0), 2)

    # 混合类型：单价 N/A、评分 —、数量 若干（销售额仍按隐藏的真实值计算）。
    mixed_price = [37, 148, 333]
    mixed_rating = [260, 512]
    mixed_qty = [455, 470]
    true_price_by_row = {i: float(rows[i][6]) for i in mixed_price}
    true_qty_by_row = {i: int(rows[i][5]) for i in mixed_qty}
    for i in mixed_price:
        rows[i][6] = "N/A"
    for i in mixed_rating:
        rows[i][7] = "—"
    for i in mixed_qty:
        rows[i][5] = "若干"

    # 计算 销售额、格式化并分配订单号。
    out_rows = []
    for seq, r in enumerate(rows, start=1):
        idx = seq - 1
        date, region, city, category, channel, qty, price, rating, returned, note = r
        true_qty = true_qty_by_row.get(idx, qty if isinstance(qty, int) else 2)
        true_price = true_price_by_row.get(idx, price if isinstance(price, float) else 0.0)
        sales = round(true_qty * true_price, 2)
        price_text = "N/A" if price == "N/A" else money(float(price))
        qty_text = str(qty)
        out_rows.append([
            f"SO2025{seq:04d}",
            date,
            region,
            city,
            category,
            channel,
            qty_text,
            price_text,
            money(sales),
            "—" if rating == "—" else f"{float(rating):.1f}",
            returned,
            note,
        ])

    # 精确重复行：把最后 6 行替换为 6 月较早行的完整拷贝（订单号也相同，共 6 行重复）。
    june_indices = [i for i, r in enumerate(rows) if r[0].startswith("2025-06")]
    copy_sources = [june_indices[k] for k in (2, 10, 20, 30, 40, 50)]
    for offset, src in enumerate(copy_sources):
        out_rows[len(out_rows) - 6 + offset] = list(out_rows[src])

    write_csv("orders.csv", header, out_rows)


# ---------------------------------------------------------------------------
# 2) saas : SaaS 订阅 · 区域月报 (72 rows)
# ---------------------------------------------------------------------------
def gen_saas() -> None:
    rng = random.Random(20250602)
    header = ["月份", "套餐", "地区", "新增客户", "流失客户", "MRR", "工单数", "首响分钟", "NPS"]
    months = ["2025-01", "2025-02", "2025-03", "2025-04", "2025-05", "2025-06"]
    packages = [("基础版", 99.0, 1.0), ("专业版", 299.0, 1.0), ("旗舰版", 999.0, 1.0)]
    regions = ["华东", "华北", "华南", "海外"]
    region_mult = {"华东": 1.15, "华北": 0.95, "华南": 0.90, "海外": 0.85}
    base_customers = {
        ("基础版", "华东"): 80, ("基础版", "华北"): 55, ("基础版", "华南"): 50, ("基础版", "海外"): 30,
        ("专业版", "华东"): 45, ("专业版", "华北"): 30, ("专业版", "华南"): 28, ("专业版", "海外"): 18,
        ("旗舰版", "华东"): 26, ("旗舰版", "华北"): 14, ("旗舰版", "华南"): 12, ("旗舰版", "海外"): 8,
    }
    # 4 月 MRR 明显回落（约 -14%），随后 5、6 月恢复增长。
    month_factor = [1.00, 1.05, 1.09, 0.94, 1.03, 1.12]

    rows = []
    for m_idx, month in enumerate(months):
        for pname, price, _ in packages:
            for region in regions:
                base = base_customers[(pname, region)]
                noise = rng.uniform(0.97, 1.03)
                growth = 1.0 + 0.01 * m_idx
                mrr = round(base * price * month_factor[m_idx] * region_mult[region] * growth * noise, 0)
                new_customers = rng.randint(2, 14)
                churn = rng.randint(0, 2) + (0 if m_idx < 2 else (1 if m_idx < 4 else 2)) + rng.randint(0, 1)
                tickets = rng.randint(8, 22)
                first_response = round(max(1.0, 4.0 + 0.12 * tickets + rng.gauss(0.0, 0.35)), 1)
                nps_raw = round(min(85.0, max(30.0, rng.gauss(62.0, 10.0))))
                rows.append({
                    "month": month, "package": pname, "region": region,
                    "new": str(new_customers), "churn": str(churn), "mrr": str(int(mrr)),
                    "tickets": tickets, "first": f"{first_response:.1f}", "nps": str(int(nps_raw)),
                })

    # 工单数离群值（同时抬高首响分钟，形成强相关），避开混合值行。
    mixed_first_rows = {5, 40}
    mixed_new_rows = {12, 55}
    candidate_outlier_rows = [i for i in range(len(rows)) if i not in mixed_first_rows and i not in mixed_new_rows]
    outage_rows = sorted(rng.sample(candidate_outlier_rows, 10))
    for i in outage_rows:
        t = rng.randint(58, 96)
        rows[i]["tickets"] = t
        fr = round(4.0 + 0.12 * t + rng.gauss(0.0, 0.35), 1)
        rows[i]["first"] = f"{fr:.1f}"

    # 流失客户：少数异常高的月份行。
    churn_outlier_candidates = [i for i in candidate_outlier_rows if i not in outage_rows]
    for i in sorted(rng.sample(churn_outlier_candidates, 3)):
        rows[i]["churn"] = str(int(rows[i]["churn"]) + rng.randint(8, 13))

    # 混合类型：首响分钟 N/A、新增客户 —。
    for i in mixed_first_rows:
        rows[i]["first"] = "N/A"
    for i in mixed_new_rows:
        rows[i]["new"] = "—"

    # NPS 缺失 9 行（12.5%）。
    nps_blank = set(rng.sample(range(len(rows)), 9))
    for i in nps_blank:
        rows[i]["nps"] = ""

    out_rows = []
    for r in rows:
        out_rows.append([r["month"], r["package"], r["region"], r["new"], r["churn"], r["mrr"], str(r["tickets"]), r["first"], r["nps"]])

    write_csv("saas.csv", header, out_rows)


# ---------------------------------------------------------------------------
# 3) weather : 城市气温 · 2025 上半年 (905 rows)
# ---------------------------------------------------------------------------
def gen_weather() -> None:
    rng = random.Random(20250603)
    header = ["日期", "城市", "最低温", "最高温", "天气", "降水量mm", "空气质量", "湿度"]

    # 每月月中（15 日）的典型最高温 / 最低温。
    cities = {
        "哈尔滨": {"high": [-13, -8, 2, 12, 20, 26], "low": [-24, -19, -8, 1, 8, 15], "rain": 0.27, "aq_winter": [0.15, 0.40, 0.30, 0.15], "aq_summer": [0.45, 0.42, 0.11, 0.02]},
        "北京": {"high": [2, 6, 14, 22, 28, 31], "low": [-8, -5, 1, 9, 15, 20], "rain": 0.24, "aq_winter": [0.18, 0.42, 0.28, 0.12], "aq_summer": [0.32, 0.45, 0.18, 0.05]},
        "上海": {"high": [8, 10, 15, 21, 26, 29], "low": [1, 3, 8, 14, 19, 23], "rain": 0.35, "aq_winter": [0.35, 0.45, 0.15, 0.05], "aq_summer": [0.48, 0.42, 0.09, 0.01]},
        "成都": {"high": [9, 12, 17, 23, 27, 29], "low": [2, 5, 10, 15, 19, 22], "rain": 0.40, "aq_winter": [0.20, 0.45, 0.25, 0.10], "aq_summer": [0.36, 0.46, 0.15, 0.03]},
        "广州": {"high": [18, 20, 23, 28, 31, 33], "low": [10, 12, 16, 21, 24, 26], "rain": 0.38, "aq_winter": [0.45, 0.42, 0.10, 0.03], "aq_summer": [0.55, 0.38, 0.06, 0.01]},
    }

    def interp(values, day_of_year):
        # 以每月 15 日为中心节点做分段线性插值。
        mid_doys = [dt.date(2025, m, 15).timetuple().tm_yday for m in range(1, 7)]
        if day_of_year <= mid_doys[0]:
            return values[0]
        if day_of_year >= mid_doys[-1]:
            return values[-1]
        for k in range(5):
            if mid_doys[k] <= day_of_year <= mid_doys[k + 1]:
                t = (day_of_year - mid_doys[k]) / (mid_doys[k + 1] - mid_doys[k])
                return values[k] + (values[k + 1] - values[k]) * t
        return values[-1]

    aq_levels = ["优", "良", "轻度污染", "中度污染"]
    rain_weather = ["小雨", "中雨", "雷阵雨"]
    dry_weather = ["晴", "多云", "阴"]

    rows = []
    for city, spec in cities.items():
        for day_offset in range(181):
            date = dt.date(2025, 1, 1) + dt.timedelta(days=day_offset)
            doy = date.timetuple().tm_yday
            high = interp(spec["high"], doy) + rng.gauss(0.0, 2.0)
            low = interp(spec["low"], doy) + rng.gauss(0.0, 1.8)
            if high < low + 2:
                high = low + 2
            high_i = int(round(high))
            low_i = int(round(low))

            # 降雨概率：夏季更高，冬季略低。
            summer_t = max(0.0, min(1.0, (date.month - 1) / 5.0))
            rain_p = spec["rain"] * (0.75 + 0.5 * summer_t)
            raining = rng.random() < rain_p
            if not raining:
                weather = rng.choices(dry_weather, weights=[0.50, 0.40, 0.10], k=1)[0]
                precip_text = "0"
                precip_val = 0.0
            else:
                u = rng.random()
                if u < 0.055:
                    precip_val = round(rng.uniform(40.0, 90.0), 1)
                    weather = "雷阵雨" if date.month >= 4 or city in ("广州", "上海") else "中雨"
                elif u < 0.22:
                    precip_val = round(rng.uniform(10.0, 28.0), 1)
                    weather = "中雨" if rng.random() < 0.7 else "雷阵雨"
                else:
                    precip_val = round(rng.uniform(0.4, 9.0), 1)
                    weather = "小雨"
                precip_text = f"{precip_val:.1f}"

            # 空气质量：冬季与夏季使用不同分布，约 7% 缺失。
            aq_missing = rng.random() < 0.07
            if aq_missing:
                aq = ""
            else:
                weights = [spec["aq_winter"][k] * (1 - summer_t) + spec["aq_summer"][k] * summer_t for k in range(4)]
                aq = rng.choices(aq_levels, weights=weights, k=1)[0]

            humidity_mean = 58.0 + 12.0 * summer_t + (8.0 if raining else 0.0) - (6.0 if city == "哈尔滨" and date.month <= 3 else 0.0)
            humidity = int(round(min(98.0, max(28.0, rng.gauss(humidity_mean, 9.0)))))

            rows.append([date.isoformat(), city, str(low_i), str(high_i), weather, precip_text, aq, str(humidity)])

    # 少量「微量」降水记录（混合类型），放在 3 个小雨行上。
    trace_candidates = [i for i, r in enumerate(rows) if r[4] == "小雨"]
    for i in sorted(rng.sample(trace_candidates, 3)):
        rows[i][5] = "微量"

    # 3 行带有多余的行尾逗号（解析时会被截断并计入 ParseWarnings，模拟真实导出的小瑕疵）。
    for i in (120, 430, 760):
        rows[i] = rows[i] + [""]

    write_csv("weather.csv", header, rows)


# ---------------------------------------------------------------------------
# 4) live : 门店流水 · 分钟级明细 (4320 rows)
# ---------------------------------------------------------------------------
def gen_live() -> None:
    rng = random.Random(20250618)
    header = ["时间", "销售额", "客流量", "客单价", "促销标识"]

    # 分钟客流基础曲线锚点（小时, 客流基数）：凌晨低、早高峰爬坡、午间中等、晚间高峰。
    anchors = [
        (0.0, 2.0), (4.5, 1.2), (5.5, 2.5), (6.5, 7.0), (8.0, 15.0), (9.0, 21.0),
        (11.0, 24.0), (13.0, 20.5), (15.0, 19.0), (17.0, 24.0), (18.0, 34.0),
        (19.0, 42.0), (20.0, 46.0), (21.0, 40.0), (22.0, 25.0), (23.0, 11.0), (24.0, 2.0),
    ]

    def base_traffic(minute_of_day: int) -> float:
        h = minute_of_day / 60.0
        for i in range(len(anchors) - 1):
            h0, v0 = anchors[i]
            h1, v1 = anchors[i + 1]
            if h0 <= h <= h1:
                t = (h - h0) / (h1 - h0)
                return v0 + (v1 - v0) * t
        return anchors[-1][1]

    rows = []
    for day in (18, 19, 20):
        for minute in range(1440):
            hour = minute // 60
            base = base_traffic(minute)
            noise = rng.uniform(0.90, 1.10)
            boost = 1.0
            promo_tag = ""
            price_promo = False
            if day == 18 and (10 <= hour < 12 or 20 <= hour < 22):
                boost = rng.uniform(2.0, 2.4)
                promo_tag = "618大促"
                price_promo = True
            elif day == 20 and 14 <= hour < 18:
                boost = 1.25
                price_promo = True
            if day == 20:
                promo_tag = "周末"

            customers = int(round(base * noise * boost))
            if hour <= 4:
                customers = max(0, min(4, customers))

            price = 48.0 + rng.gauss(0.0, 2.6)
            if price_promo:
                price *= 1.08
            price = round(max(38.0, min(62.0, price)), 2)
            sales = round(customers * price, 2)
            stamp = f"2025-06-{day:02d} {hour:02d}:{minute % 60:02d}"
            rows.append([stamp, f"{sales:.2f}", str(customers), f"{price:.2f}", promo_tag])

    write_csv("live.csv", header, rows)


if __name__ == "__main__":
    gen_orders()
    gen_saas()
    gen_weather()
    gen_live()
