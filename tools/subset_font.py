"""Rebuilds the browser CJK font subset from the Noto Sans SC variable font.

The subset contains:
  * printable ASCII (0x20-0x7E);
  * common CJK punctuation, units and UI symbols;
  * every character found in ``.cs`` / ``.awaui`` files under ``src/AwaLens`` and
    ``src/AwaLens.Core`` (``bin`` / ``obj`` skipped);
  * every character found in ``.csv`` files inside any ``SampleData`` folder of
    those two projects, so built-in sample datasets render even before the UI
    mentions them.

Usage:
    python tools/subset_font.py
    python tools/subset_font.py --source "C:\\Windows\\Fonts\\NotoSansSC-VF.ttf" --weight 500

The script is idempotent: identical output leaves the existing file untouched.
"""
from __future__ import annotations

import argparse
import os
import sys
import tempfile
import time

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_SOURCE = r"C:\Windows\Fonts\NotoSansSC-VF.ttf"
DEFAULT_OUTPUT = os.path.join(ROOT, "src", "AwaLens.Browser", "wwwroot", "fonts", "NotoSansSC-Medium.ttf")
# 桌面端内嵌字体：额外并入 GB2312 全部 6763 个汉字，保证用户导入的中文 CSV 数据也使用同一字体渲染。
DESKTOP_OUTPUT = os.path.join(ROOT, "src", "AwaLens.Desktop", "Assets", "NotoSansSC-Medium.ttf")
SCAN_ROOTS = ("src/AwaLens", "src/AwaLens.Core")
SKIP_DIRS = {"bin", "obj", ".git", "node_modules"}

# Printable ASCII plus typographic punctuation, arrows, units and UI glyphs that
# the UI composes at runtime (so they may never appear literally in source).
COMMON_SYMBOLS = (
    "·×→←↑↓「」『』（）【】《》〈〉〔〕、。，；：？！…—–―‥“”‘’＂＇"
    "％＋－＝／＜＞＆＃＠￥¥€£¢°℃℉±≈≤≥≠∞√✓✔✕✖▶◀▲△▼▽●○◆◇■□▪▫★☆•"
    "†‡§¶‰′″∶∵∴∼∽①②③④⑤⑥⑦⑧⑨⑩"
)


# Brand vocabulary used by the web splash / welcome copy, kept in the subset even
# if a given string only lives in static HTML at the moment the font is built.
BRAND_TEXT = "AwaLens 数据透视镜 把 CSV 拖进来，30 秒看懂一份数据 本地解析 数据零上传 自动体检 洞察 零代码透视 图表 夜间账本"


def collect_chars() -> set[str]:
    chars: set[str] = set(chr(c) for c in range(0x20, 0x7F))
    chars.update(COMMON_SYMBOLS)
    chars.update(BRAND_TEXT)
    for rel in SCAN_ROOTS:
        base = os.path.join(ROOT, rel)
        if not os.path.isdir(base):
            continue
        for folder, dirs, files in os.walk(base):
            dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
            in_sample_data = "sampledata" in {p.lower() for p in folder.split(os.sep)}
            for name in files:
                lower = name.lower()
                is_text = lower.endswith((".cs", ".awaui"))
                is_sample_csv = in_sample_data and lower.endswith(".csv")
                if not (is_text or is_sample_csv):
                    continue
                try:
                    with open(os.path.join(folder, name), encoding="utf-8-sig", errors="ignore") as f:
                        chars.update(f.read())
                except OSError as exc:  # pragma: no cover - unreadable file: keep going
                    print(f"  ! skipped {os.path.join(folder, name)}: {exc}", file=sys.stderr)
    # Only real printable code points belong in the subset (no BOM / control chars).
    return {c for c in chars if c >= " " and c not in "\ufeff" and not (0x7F <= ord(c) < 0xA0)}


def gb2312_chars() -> set[str]:
    """All 6763 hanzi in GB2312 (level 1 + level 2), decoded from the standard code ranges."""
    out: set[str] = set()
    for hi in range(0xB0, 0xF8):
        for lo in range(0xA1, 0xFF):
            if hi == 0xD7 and lo > 0xF9:
                continue
            try:
                out.add(bytes([hi, lo]).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    return out


def build_subset(source: str, weight: float, text: str) -> TTFont:
    font = TTFont(source, lazy=False)
    # Subset first, then pin the weight axis: shrinking the glyph set before
    # instancing keeps the variable-font interpolation step small and fast.
    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    subsetter = subset.Subsetter(options=options)
    subsetter.populate(text=text)
    subsetter.subset(font)
    instantiateVariableFont(font, {"wght": weight}, inplace=True, updateFontNames=True)
    # Deterministic bytes: never stamp the current time into head.modified, so a
    # rebuild with unchanged sources produces an identical file and is skipped.
    font.recalcTimestamp = False
    font["head"].modified = font["head"].created
    return font


def write_subset(source: str, weight: float, chars: set[str], out: str) -> None:
    text = "".join(sorted(chars))
    cjk = sum(1 for c in chars if ord(c) >= 0x2E80)
    started = time.perf_counter()
    font = build_subset(source, weight, text)
    glyphs = len(font.getGlyphOrder())

    out = os.path.abspath(out)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    fd, tmp_path = tempfile.mkstemp(suffix=".ttf", dir=os.path.dirname(out))
    os.close(fd)
    try:
        font.save(tmp_path)
        tmp_bytes = open(tmp_path, "rb").read()
        old_bytes = None
        if os.path.exists(out):
            with open(out, "rb") as f:
                old_bytes = f.read()
        if old_bytes == tmp_bytes:
            state = "unchanged"
        else:
            os.replace(tmp_path, out)
            state = "updated"
            tmp_path = ""
    finally:
        if tmp_path and os.path.exists(tmp_path):
            os.remove(tmp_path)

    elapsed = time.perf_counter() - started
    try:
        shown = os.path.relpath(out, ROOT)
    except ValueError:  # output on another drive (e.g. --output to %TEMP%)
        shown = out
    print(
        f"{state}: {shown} | {len(chars)} chars ({cjk} CJK) | "
        f"{glyphs} glyphs | {len(tmp_bytes) / 1024:.1f} KB | {elapsed:.1f}s"
    )


def main() -> int:
    parser = argparse.ArgumentParser(description="Rebuild the AwaLens browser / desktop font subsets.")
    parser.add_argument("--source", default=DEFAULT_SOURCE, help="Variable Noto Sans SC font (default: %(default)s)")
    parser.add_argument("--weight", type=float, default=500, help="wght axis value to pin (default: 500)")
    parser.add_argument("--output", default=DEFAULT_OUTPUT, help="Browser subset output TTF path")
    parser.add_argument("--desktop-output", default=DESKTOP_OUTPUT, help="Desktop embedded subset output TTF path")
    parser.add_argument("--target", choices=("both", "browser", "desktop"), default="both", help="Which subset(s) to rebuild")
    args = parser.parse_args()

    if not os.path.exists(args.source):
        print(f"source font not found: {args.source}", file=sys.stderr)
        return 1

    chars = collect_chars()
    if args.target in ("both", "browser"):
        write_subset(args.source, args.weight, chars, args.output)
    if args.target in ("both", "desktop"):
        write_subset(args.source, args.weight, chars | gb2312_chars(), args.desktop_output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
