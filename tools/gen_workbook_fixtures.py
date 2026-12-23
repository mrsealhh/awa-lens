#!/usr/bin/env python3
"""生成 AwaLens.CoreTests 的 Excel 工作簿夹具（XLSX 用 openpyxl/zipfile，XLS 用 xlwt/自写 CFB+BIFF8）。可重复执行。"""
import datetime
import io
import os
import struct
import zipfile
from pathlib import Path

import openpyxl
from openpyxl.utils.datetime import CALENDAR_MAC_1904

OUT_DIR = Path(__file__).resolve().parent.parent / "tests" / "AwaLens.CoreTests" / "Fixtures"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def save_xlsx_basic():
    wb = openpyxl.Workbook()
    ws = wb.active
    ws.title = "基础数据"
    ws.append(["姓名", "年龄", "销售额", "是否VIP", "入职日期", "更新时间"])
    ws.append(["张三", 28, 1234.5, True, datetime.date(2023, 5, 1), datetime.datetime(2023, 5, 1, 9, 30)])
    ws.append(["李四", 35, 98765.25, False, datetime.date(2024, 1, 15), datetime.datetime(2024, 1, 15, 14, 5, 6)])
    ws.append(["王五", 42, 500, True, datetime.date(2022, 12, 31), datetime.datetime(2022, 12, 31, 0, 0)])
    wb.save(OUT_DIR / "xlsx_basic.xlsx")


def save_xlsx_sheets():
    wb = openpyxl.Workbook()
    ws1 = wb.active
    ws1.title = "汇总"
    ws1.append(["地区", "金额"])
    ws1.append(["华东", 100])
    ws1.append(["华北", 200])
    ws2 = wb.create_sheet("隐藏表")
    ws2.append(["秘密", "值"])
    ws2.append(["A", 1])
    ws2.sheet_state = "hidden"
    ws3 = wb.create_sheet("明细")
    ws3.append(["产品", "数量"])
    ws3.append(["苹果", 3])
    ws3.append(["香蕉", 5])
    wb.active = 2
    wb.save(OUT_DIR / "xlsx_sheets.xlsx")


def save_xlsx_sparse_merge():
    wb = openpyxl.Workbook()
    ws = wb.active
    ws.title = "稀疏"
    # 第 1 行留空，表头从第 2 行开始；稀疏列 A/C/E，合并 E3:F3。
    ws["A2"] = "编号"
    ws["C2"] = "名称"
    ws["E2"] = "备注"
    ws["A3"] = 1
    ws["C3"] = "甲"
    ws["E3"] = "合并备注"
    ws.merge_cells("E3:F3")
    # 第 4 行整行留空
    ws["A5"] = 2
    ws["C5"] = "乙"
    ws["F5"] = "F列值"
    wb.save(OUT_DIR / "xlsx_sparse_merge.xlsx")


def save_xlsx_custom_dates():
    wb = openpyxl.Workbook()
    ws = wb.active
    ws.title = "日期样式"
    ws.append(["日期文本", "日期时间", "纯数字", "百分比"])
    ws["A2"] = datetime.date(2024, 3, 8)
    ws["A2"].number_format = 'yyyy"年"m"月"d"日"'
    ws["B2"] = datetime.datetime(2024, 3, 8, 16, 45, 30)
    ws["B2"].number_format = "yyyy-mm-dd hh:mm:ss"
    ws["C2"] = 1234.5
    ws["C2"].number_format = "#,##0.00"
    ws["D2"] = 0.25
    ws["D2"].number_format = "0%"
    ws["A3"] = datetime.date(2024, 12, 31)
    ws["A3"].number_format = 'yyyy"年"m"月"d"日"'
    ws["B3"] = datetime.datetime(2024, 12, 31, 8, 15)
    ws["B3"].number_format = "yyyy-mm-dd hh:mm:ss"
    ws["C3"] = 42
    ws["C3"].number_format = "#,##0.00"
    ws["D3"] = 1
    ws["D3"].number_format = "0%"
    wb.save(OUT_DIR / "xlsx_custom_dates.xlsx")


def save_xlsx_1904():
    wb = openpyxl.Workbook()
    wb.epoch = CALENDAR_MAC_1904
    ws = wb.active
    ws.title = "1904日期"
    ws.append(["日期", "数值"])
    ws["A2"] = datetime.date(2024, 6, 1)
    ws["B2"] = 10
    ws["A3"] = datetime.datetime(2024, 6, 2, 13, 45)
    ws["B3"] = 20
    wb.save(OUT_DIR / "xlsx_1904.xlsx")


def write_zip(name, parts):
    path = OUT_DIR / name
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as zf:
        for part_name, text in parts.items():
            zf.writestr(part_name, text.encode("utf-8") if isinstance(text, str) else text)


def minimal_pkg(sheets_xml, sheet_entries_xml, shared=None, styles=None, extra_rels=""):
    rels = [
        '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>'
    ]
    if shared is not None:
        rels.append('<Relationship Id="rIdS" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/sharedStrings" Target="sharedStrings.xml"/>')
    if styles is not None:
        rels.append('<Relationship Id="rIdY" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>')
    parts = {
        "[Content_Types].xml": '<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"/>',
        "_rels/.rels": '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>',
        "xl/workbook.xml": '<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><bookViews><workbookView activeTab="0"/></bookViews><sheets>' + sheet_entries_xml + '</sheets></workbook>',
        "xl/_rels/workbook.xml.rels": '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">' + "".join(rels) + extra_rels + '</Relationships>',
        "xl/worksheets/sheet1.xml": sheets_xml,
    }
    if shared is not None:
        parts["xl/sharedStrings.xml"] = shared
    if styles is not None:
        parts["xl/styles.xml"] = styles
    return parts


def save_xlsx_edgecases():
    shared = (
        '<?xml version="1.0" encoding="UTF-8"?><sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="4" uniqueCount="4">'
        '<si><t>名称</t></si>'
        '<si><r><rPr><b/></rPr><t>富文本</t></r><r><t>JSON</t></r><rPh sb="0" eb="1"><t>フリガナ</t></rPh></si>'
        '<si><t xml:space="preserve"> 前后空格 </t></si>'
        '<si><t>第三行</t></si>'
        '</sst>'
    )
    styles = (
        '<?xml version="1.0" encoding="UTF-8"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
        '<numFmts count="1"><numFmt numFmtId="164" formatCode="yyyy-mm-dd hh:mm"/></numFmts>'
        '<cellXfs count="3"><xf numFmtId="0"/><xf numFmtId="164"/><xf numFmtId="14"/></cellXfs>'
        '</styleSheet>'
    )
    inline = lambda s: '<is><t>' + s + '</t></is>'
    sheet = (
        '<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>'
        '<row r="1">'
        '<c r="A1" t="s"><v>0</v></c>'
        '<c r="B1" t="inlineStr">' + inline("数值") + '</c>'
        '<c r="C1" t="inlineStr">' + inline("标志") + '</c>'
        '<c r="D1" t="inlineStr">' + inline("公式串") + '</c>'
        '<c r="E1" t="inlineStr">' + inline("公式数") + '</c>'
        '<c r="F1" t="inlineStr">' + inline("日期ISO") + '</c>'
        '<c r="G1" t="inlineStr">' + inline("错误") + '</c>'
        '<c r="H1" t="inlineStr">' + inline("内联") + '</c>'
        '</row>'
        '<row r="2">'
        '<c r="A2" t="s"><v>1</v></c>'
        '<c r="B2"><v>42</v></c>'
        '<c r="C2" t="b"><v>1</v></c>'
        '<c r="D2" t="str"><f>CONCAT("a","b")</f><v>ab</v></c>'
        '<c r="E2"><f>1+2</f><v>3</v></c>'
        '<c r="F2" t="d"><v>2024-07-01T10:20:00</v></c>'
        '<c r="G2" t="e"><v>#DIV/0!</v></c>'
        '<c r="H2" t="inlineStr">' + inline("内联") + '</c>'
        '</row>'
        '<row r="3">'
        '<c r="A3" t="s"><v>2</v></c>'
        '<c r="B3" t="inlineStr"><is><r><t>内联</t></r><r><t>富文本</t></r></is></c>'
        '<c r="C3" t="b"><v>0</v></c>'
        '<c r="D3"><v>10</v></c>'
        '<c r="E3" s="1"><v>45292.5</v></c>'
        '<c r="F3" t="s"><v>3</v></c>'
        '<c r="G3" t="e"><v>#N/A</v></c>'
        '<c r="H3" s="2"><v>45292</v></c>'
        '</row>'
        '</sheetData></worksheet>'
    )
    entries = '<sheet name="数据" sheetId="1" r:id="rId1"/>'
    write_zip("xlsx_edgecases.xlsx", minimal_pkg(sheet, entries, shared, styles))


def save_xlsx_misc():
    # 工作簿部件不在标准路径，通过 _rels/.rels officeDocument 指向 custom/book.xml
    write_zip("xlsx_alt_path.xlsx", {
        "_rels/.rels": '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="/custom/book.xml"/></Relationships>',
        "custom/book.xml": '<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="自定义路径" sheetId="1" r:id="rId1"/></sheets></workbook>',
        "custom/_rels/book.xml.rels": '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="sheets/s1.xml"/></Relationships>',
        "custom/sheets/s1.xml": '<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>列A</t></is></c><c r="B1" t="inlineStr"><is><t>列B</t></is></c></row><row r="2"><c r="A2" t="inlineStr"><is><t>值1</t></is></c><c r="B2"><v>7</v></c></row></sheetData></worksheet>',
    })
    write_zip("xlsx_no_workbook.xlsx", {"hello.txt": "not an excel workbook"})
    (OUT_DIR / "xlsx_corrupt.xlsx").write_bytes(b"PK\x03\x04not a real zip stream")
    hidden_sheet = '<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>a</t></is></c><c r="B1" t="inlineStr"><is><t>b</t></is></c></row><row r="2"><c r="A2"><v>1</v></c><c r="B2"><v>2</v></c></row></sheetData></worksheet>'
    write_zip("xlsx_all_hidden.xlsx", minimal_pkg(hidden_sheet, '<sheet name="隐藏" sheetId="1" state="hidden" r:id="rId1"/>'))
    empty_sheet = '<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData/></worksheet>'
    write_zip("xlsx_empty.xlsx", minimal_pkg(empty_sheet, '<sheet name="空表" sheetId="1" r:id="rId1"/>'))


def save_xlsx_perf():
    wb = openpyxl.Workbook(write_only=True)
    ws = wb.create_sheet("大批量")
    ws.append(["编号", "区域", "金额", "数量", "是否完成"])
    for i in range(1, 2001):
        ws.append([i, f"区域{i % 20}", round(i * 1.25, 2), i % 100, i % 2 == 0])
    wb.save(OUT_DIR / "xlsx_perf_2000.xlsx")


def save_xls_basic():
    import xlwt
    wb = xlwt.Workbook(encoding="utf-8")
    ws = wb.add_sheet("基础数据")
    headers = ["姓名", "年龄", "销售额", "是否VIP", "日期", "时间"]
    for c, h in enumerate(headers):
        ws.write(0, c, h)
    date_style = xlwt.easyxf(num_format_str="YYYY-MM-DD")
    dt_style = xlwt.easyxf(num_format_str="YYYY-MM-DD HH:MM:SS")
    rows = [
        ["张三", 28, 1234.5, True, datetime.datetime(2023, 5, 1), datetime.datetime(2023, 5, 1, 9, 30)],
        ["李四", 35, 98765.25, False, datetime.datetime(2024, 1, 15), datetime.datetime(2024, 1, 15, 14, 5, 6)],
        ["王五", 42, 500, True, datetime.datetime(2022, 12, 31), datetime.datetime(2022, 12, 31, 0, 0)],
    ]
    for r, row in enumerate(rows, start=1):
        ws.write(r, 0, row[0])
        ws.write(r, 1, row[1])
        ws.write(r, 2, row[2])
        ws.write(r, 3, row[3])
        ws.write(r, 4, row[4], date_style)
        ws.write(r, 5, row[5], dt_style)
    wb.save(str(OUT_DIR / "xls_basic.xls"))


def save_xls_sheets():
    import xlwt
    wb = xlwt.Workbook(encoding="utf-8")
    ws1 = wb.add_sheet("汇总")
    ws1.write(0, 0, "地区"); ws1.write(0, 1, "金额")
    ws1.write(1, 0, "华东"); ws1.write(1, 1, 100)
    ws1.write(2, 0, "华北"); ws1.write(2, 1, 200)
    ws2 = wb.add_sheet("隐藏表")
    ws2.write(0, 0, "秘密"); ws2.write(0, 1, "值")
    ws2.write(1, 0, "A"); ws2.write(1, 1, 1)
    ws2.visibility = 1
    ws3 = wb.add_sheet("明细")
    ws3.write(0, 0, "产品"); ws3.write(0, 1, "数量")
    ws3.write(1, 0, "苹果"); ws3.write(1, 1, 3)
    ws3.write(2, 0, "香蕉"); ws3.write(2, 1, 5)
    wb.save(str(OUT_DIR / "xls_sheets.xls"))


def save_xls_long_string():
    import xlwt
    wb = xlwt.Workbook(encoding="utf-8")
    ws = wb.add_sheet("长文本")
    ws.write(0, 0, "文本"); ws.write(0, 1, "编号")
    ws.write(1, 0, "测" * 9000)
    ws.write(1, 1, 1)
    ws.write(2, 0, "短文本")
    ws.write(2, 1, 2)
    wb.save(str(OUT_DIR / "xls_long_string.xls"))


def save_xls_empty():
    import xlwt
    wb = xlwt.Workbook(encoding="utf-8")
    wb.add_sheet("空表")
    wb.save(str(OUT_DIR / "xls_empty.xls"))


def _dir_entry(name, etype, start, size, child=0xFFFFFFFF):
    buf = bytearray(128)
    enc = name.encode("utf-16le") + bytes(2)
    buf[:len(enc)] = enc
    struct.pack_into("<H", buf, 64, len(enc))
    buf[66] = etype
    buf[67] = 1
    struct.pack_into("<I", buf, 68, 0xFFFFFFFF)
    struct.pack_into("<I", buf, 72, 0xFFFFFFFF)
    struct.pack_into("<I", buf, 76, child)
    struct.pack_into("<I", buf, 116, start & 0xFFFFFFFF)
    struct.pack_into("<Q", buf, 120, size)
    return bytes(buf)


def _cfb_header(num_fat, first_dir, first_minifat, num_minifat, difat_first):
    h = bytearray(512)
    h[0:8] = bytes([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1])
    struct.pack_into("<H", h, 24, 0x003E)
    struct.pack_into("<H", h, 26, 3)
    struct.pack_into("<H", h, 28, 0xFFFE)
    struct.pack_into("<H", h, 30, 9)
    struct.pack_into("<H", h, 32, 6)
    struct.pack_into("<I", h, 44, num_fat)
    struct.pack_into("<I", h, 48, first_dir)
    struct.pack_into("<I", h, 56, 4096)
    struct.pack_into("<I", h, 60, first_minifat)
    struct.pack_into("<I", h, 64, num_minifat)
    struct.pack_into("<I", h, 68, 0xFFFFFFFE)
    struct.pack_into("<I", h, 72, 0)
    for i in range(109):
        struct.pack_into("<I", h, 76 + i * 4, difat_first if i == 0 else 0xFFFFFFFF)
    return bytes(h)


def build_cfb(workbook_stream, regular=False):
    if not regular and len(workbook_stream) < 4096:
        nmini = (len(workbook_stream) + 63) // 64
        mini_padded = workbook_stream + bytes(nmini * 64 - len(workbook_stream))
        arr = [0xFFFFFFFF] * 128
        for i in range(nmini):
            arr[i] = i + 1 if i + 1 < nmini else 0xFFFFFFFE
        mini_fat = struct.pack("<128I", *arr)
        container_sectors = (len(mini_padded) + 511) // 512
        container = mini_padded + bytes(container_sectors * 512 - len(mini_padded))
        fat = [0xFFFFFFFD, 0xFFFFFFFE, 0xFFFFFFFE]
        for i in range(container_sectors):
            fat.append(3 + i + 1 if i + 1 < container_sectors else 0xFFFFFFFE)
        fat += [0xFFFFFFFF] * (128 - len(fat))
        dir_sec = _dir_entry("Root Entry", 5, 3, len(mini_padded), child=1) + _dir_entry("Workbook", 2, 0, len(workbook_stream)) + bytes(256)
        body = struct.pack("<128I", *fat) + dir_sec + mini_fat + container
        return _cfb_header(1, 1, 2, 1, 0) + body
    nsec = (len(workbook_stream) + 511) // 512
    if nsec * 512 < 4096:
        nsec = 8
    padded = workbook_stream + bytes(nsec * 512 - len(workbook_stream))
    fat = [0xFFFFFFFD, 0xFFFFFFFE]
    for i in range(nsec):
        fat.append(2 + i + 1 if i + 1 < nsec else 0xFFFFFFFE)
    fat += [0xFFFFFFFF] * (128 - len(fat))
    dir_sec = _dir_entry("Root Entry", 5, 0xFFFFFFFE, 0) + _dir_entry("Workbook", 2, 2, len(padded)) + bytes(256)
    return _cfb_header(1, 1, 0xFFFFFFFE, 0, 0) + struct.pack("<128I", *fat) + dir_sec + padded


def _rec(rid, data):
    return struct.pack("<HH", rid, len(data)) + data


def _bof(dt):
    return _rec(0x0809, struct.pack("<HHHHII", 0x0600, dt, 0x0DBB, 0x07CD, 0, 0))


BIFF_EOF = _rec(0x000A, b"")


def _xl_str(s, high=None):
    if high is None:
        high = any(ord(ch) > 255 for ch in s)
    if high:
        body = s.encode("utf-16le")
        flags = 1
    else:
        body = bytes(ord(ch) & 0xFF for ch in s)
        flags = 0
    return struct.pack("<HB", len(s), flags) + body


def _short_str(s):
    high = any(ord(ch) > 255 for ch in s)
    if high:
        body = s.encode("utf-16le")
        flags = 1
    else:
        body = bytes(ord(ch) & 0xFF for ch in s)
        flags = 0
    return struct.pack("<BB", len(s), flags) + body


def _xf(ifmt):
    buf = bytearray(20)
    struct.pack_into("<HH", buf, 0, 0, ifmt)
    return _rec(0x00E0, bytes(buf))


def _rk_int(v):
    return ((v << 2) & 0xFFFFFFFF) | 2


def _rk_double(v):
    bits = struct.unpack("<Q", struct.pack("<d", v))[0]
    return (bits >> 32) & 0xFFFFFFFC


def _labelsst(r, c, xf, idx):
    return _rec(0x00FD, struct.pack("<HHHI", r, c, xf, idx))


def _label(r, c, xf, s):
    return _rec(0x0204, struct.pack("<HHH", r, c, xf) + _xl_str(s))


def _number(r, c, xf, v):
    return _rec(0x0203, struct.pack("<HHH", r, c, xf) + struct.pack("<d", v))


def _rk_rec(r, c, xf, rk):
    return _rec(0x027E, struct.pack("<HHHI", r, c, xf, rk))


def _mulrk(r, c0, pairs):
    data = struct.pack("<HH", r, c0)
    for xf, rk in pairs:
        data += struct.pack("<HI", xf, rk)
    data += struct.pack("<H", c0 + len(pairs) - 1)
    return _rec(0x00BD, data)


def _boolerr(r, c, xf, b, err=0):
    return _rec(0x0205, struct.pack("<HHHBB", r, c, xf, 1 if b else 0, err))


def _formula_tail(r, c, xf, result8):
    data = struct.pack("<HHH", r, c, xf) + result8 + struct.pack("<H", 0) + struct.pack("<I", 0) + struct.pack("<H", 0)
    return _rec(0x0006, data)


def _formula_num(r, c, xf, v):
    return _formula_tail(r, c, xf, struct.pack("<d", v))


def _formula_special(r, c, xf, kind, val=0):
    return _formula_tail(r, c, xf, bytes([kind, 0, val, 0, 0, 0, 0xFF, 0xFF]))


def _string_rec(s):
    return _rec(0x0207, _xl_str(s))


def save_xls_crafted():
    texts = ["文本", "跨记录继续的字符串ABC", "数值", "日期", "标志", "多值"]
    encoded = [_xl_str(t, high=True) for t in texts]
    s1 = encoded[1]
    first_block = struct.pack("<II", 6, 6) + encoded[0] + s1[:3] + s1[3:7]
    cont_block = bytes([1]) + s1[7:] + b"".join(encoded[2:])
    sst_records = _rec(0x00FC, first_block) + _rec(0x003C, cont_block)

    fmt1 = _rec(0x041E, struct.pack("<H", 164) + _xl_str("yyyy年m月d日"))
    fmt2 = _rec(0x041E, struct.pack("<H", 165) + _xl_str("0.00"))
    datemode = _rec(0x0022, struct.pack("<H", 0))
    xfs = _xf(0) + _xf(164) + _xf(165)
    prefix = _bof(0x0005) + datemode + fmt1 + fmt2 + xfs + sst_records
    bs_offset_field = len(prefix) + 4
    bs_rec = _rec(0x0085, struct.pack("<IBB", 0, 0, 0) + _short_str("数据"))
    globals_ = bytearray(prefix + bs_rec + BIFF_EOF)

    sheet = _bof(0x0010)
    sheet += _labelsst(0, 0, 0, 0) + _labelsst(0, 1, 0, 2) + _labelsst(0, 2, 0, 3) + _labelsst(0, 3, 0, 4)
    sheet += _labelsst(1, 0, 0, 1) + _number(1, 1, 0, 3.14) + _number(1, 2, 1, 45292.0) + _boolerr(1, 3, 0, True)
    sheet += _label(2, 0, 0, "内联文本") + _rk_rec(2, 1, 0, _rk_int(12345)) + _number(2, 2, 2, 45000.5) + _boolerr(2, 3, 0, False)
    sheet += _labelsst(3, 0, 0, 5) + _mulrk(3, 1, [(0, _rk_int(10)), (0, _rk_double(20.5)), (0, _rk_int(3000))])
    sheet += _label(4, 0, 0, "公式") + _formula_num(4, 1, 0, 2.5) + _formula_special(4, 2, 0, 0) + _string_rec("公式串") + _formula_special(4, 3, 0, 1, 1)
    sheet += BIFF_EOF
    struct.pack_into("<I", globals_, bs_offset_field, len(globals_))
    stream = bytes(globals_) + sheet
    (OUT_DIR / "xls_crafted.xls").write_bytes(build_cfb(stream, regular=False))


def save_xls_errors():
    enc_stream = _bof(0x0005) + _rec(0x002F, struct.pack("<HH", 1, 1)) + BIFF_EOF
    (OUT_DIR / "xls_encrypted.xls").write_bytes(build_cfb(enc_stream, regular=True))
    biff5_stream = _rec(0x0809, struct.pack("<HHHHII", 0x0500, 0x0005, 0x0DBB, 0x07CD, 0, 0)) + BIFF_EOF
    (OUT_DIR / "xls_biff5.xls").write_bytes(build_cfb(biff5_stream, regular=True))
    (OUT_DIR / "xls_corrupt.xls").write_bytes(bytes([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]) + bytes(600))


def main():
    save_xlsx_basic()
    save_xlsx_sheets()
    save_xlsx_sparse_merge()
    save_xlsx_custom_dates()
    save_xlsx_1904()
    save_xlsx_edgecases()
    save_xlsx_misc()
    save_xlsx_perf()
    save_xls_basic()
    save_xls_sheets()
    save_xls_long_string()
    save_xls_empty()
    save_xls_crafted()
    save_xls_errors()
    for p in sorted(OUT_DIR.iterdir()):
        print(f"{p.name:32s} {p.stat().st_size:8d} bytes")


if __name__ == "__main__":
    main()
