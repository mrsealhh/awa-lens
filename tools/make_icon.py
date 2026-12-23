"""Generates the AwaLens app icon set (pure Pillow + numpy, no external assets).

Design: "lens + data" -- an amber magnifier ring with three ascending cream bars
sitting inside the lens, on a warm-ink ledger tile. Vector shapes are drawn at
4x supersampling and downsampled with Lanczos for crisp edges at every size.

Usage:
    python tools/make_icon.py
"""
from __future__ import annotations

import os

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = 1024          # master icon size
SS = 4              # supersampling factor
S = OUT * SS        # working canvas size (4096)

# Brand palette
INK_TOP = (39, 36, 31)       # warm ink, lifted near the top-left light
INK_BOT = (19, 18, 16)       # deep ink base
TILE_RADIUS = 230            # rounded-square radius at 1024

AMBER_STOPS = (
    (0.00, (252, 191, 94)),  # warm highlight
    (0.42, (217, 119, 6)),   # brand amber #D97706
    (1.00, (173, 82, 4)),    # deep amber
)
CREAM_TOP = (255, 252, 245)  # #F7F4EE lifted
CREAM_BOT = (236, 227, 208)  # warm paper shadow

# Lens geometry (all in 1024-space)
LENS_CX, LENS_CY = 440.0, 436.0
LENS_R = 272.0
LENS_STROKE = 96.0
HANDLE_HALF = 54.0
HANDLE_START_R = 195.0
HANDLE_END = (826.0, 822.0)

# Bars inside the lens: 3 ascending bars, centred on the lens
BAR_WIDTH = 70.0
BAR_GAP = 36.0
BAR_HEIGHTS = (84.0, 136.0, 188.0)
BAR_RADIUS = 10.0


def px(v: float) -> int:
    return int(round(v * SS))


def _stops_to_image(size, stops, p0, p1):
    """Linear multi-stop gradient rendered at `size`, projected p0 -> p1 (normalised)."""
    w, h = (size, size) if isinstance(size, int) else size
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    dx, dy = (p1[0] - p0[0]) * w, (p1[1] - p0[1]) * h
    t = ((xs - p0[0] * w) * dx + (ys - p0[1] * h) * dy) / (dx * dx + dy * dy)
    t = np.clip(t, 0.0, 1.0)
    out = np.zeros((h, w, 3), dtype=np.float32)
    out[...] = stops[0][1]
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        span = max(1e-6, t1 - t0)
        k = np.clip((t - t0) / span, 0.0, 1.0)[..., None]
        seg = np.array(c0, dtype=np.float32) + (np.array(c1, dtype=np.float32) - np.array(c0, dtype=np.float32)) * k
        mask = (t >= t0)[..., None]
        out = np.where(mask, seg, out)
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGB")


def gradient(size, stops, p0, p1):
    return _stops_to_image(OUT, stops, p0, p1).resize(size, Image.BICUBIC)


def radial_alpha(center, radius, strength, gamma=2.0):
    ys, xs = np.mgrid[0:OUT, 0:OUT].astype(np.float32)
    d = np.hypot(xs - center[0] * OUT, ys - center[1] * OUT) / (radius * OUT)
    a = np.clip(1.0 - d, 0.0, 1.0) ** gamma * strength
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "L").resize((S, S), Image.BILINEAR)


def radial_layer(center, radius, color, strength, gamma=2.0):
    layer = Image.new("RGBA", (S, S), color + (0,))
    layer.putalpha(radial_alpha(center, radius, strength, gamma))
    return layer


def build_master() -> Image.Image:
    # --- Rounded tile ---------------------------------------------------------
    tile_mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(tile_mask).rounded_rectangle([0, 0, S - 1, S - 1], radius=px(TILE_RADIUS), fill=255)

    ink = gradient((S, S), ((0.0, INK_TOP), (1.0, INK_BOT)), (0.18, 0.0), (0.55, 1.0)).convert("RGBA")
    canvas = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    canvas.paste(ink, (0, 0), tile_mask)

    def clip_to_tile(layer):
        return Image.composite(layer, Image.new("RGBA", (S, S), (0, 0, 0, 0)), tile_mask)

    # Warm light pooling behind the lens (top-left) + a whisper of teal (bottom-right).
    canvas.alpha_composite(clip_to_tile(radial_layer((0.30, 0.24), 0.62, (236, 142, 34), 64, gamma=2.2)))
    canvas.alpha_composite(clip_to_tile(radial_layer((0.88, 0.92), 0.50, (15, 118, 110), 34, gamma=2.0)))

    # --- Lens + handle mark mask ---------------------------------------------
    mark = Image.new("L", (S, S), 0)
    md = ImageDraw.Draw(mark)
    cx, cy, r, st = LENS_CX, LENS_CY, LENS_R, LENS_STROKE
    md.ellipse([px(cx - r), px(cy - r), px(cx + r), px(cy + r)], fill=255)
    md.ellipse([px(cx - r + st), px(cy - r + st), px(cx + r - st), px(cy + r - st)], fill=0)

    k = 0.70710678
    hx0, hy0 = cx + HANDLE_START_R * k, cy + HANDLE_START_R * k
    hx1, hy1 = HANDLE_END
    md.line([px(hx0), px(hy0), px(hx1), px(hy1)], fill=255, width=px(HANDLE_HALF * 2))
    hw = HANDLE_HALF
    md.ellipse([px(hx1 - hw), px(hy1 - hw), px(hx1 + hw), px(hy1 + hw)], fill=255)

    # Soft drop shadow beneath the mark.
    blur = mark.filter(ImageFilter.GaussianBlur(px(26)))
    shadow = ImageChops.offset(blur, px(10), px(18)).point(lambda v: int(v * 0.62))
    shadow_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    shadow_layer.putalpha(shadow)
    canvas.alpha_composite(clip_to_tile(shadow_layer))

    # Amber gradient fill for ring + handle.
    amber = gradient(
        (S, S),
        AMBER_STOPS,
        (0.26, 0.20),
        (0.84, 0.80),
    ).convert("RGBA")
    canvas.paste(amber, (0, 0), mark)

    # Subtle inner bevel on the ring: a thin warm highlight riding the upper-left arc.
    hi_mask = Image.new("L", (S, S), 0)
    hm = ImageDraw.Draw(hi_mask)
    hr = r - st * 0.30
    hm.arc([px(cx - hr), px(cy - hr), px(cx + hr), px(cy + hr)], start=188, end=292, fill=150, width=px(11))
    hr2 = r - st * 0.86
    hm.arc([px(cx - hr2), px(cy - hr2), px(cx + hr2), px(cy + hr2)], start=198, end=282, fill=70, width=px(9))
    hi_layer = Image.new("RGBA", (S, S), (255, 232, 190, 0))
    hi_layer.putalpha(Image.composite(hi_mask, Image.new("L", (S, S), 0), mark))
    canvas.alpha_composite(hi_layer)

    # --- Ascending bars inside the lens ---------------------------------------
    bars = Image.new("L", (S, S), 0)
    bd = ImageDraw.Draw(bars)
    total_w = len(BAR_HEIGHTS) * BAR_WIDTH + (len(BAR_HEIGHTS) - 1) * BAR_GAP
    left = cx - total_w / 2.0
    bottom = cy + BAR_HEIGHTS[-1] / 2.0
    for i, h in enumerate(BAR_HEIGHTS):
        x0 = left + i * (BAR_WIDTH + BAR_GAP)
        top = bottom - h
        bd.rounded_rectangle(
            [px(x0), px(top), px(x0 + BAR_WIDTH) - 1, px(bottom) - 1],
            radius=px(BAR_RADIUS),
            fill=255,
        )
    cream = gradient(
        (S, S),
        ((0.0, CREAM_TOP), (1.0, CREAM_BOT)),
        (0.0, cy - BAR_HEIGHTS[-1] / 2.0 - 20),
        (0.0, bottom + 10),
    ).convert("RGBA")
    # A faint warm contact shadow so the bars sit inside the glass.
    bar_shadow = ImageChops.offset(bars.filter(ImageFilter.GaussianBlur(px(12))), px(4), px(8)).point(lambda v: int(v * 0.35))
    bs_layer = Image.new("RGBA", (S, S), (68, 30, 2, 0))
    bs_layer.putalpha(Image.composite(bar_shadow, Image.new("L", (S, S), 0), mark))
    canvas.alpha_composite(bs_layer)
    canvas.paste(cream, (0, 0), bars)

    # --- Tile edge: hairline inner border for a finished, crafted edge --------
    edge = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ed = ImageDraw.Draw(edge)
    inset = 13.0
    ed.rounded_rectangle(
        [px(inset), px(inset), S - 1 - px(inset), S - 1 - px(inset)],
        radius=px(TILE_RADIUS - inset + 4),
        outline=(247, 240, 224, 30),
        width=px(7),
    )
    canvas.alpha_composite(Image.composite(edge, Image.new("RGBA", (S, S), (0, 0, 0, 0)), tile_mask))

    return canvas.resize((OUT, OUT), Image.LANCZOS)


def resize_from(master: Image.Image, size: int) -> Image.Image:
    if size == master.width:
        return master.copy()
    img = master.resize((size, size), Image.LANCZOS)
    # Lanczos ringing can leave faint alpha specks outside the rounded corners.
    alpha = img.getchannel("A").point(lambda v: 0 if v < 8 else v)
    img.putalpha(alpha)
    return img


def save_ico(master: Image.Image, path: str, sizes) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # Pass explicit Lanczos renditions so every ICO entry is crisp and deterministic.
    base = resize_from(master, max(sizes))
    frames = [resize_from(master, s) for s in sorted(sizes)]
    base.save(path, format="ICO", sizes=[(s, s) for s in sorted(sizes)], append_images=frames[1:])


def main() -> None:
    master = build_master()

    assets = os.path.join(ROOT, "assets")
    wwwroot = os.path.join(ROOT, "src", "AwaLens.Browser", "wwwroot")
    icons = os.path.join(wwwroot, "icons")
    os.makedirs(assets, exist_ok=True)
    os.makedirs(icons, exist_ok=True)

    # Master + desktop/readme assets
    master.save(os.path.join(assets, "icon.png"), optimize=True)
    resize_from(master, 256).save(os.path.join(assets, "icon-256.png"), optimize=True)
    save_ico(master, os.path.join(assets, "app.ico"), (16, 24, 32, 48, 64, 128, 256))

    # Web assets
    save_ico(master, os.path.join(wwwroot, "favicon.ico"), (16, 24, 32, 48, 64))
    resize_from(master, 192).save(os.path.join(icons, "icon-192.png"), optimize=True)
    resize_from(master, 512).save(os.path.join(icons, "icon-512.png"), optimize=True)
    resize_from(master, 180).save(os.path.join(icons, "apple-touch-icon.png"), optimize=True)

    print("AwaLens icons written:")
    for rel in (
        "assets/icon.png",
        "assets/icon-256.png",
        "assets/app.ico",
        "src/AwaLens.Browser/wwwroot/favicon.ico",
        "src/AwaLens.Browser/wwwroot/icons/icon-192.png",
        "src/AwaLens.Browser/wwwroot/icons/icon-512.png",
        "src/AwaLens.Browser/wwwroot/icons/apple-touch-icon.png",
    ):
        print(f"  {rel}  ({os.path.getsize(os.path.join(ROOT, rel)):,} bytes)")


if __name__ == "__main__":
    main()
