import os
import numpy as np
from PIL import Image, ImageOps

CANVAS_W = 480
CANVAS_H = 832
CENTER_X = 240

SRC_DIR = r"d:\Develompent_Working_Folder\05.C#\Grace\Grace Virtual Companion\VideoRefs\Nun"
OUT_DIR = os.path.join(SRC_DIR, "Normalized_480x832")
os.makedirs(OUT_DIR, exist_ok=True)

# Exact anatomical scale parity with Black & Red 480x832 anchors
# (target_height, max_width, bottom_y, out_name)
SPECS = {
    "Grace_Stand_Nun.webp":            (643, 380, 795, "Grace_Stand_Nun.png"),
    "Grace_Stand_Hip_Nun.webp":        (640, 380, 795, "Grace_Stand_Hip_Nun.png"),
    "Grace_Stand_Crossed_Nun.webp":    (669, 380, 795, "Grace_Stand_Crossed_Nun.png"),
    "Grace_Phone_Nun.webp":            (643, 380, 795, "Grace_Phone_Nun.png"),
    "Grace_Read_Book_Nun.webp":        (643, 380, 795, "Grace_Read_Book_Nun.png"),
    "Grace_Walk_Side_Nun.webp":        (629, 380, 795, "Grace_Walk_Side_Nun.png"),
    "Grace_Run_Side_Nun.webp":         (619, 380, 795, "Grace_Run_Side_Nun.png"),
    "Grace_Lean_Wall_Nun.webp":        (660, 380, 795, "Grace_Lean_Wall_Nun.png"),
    "Grace_Happy_Arms_Up_Nun.webp":    (680, 390, 795, "Grace_Happy_Arms_Up_Nun.png"),
    "Grace_Lift_Skirt_Tease_Nun.webp": (650, 380, 795, "Grace_Lift_Skirt_Tease_Nun.png"),
    "Grace_Look_Back_Tease_Nun.webp":  (645, 380, 795, "Grace_Look_Back_Tease_Nun.png"),
    "Grace_Lollipop_Stand_Nun.webp":   (635, 380, 795, "Grace_Lollipop_Stand_Nun.png"),
    "Grace_Bend_Tease_Nun.webp":       (601, 380, 795, "Grace_Bend_Tease_Nun.png"),
    "Grace_Adjust_Stocking_Nun.webp":  (605, 380, 795, "Grace_Adjust_Stocking_Nun.png"),

    # Crouch / Floor / Sleep (anatomically matched to Black & Red)
    "Grace_Squat_Nun.webp":            (450, 360, 795, "Grace_Squat_Nun.png"),
    "Grace_Squat_Wide_Nun.webp":       (450, 370, 795, "Grace_Squat_Wide_Nun.png"),
    "Grace_Sit_Floor_Nun.jpeg":        (417, 380, 795, "Grace_Sit_Floor_Nun.png"),
    "Grace_Sit_Floor_Lean_Nun.webp":   (417, 380, 795, "Grace_Sit_Floor_Lean_Nun.png"),
    "Grace_Sit_Cross_Legged_Nun.webp": (417, 380, 795, "Grace_Sit_Cross_Legged_Nun.png"),
    "Grace_Pray_Kneel_Nun.webp":       (485, 380, 795, "Grace_Pray_Kneel_Nun.png"),
    "Grace_Recline_Side_Nun.webp":     (270, 420, 795, "Grace_Recline_Side_Nun.png"),
    "Grace_Sleep_Nun.webp":            (255, 420, 795, "Grace_Sleep_Nun.png"),

    # Ledge & Airborne
    "Grace_Ledge_Sit_Nun.webp":        (628, 380, 780, "Grace_Ledge_Sit_Nun.png"),
    "Grace_Held_Dangle_Nun.webp":      (622, 380, 744, "Grace_Held_Dangle_Nun.png"),
    "Grace_Freefall_Nun.webp":         (516, 380, 710, "Grace_Freefall_Nun.png"),
}


def flood_fill_white(rgb: np.ndarray, min_c_thresh: int = 226, chroma_thresh: int = 16):
    """Mark border-connected off-white/light-gray pixels as pure background."""
    h, w, _ = rgb.shape
    cmin = rgb.min(axis=2)
    cmax = rgb.max(axis=2)
    is_bg_cand = (cmin >= min_c_thresh) & ((cmax - cmin) <= chroma_thresh)

    visited = np.zeros((h, w), dtype=bool)
    stack = []
    for x in range(w):
        if is_bg_cand[0, x] and not visited[0, x]:
            visited[0, x] = True
            stack.append((0, x))
        if is_bg_cand[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True
            stack.append((h - 1, x))
    for y in range(h):
        if is_bg_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            stack.append((y, 0))
        if is_bg_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            stack.append((y, w - 1))

    while stack:
        cy, cx = stack.pop()
        if cy > 0 and is_bg_cand[cy - 1, cx] and not visited[cy - 1, cx]:
            visited[cy - 1, cx] = True
            stack.append((cy - 1, cx))
        if cy + 1 < h and is_bg_cand[cy + 1, cx] and not visited[cy + 1, cx]:
            visited[cy + 1, cx] = True
            stack.append((cy + 1, cx))
        if cx > 0 and is_bg_cand[cy, cx - 1] and not visited[cy, cx - 1]:
            visited[cy, cx - 1] = True
            stack.append((cy, cx - 1))
        if cx + 1 < w and is_bg_cand[cy, cx + 1] and not visited[cy, cx + 1]:
            visited[cy, cx + 1] = True
            stack.append((cy, cx + 1))

    return visited


def normalize_one(src_name: str, target_h: int, max_w: int, bottom_y: int, out_name: str):
    src_path = os.path.join(SRC_DIR, src_name)
    if not os.path.exists(src_path):
        print(f"MISSING: {src_name}")
        return None

    im_rgba = Image.open(src_path).convert("RGBA")
    alpha = np.array(im_rgba)[..., 3]
    white_bg = Image.new("RGBA", im_rgba.size, (255, 255, 255, 255))
    im = Image.alpha_composite(white_bg, im_rgba).convert("RGB")
    arr = np.array(im)
    arr[alpha < 24] = 255

    # Flood-fill off-white/light-gray (#F2F2F2 from webp) to pure #FFFFFF
    bg_mask = flood_fill_white(arr, min_c_thresh=226, chroma_thresh=16)
    arr[bg_mask] = 255

    fg_mask = ~bg_mask
    row_counts = fg_mask.sum(axis=1)
    col_counts = fg_mask.sum(axis=0)
    ys = np.where(row_counts >= 3)[0]
    xs = np.where(col_counts >= 3)[0]
    if len(xs) == 0 or len(ys) == 0:
        print(f"EMPTY: {src_name}")
        return None

    x0, x1 = int(xs[0]), int(xs[-1]) + 1
    y0, y1 = int(ys[0]), int(ys[-1]) + 1
    fg_w = x1 - x0
    fg_h = y1 - y0

    crop = Image.fromarray(arr[y0:y1, x0:x1], mode="RGB")

    scale = target_h / fg_h
    if fg_w * scale > max_w:
        scale = max_w / fg_w

    new_w = max(1, int(round(fg_w * scale)))
    new_h = max(1, int(round(fg_h * scale)))
    resized = crop.resize((new_w, new_h), Image.Resampling.LANCZOS)

    canvas = Image.new("RGB", (CANVAS_W, CANVAS_H), (255, 255, 255))
    paste_x = max(4, min(CANVAS_W - new_w - 4, CENTER_X - new_w // 2))
    paste_y = max(4, min(CANVAS_H - new_h - 4, bottom_y - new_h))

    canvas.paste(resized, (paste_x, paste_y))
    out_path = os.path.join(OUT_DIR, out_name)
    canvas.save(out_path, "PNG")
    print(f"OK  {out_name:34s} fg={new_w:3d}x{new_h:3d} pos=({paste_x:3d},{paste_y:3d})-({paste_x+new_w:3d},{paste_y+new_h:3d})")
    return out_path


def main():
    walk_right_path = None
    for src_name, (th, mw, by, out_name) in SPECS.items():
        p = normalize_one(src_name, th, mw, by, out_name)
        if out_name == "Grace_Walk_Side_Nun.png":
            walk_right_path = p

    # Create Grace_Walk_Side_Left_Nun.png by mirroring Grace_Walk_Side_Nun.png
    if walk_right_path and os.path.exists(walk_right_path):
        left_im = ImageOps.mirror(Image.open(walk_right_path))
        left_path = os.path.join(OUT_DIR, "Grace_Walk_Side_Left_Nun.png")
        left_im.save(left_path, "PNG")
        print(f"OK  {'Grace_Walk_Side_Left_Nun.png':34s} (mirrored Walk_Side)")

    print(f"\nSaved {len(os.listdir(OUT_DIR))} files to {OUT_DIR}")


if __name__ == "__main__":
    main()
