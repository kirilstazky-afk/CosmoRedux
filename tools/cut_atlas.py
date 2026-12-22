import json
import os
import sys
import glob
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CANDIDATES = [os.path.join(ROOT, "original_atlas.png")] + sorted(
    glob.glob(os.path.join(ROOT, "file_*.png"))
)
SRC = next((p for p in CANDIDATES if os.path.isfile(p)), os.path.join(ROOT, "original_atlas.png"))

OUT_DIR = os.path.join(ROOT, "Skins")
CUT_DIR = os.path.join(OUT_DIR, "cut")
PREVIEW = os.path.join(ROOT, "preview_sheet.png")

BG_THRESHOLD = 14
MIN_ITEM_PIXELS = 350
PAD = 2

ROW_CATEGORIES = [
    "Tops", "Tops", "Hoodies", "Hoodies", "Hoodies",
    "Pants", "Pants", "Belts", "Chains", "Shoes",
    "Head", "Bags/Wings"
]


def detect_background(arr):
    corners = np.concatenate([
        arr[:20, :20].reshape(-1, 3),
        arr[:20, -20:].reshape(-1, 3),
        arr[-20:, :20].reshape(-1, 3),
        arr[-20:, -20:].reshape(-1, 3),
    ], axis=0)
    return np.median(corners, axis=0)


def find_runs(has):
    runs = []
    start = None
    for i, v in enumerate(has):
        if v and start is None:
            start = i
        elif not v and start is not None:
            runs.append((start, i - 1))
            start = None
    if start is not None:
        runs.append((start, len(has) - 1))
    return runs


def main():
    if not os.path.isfile(SRC):
        print("Atlas not found - creating empty Skins folder")
        os.makedirs(OUT_DIR, exist_ok=True)
        Image.new("RGBA", (64, 64), (43, 43, 43, 255)).save(os.path.join(OUT_DIR, "atlas.png"))
        with open(os.path.join(OUT_DIR, "atlas.json"), "w", encoding="utf-8") as f:
            json.dump({"Items": []}, f)
        sys.exit(0)

    print("Using atlas:", SRC)
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(CUT_DIR, exist_ok=True)

    img = Image.open(SRC).convert("RGBA")
    arr = np.array(img)
    rgb = arr[..., :3].astype(np.int16)
    alpha = arr[..., 3]

    bg = detect_background(rgb)
    diff = np.max(np.abs(rgb - bg), axis=2)
    mask = (diff > BG_THRESHOLD) & (alpha > 16)

    mask = ndimage.binary_dilation(mask, iterations=2)
    mask = ndimage.binary_fill_holes(mask)
    mask = ndimage.binary_erosion(mask, iterations=2)

    row_has = mask.any(axis=1)
    row_runs = find_runs(row_has)
    print("Rows found:", len(row_runs))

    items = []
    for r_idx, (y0, y1) in enumerate(row_runs):
        if y1 - y0 < 8:
            continue
        band = mask[y0:y1 + 1, :]
        col_runs = find_runs(band.any(axis=0))
        category = ROW_CATEGORIES[r_idx] if r_idx < len(ROW_CATEGORIES) else "Atlas"

        for c_idx, (x0, x1) in enumerate(col_runs):
            if x1 - x0 < 8:
                continue
            sub = mask[y0:y1 + 1, x0:x1 + 1]
            if sub.sum() < MIN_ITEM_PIXELS:
                continue
            ys, xs = np.where(sub)
            if len(xs) == 0:
                continue
            bx0 = max(0, x0 + xs.min() - PAD)
            by0 = max(0, y0 + ys.min() - PAD)
            bx1 = min(arr.shape[1] - 1, x0 + xs.max() + PAD)
            by1 = min(arr.shape[0] - 1, y0 + ys.max() + PAD)
            w = bx1 - bx0 + 1
            h = by1 - by0 + 1
            if w < 12 or h < 12:
                continue

            item_id = f"r{r_idx:02d}_c{c_idx:02d}"
            crop = img.crop((bx0, by0, bx1 + 1, by1 + 1))
            crop.save(os.path.join(CUT_DIR, f"{item_id}.png"))

            items.append({
                "Id": item_id,
                "Name": f"{category} {c_idx + 1}",
                "Category": category,
                "Row": r_idx,
                "Col": c_idx,
                "X": int(bx0), "Y": int(by0),
                "W": int(w), "H": int(h),
            })

    print("Items cut:", len(items))

    cols = 20
    rows = (len(items) + cols - 1) // cols if items else 1
    cell_w = (max((it["W"] for it in items), default=64) + 8)
    cell_h = (max((it["H"] for it in items), default=64) + 8)

    atlas = Image.new("RGBA", (cols * cell_w, rows * cell_h), (43, 43, 43, 255))
    packed = []
    for i, it in enumerate(items):
        gx = (i % cols) * cell_w
        gy = (i // cols) * cell_h
        crop = img.crop((it["X"], it["Y"], it["X"] + it["W"], it["Y"] + it["H"]))
        ox = gx + (cell_w - it["W"]) // 2
        oy = gy + (cell_h - it["H"]) // 2
        atlas.paste(crop, (ox, oy), crop)
        packed.append({
            "Id": it["Id"], "Name": it["Name"], "Category": it["Category"],
            "X": ox, "Y": oy, "W": it["W"], "H": it["H"],
        })

    atlas.save(os.path.join(OUT_DIR, "atlas.png"))
    with open(os.path.join(OUT_DIR, "atlas.json"), "w", encoding="utf-8") as f:
        json.dump({"Items": packed}, f, ensure_ascii=False, indent=2)

    thumb = 96
    pcols = 16
    prows = (len(items) + pcols - 1) // pcols if items else 1
    sheet = Image.new("RGB", (pcols * thumb, prows * thumb), (30, 30, 30))
    for i, it in enumerate(items):
        crop = img.crop((it["X"], it["Y"], it["X"] + it["W"], it["Y"] + it["H"]))
        crop.thumbnail((thumb - 6, thumb - 6))
        gx = (i % pcols) * thumb + (thumb - crop.width) // 2
        gy = (i // pcols) * thumb + (thumb - crop.height) // 2
        sheet.paste(crop, (gx, gy), crop)
    sheet.save(PREVIEW)

    print("Done: Skins/atlas.png, Skins/atlas.json, Skins/cut/, preview_sheet.png")


if __name__ == "__main__":
    main()
