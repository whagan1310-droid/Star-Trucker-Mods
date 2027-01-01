"""Build THE CAPN 2048 Star Strip atlas in the vanilla windscreen layout."""
from __future__ import annotations

import os

from PIL import Image, ImageDraw

ROOT = r"C:\Users\EVH71\Desktop\Star-Trucker-Mods"
SRC = os.path.join(ROOT, r"MY-Mods\Cab-Custom'z\star-strips")
OUT = os.path.join(ROOT, r"MY-Mods\Cab-Custom'z\CabCustomz\Assets")
ATLAS_SIZE = 2048
THUMB_SIZE = 512
KNOCK_THRESH = 22
STRIP_FILL = (8, 10, 14, 255)
LINE_COLOR = (214, 196, 154, 255)

# Mesh UV islands. High V is the front windscreen: x ±0.96, z 6.22-6.42.
# Low V bands sit on the side windows. Wrap bands are the cab edges.
FRONT_BANDS = [
    (0.8696, 0.9888),
]
SIDE_BANDS = [
    (0.0286, 0.1451),
    (0.1653, 0.2817),
]
WRAP_BANDS = [
    (0.3054, 0.4202),
    (0.4451, 0.5610),
    (0.5859, 0.7036),
    (0.7290, 0.8462),
]
# Wrap bands stay blank. Side windows only sample about U 0.04-0.77.
# Monster and Gam3rGoon use about 68% of the strip height, then shrink only
# if needed to stay inside the visible glass with the same kind of side margin.
SIDE_VISIBLE_U0 = 0.04
SIDE_VISIBLE_U1 = 0.77
SIDE_SAFE_U0 = 0.12
SIDE_SAFE_U1 = 0.69
SIDE_CENTER_U = 0.405
SIDE_LOCKUP_HEIGHT = 0.68


def knock_bg(im: Image.Image) -> Image.Image:
    im = im.convert("RGBA")
    pix = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = pix[x, y]
            if a == 0:
                continue
            if (
                abs(r - 26) <= KNOCK_THRESH
                and abs(g - 26) <= KNOCK_THRESH
                and abs(b - 30) <= KNOCK_THRESH
            ) or (r <= 12 and g <= 12 and b <= 12):
                pix[x, y] = (0, 0, 0, 0)
    return im


def crop_opaque(im: Image.Image) -> Image.Image:
    bbox = im.getbbox()
    return im.crop(bbox) if bbox else im


def knock_edge_black(im: Image.Image, thresh: int = 18) -> Image.Image:
    im = im.convert("RGBA")
    pix = im.load()
    w, h = im.size
    seen = set()
    stack = [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]
    while stack:
        x, y = stack.pop()
        if (x, y) in seen or x < 0 or y < 0 or x >= w or y >= h:
            continue
        seen.add((x, y))
        r, g, b, a = pix[x, y]
        if a == 0 or (r <= thresh and g <= thresh and b <= thresh):
            pix[x, y] = (0, 0, 0, 0)
            stack.extend(((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
    return crop_opaque(im)


def fit_height(im: Image.Image, height: int, resample=Image.Resampling.LANCZOS) -> Image.Image:
    height = max(1, height)
    scale = height / im.height
    width = max(1, int(round(im.width * scale)))
    return im.resize((width, height), resample)


def fit_box(im: Image.Image, max_w: int, max_h: int) -> Image.Image:
    scale = min(max_w / im.width, max_h / im.height)
    size = (max(1, int(round(im.width * scale))), max(1, int(round(im.height * scale))))
    return im.resize(size, Image.Resampling.LANCZOS)


def band_rect(v0: float, v1: float) -> tuple[int, int]:
    # Unity V=0 is the bottom of the texture; image Y=0 is the top.
    top = int(round((1.0 - v1) * ATLAS_SIZE))
    bottom = int(round((1.0 - v0) * ATLAS_SIZE))
    return top, max(top + 1, bottom)


def draw_strip(atlas: Image.Image, top: int, bottom: int) -> None:
    draw = ImageDraw.Draw(atlas)
    draw.rectangle((0, top, ATLAS_SIZE - 1, bottom - 1), fill=STRIP_FILL)
    line_y = bottom - max(2, (bottom - top) // 10)
    draw.rectangle((int(ATLAS_SIZE * 0.04), line_y, int(ATLAS_SIZE * 0.96), line_y + 2), fill=LINE_COLOR)


def make_lockup(
    skull: Image.Image,
    banner: Image.Image,
    band_h: int,
    max_w: int,
    extra: Image.Image | None = None,
) -> Image.Image:
    inner_h = max(8, int(band_h * 0.78))
    skull_fit = fit_height(skull, inner_h)
    banner_h = max(6, int(inner_h * 0.62))
    banner_fit = fit_height(banner, banner_h)
    extra_fit = None
    if extra is not None:
        extra_fit = fit_height(extra, inner_h, Image.Resampling.NEAREST)
    gap = max(10, inner_h // 5)
    parts = [banner_fit, skull_fit]
    if extra_fit is not None:
        parts.append(extra_fit)
    parts.append(banner_fit)
    width = sum(part.width for part in parts) + gap * (len(parts) - 1)
    height = max(part.height for part in parts)
    lockup = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    x = 0
    for part in parts:
        y = (height - part.height) // 2
        lockup.alpha_composite(part, (x, y))
        x += part.width + gap
    if lockup.width > max_w:
        resample = Image.Resampling.NEAREST if extra is not None else Image.Resampling.LANCZOS
        scale = min(max_w / lockup.width, inner_h / lockup.height)
        size = (max(1, int(round(lockup.width * scale))), max(1, int(round(lockup.height * scale))))
        lockup = lockup.resize(size, resample)
    return lockup


def paste_centered(atlas: Image.Image, sprite: Image.Image, top: int, bottom: int) -> None:
    x = (ATLAS_SIZE - sprite.width) // 2
    y = top + ((bottom - top) - sprite.height) // 2
    atlas.alpha_composite(sprite, (x, y))


def build_atlas(skull: Image.Image, banner: Image.Image, extra: Image.Image | None = None) -> Image.Image:
    atlas = Image.new("RGBA", (ATLAS_SIZE, ATLAS_SIZE), (0, 0, 0, 255))
    max_w = int(ATLAS_SIZE * 0.90)

    for v0, v1 in FRONT_BANDS + SIDE_BANDS + WRAP_BANDS:
        top, bottom = band_rect(v0, v1)
        draw_strip(atlas, top, bottom)

    # Capn2 is only for the front windscreen center. Side windows keep Capn3.
    # THE-CAPN-MY-CAPN adds capn4 beside that same center lockup.
    for v0, v1 in FRONT_BANDS:
        top, bottom = band_rect(v0, v1)
        lockup = make_lockup(skull, banner, bottom - top, max_w, extra)
        paste_centered(atlas, lockup, top, bottom)

    for v0, v1 in SIDE_BANDS:
        top, bottom = band_rect(v0, v1)
        wordmark = fit_height(banner, max(8, int((bottom - top) * 0.55)))
        paste_centered(atlas, wordmark, top, bottom)

    return atlas


def build_thumbnail(skull: Image.Image, banner: Image.Image, extra: Image.Image | None = None) -> Image.Image:
    thumb = Image.new("RGBA", (THUMB_SIZE, THUMB_SIZE), (0, 0, 0, 255))
    draw = ImageDraw.Draw(thumb)
    band_top = 156
    band_bottom = 356
    draw.rectangle((0, band_top, THUMB_SIZE - 1, band_bottom - 1), fill=STRIP_FILL)
    draw.rectangle((18, band_bottom - 12, THUMB_SIZE - 19, band_bottom - 9), fill=LINE_COLOR)
    lockup = make_lockup(skull, banner, band_bottom - band_top, int(THUMB_SIZE * 0.96), extra)
    x = (THUMB_SIZE - lockup.width) // 2
    y = band_top + ((band_bottom - band_top) - lockup.height) // 2
    thumb.alpha_composite(lockup, (x, y))
    return thumb


def make_row(images: list[Image.Image], band_h: int, max_w: int) -> Image.Image:
    inner_h = max(8, int(band_h * 0.78))
    parts = [fit_height(im, inner_h) for im in images]
    gap = max(10, inner_h // 5)
    width = sum(part.width for part in parts) + gap * (len(parts) - 1)
    height = max(part.height for part in parts)
    row = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    x = 0
    for part in parts:
        y = (height - part.height) // 2
        row.alpha_composite(part, (x, y))
        x += part.width + gap
    if row.width > max_w:
        row = fit_box(row, max_w, inner_h)
    return row


def make_side_lockup(
    monster: Image.Image,
    goon: Image.Image,
    band_h: int,
    max_w: int,
) -> Image.Image:
    inner_h = max(8, int(band_h * SIDE_LOCKUP_HEIGHT))
    parts = [
        fit_height(monster, max(8, int(inner_h * 0.82))),
        fit_height(goon, inner_h),
    ]
    gap = max(8, inner_h // 8)
    width = sum(part.width for part in parts) + gap * (len(parts) - 1)
    height = max(part.height for part in parts)
    row = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    x = 0
    for part in parts:
        row.alpha_composite(part, (x, (height - part.height) // 2))
        x += part.width + gap
    if row.width > max_w or row.height > inner_h:
        row = fit_box(row, max_w, inner_h)
    return row


def paste_side_lockup(atlas: Image.Image, sprite: Image.Image, top: int, bottom: int) -> None:
    safe_left = int(round(SIDE_SAFE_U0 * ATLAS_SIZE))
    safe_right = int(round(SIDE_SAFE_U1 * ATLAS_SIZE))
    center_x = int(round(SIDE_CENTER_U * ATLAS_SIZE))
    x = center_x - sprite.width // 2
    x = max(safe_left, min(x, safe_right - sprite.width))
    y = top + max(0, ((bottom - top) - sprite.height) // 2 - max(2, (bottom - top) // 16))
    atlas.alpha_composite(sprite, (x, y))


def build_g3g_atlas(
    left: Image.Image,
    center: Image.Image,
    monster: Image.Image,
    goon: Image.Image,
) -> Image.Image:
    atlas = Image.new("RGBA", (ATLAS_SIZE, ATLAS_SIZE), (0, 0, 0, 255))
    max_w = int(ATLAS_SIZE * 0.90)

    for v0, v1 in FRONT_BANDS + SIDE_BANDS + WRAP_BANDS:
        top, bottom = band_rect(v0, v1)
        draw_strip(atlas, top, bottom)

    # Front windscreen: g3g-2, g3g, g3g-2.
    for v0, v1 in FRONT_BANDS:
        top, bottom = band_rect(v0, v1)
        lockup = make_row([left, center, left], bottom - top, max_w)
        paste_centered(atlas, lockup, top, bottom)

    # All wrap bands stay blank.
    side_max_w = int(round((SIDE_SAFE_U1 - SIDE_SAFE_U0) * ATLAS_SIZE))

    # Side windows: Monster and Gam3rGoon, kept at the sizes that already fit.
    for v0, v1 in SIDE_BANDS:
        top, bottom = band_rect(v0, v1)
        lockup = make_side_lockup(monster, goon, bottom - top, side_max_w)
        paste_side_lockup(atlas, lockup, top, bottom)

    return atlas


def build_g3g_thumbnail(left: Image.Image, center: Image.Image) -> Image.Image:
    thumb = Image.new("RGBA", (THUMB_SIZE, THUMB_SIZE), (0, 0, 0, 255))
    draw = ImageDraw.Draw(thumb)
    band_top = 156
    band_bottom = 356
    draw.rectangle((0, band_top, THUMB_SIZE - 1, band_bottom - 1), fill=STRIP_FILL)
    draw.rectangle((18, band_bottom - 12, THUMB_SIZE - 19, band_bottom - 9), fill=LINE_COLOR)
    lockup = make_row([left, center, left], band_bottom - band_top, int(THUMB_SIZE * 0.96))
    x = (THUMB_SIZE - lockup.width) // 2
    y = band_top + ((band_bottom - band_top) - lockup.height) // 2
    thumb.alpha_composite(lockup, (x, y))
    return thumb


def band_preview(atlas: Image.Image) -> Image.Image:
    v0, v1 = FRONT_BANDS[0]
    top, bottom = band_rect(v0, v1)
    return atlas.crop((0, top, ATLAS_SIZE, bottom))


def side_preview(atlas: Image.Image) -> Image.Image:
    v0, v1 = SIDE_BANDS[-1]
    top, bottom = band_rect(v0, v1)
    left = int(round(SIDE_VISIBLE_U0 * ATLAS_SIZE))
    right = int(round(SIDE_VISIBLE_U1 * ATLAS_SIZE))
    return atlas.crop((left, top, right, bottom))


def write_strip(prefix: str, skull: Image.Image, banner: Image.Image, extra: Image.Image | None = None) -> None:
    atlas = build_atlas(skull, banner, extra)
    thumb = build_thumbnail(skull, banner, extra)
    preview = band_preview(atlas)
    atlas_path = os.path.join(OUT, prefix + "_Atlas.png")
    thumb_path = os.path.join(OUT, prefix + "_Thumbnail.png")
    preview_path = os.path.join(OUT, prefix + "_BandPreview.png")
    atlas.save(atlas_path)
    thumb.save(thumb_path)
    preview.save(preview_path)
    print("wrote", atlas_path, atlas.size)
    print("wrote", thumb_path, thumb.size)
    print("wrote", preview_path, preview.size)


def main() -> None:
    os.makedirs(OUT, exist_ok=True)
    skull = crop_opaque(knock_bg(Image.open(os.path.join(SRC, "capn2.png"))))
    banner = crop_opaque(knock_bg(Image.open(os.path.join(SRC, "capn3.png"))))
    # capn4 is a tiny framed pixel icon. Keep the frame and scale with nearest neighbor.
    extra = Image.open(os.path.join(SRC, "capn4.png")).convert("RGBA")
    write_strip("THE_CAPN", skull, banner)
    write_strip("THE_CAPN_MY_CAPN", skull, banner, extra)

    g3g_side = Image.open(os.path.join(SRC, "g3g-2.jpg")).convert("RGBA")
    g3g_center = Image.open(os.path.join(SRC, "g3g.jpg")).convert("RGBA")
    g3g_monster = knock_edge_black(Image.open(os.path.join(SRC, "MonsterAndMonster1.png")))
    g3g_goon = Image.open(os.path.join(SRC, "Gam3rGoon-logo.jpg")).convert("RGBA")
    g3g_atlas = build_g3g_atlas(g3g_side, g3g_center, g3g_monster, g3g_goon)
    g3g_thumb = build_g3g_thumbnail(g3g_side, g3g_center)
    g3g_atlas.save(os.path.join(OUT, "G_3_G_Atlas.png"))
    g3g_thumb.save(os.path.join(OUT, "G_3_G_Thumbnail.png"))
    band_preview(g3g_atlas).save(os.path.join(OUT, "G_3_G_BandPreview.png"))
    side_preview(g3g_atlas).save(os.path.join(OUT, "G_3_G_SidePreview.png"))
    print("wrote G_3_G atlas", g3g_atlas.size)
    print("wrote G_3_G thumbnail", g3g_thumb.size)


if __name__ == "__main__":
    main()
