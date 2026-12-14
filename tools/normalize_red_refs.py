import os
import numpy as np
from PIL import Image

CANVAS_W = 480
CANVAS_H = 832
GROUND_Y = 795
CENTER_X = 240

SRC_DIR = r"d:\Develompent_Working_Folder\05.C#\Grace\Grace Virtual Companion\VideoRefs\New Red"
OUT_DIR = os.path.join(SRC_DIR, "Normalized_480x832")
os.makedirs(OUT_DIR, exist_ok=True)

# Target foreground sizes & vertical anchors matched directly to VideoRefs/*_Black.png
# (target_height, target_width_max, bottom_y_or_None, out_name)
SPECS = {
    # Core standing & locomotion (matched to Black foreground heights)
    "Grace_Red_Standing.png":                  (643, 380, 795, "Grace_Stand_Red.png"),
    "Grace_Stand_Hip_Red.png":                 (640, 380, 795, "Grace_Stand_Hip_Red.png"),
    "Grace_Stand_Crossed_Red.png":             (669, 380, 795, "Grace_Stand_Crossed_Red.png"),
    "Grace_Stand_Crossed_Adjust_Strap_Red.png":(665, 380, 795, "Grace_Stand_Crossed_Adjust_Strap_Red.png"),
    "Grace_Lean_Wall_Red.png":                 (660, 380, 795, "Grace_Lean_Wall_Red.png"),
    "Grace_Phone_Red.png":                     (643, 380, 795, "Grace_Phone_Red.png"),
    "Grace_Red _Walking_Right.png":            (629, 380, 795, "Grace_Walk_Side_Red.png"),
    "Grace_Red _Walking_Left.png":             (629, 380, 795, "Grace_Walk_Side_Left_Red.png"),
    "Grace_Run_Side_Red.png":                  (619, 380, 795, "Grace_Run_Side_Red.png"),
    "Grace_Red_Bend.png":                      (601, 380, 795, "Grace_Bend_Tease_Red.png"),
    "Grace_Bend_Forward_Wink_Red.png":         (605, 380, 795, "Grace_Bend_Forward_Wink_Red.png"),

    # Crouch / Floor / Sleep (anatomically matched to Black!)
    "Grace_Squat_Red.png":                     (450, 360, 795, "Grace_Squat_Red.png"),
    "Grace_Sit_Floor_Red.png":                 (417, 380, 795, "Grace_Sit_Floor_Red.png"),
    "Grace_Sit_Floor_Lean_Red.png":            (417, 380, 795, "Grace_Sit_Floor_Lean_Red.png"),
    "Grace_Kneel_Pose_Red.png":                (495, 380, 795, "Grace_Kneel_Pose_Red.png"),
    "Grace_All_Fours_Red.png":                 (365, 380, 795, "Grace_All_Fours_Red.png"),
    "Grace_Recline_Side_Red.png":              (320, 410, 795, "Grace_Recline_Side_Red.png"),
    "Grace_Sleep_Red.png":                     (255, 420, 795, "Grace_Sleep_Red.png"),

    # Ledge & Airborne
    "Grace_Ledge_Sit_Red.png":                 (628, 380, 780, "Grace_Ledge_Sit_Red.png"),
    "Grace_Hang_Ledge_Red.png":                (628, 380, 740, "Grace_Hang_Ledge_Red.png"),
    "Grace_Freefall_Red.png":                  (516, 380, 710, "Grace_Freefall_Red.png"),
    "Grace_Held_Dangle_Red.png":               (622, 380, 744, "Grace_Held_Dangle_Red.png"),
}


def flood_fill_white(rgb: np.ndarray, min_c_thresh: int = 232, chroma_thresh: int = 18):
    """Mark border-connected near-white pixels as pure background."""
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
        return

    im_rgba = Image.open(src_path).convert("RGBA")
    # Composite RGBA onto pure white so transparent backgrounds never turn black
    alpha = np.array(im_rgba)[..., 3]
    white_bg = Image.new("RGBA", im_rgba.size, (255, 255, 255, 255))
    im = Image.alpha_composite(white_bg, im_rgba).convert("RGB")
    arr = np.array(im)
    # Also remove any isolated semi-transparent fringe specks left from cutout
    arr[alpha < 24] = 255

    # Clean border-connected near-white to pure #FFFFFF
    bg_mask = flood_fill_white(arr, min_c_thresh=232, chroma_thresh=18)
    arr[bg_mask] = 255

    # Tight foreground bbox using non-background mask
    fg_mask = ~bg_mask
    # Guard against stray 1-2px noise
    row_counts = fg_mask.sum(axis=1)
    col_counts = fg_mask.sum(axis=0)
    ys = np.where(row_counts >= 3)[0]
    xs = np.where(col_counts >= 3)[0]
    if len(xs) == 0 or len(ys) == 0:
        print(f"EMPTY: {src_name}")
        return

    x0, x1 = int(xs[0]), int(xs[-1]) + 1
    y0, y1 = int(ys[0]), int(ys[-1]) + 1
    fg_w = x1 - x0
    fg_h = y1 - y0

    crop = Image.fromarray(arr[y0:y1, x0:x1], mode="RGB")

    # Compute uniform scale matching target height while clamping to max width
    scale = target_h / fg_h
    if fg_w * scale > max_w:
        scale = max_w / fg_w

    new_w = max(1, int(round(fg_w * scale)))
    new_h = max(1, int(round(fg_h * scale)))
    resized = crop.resize((new_w, new_h), Image.Resampling.LANCZOS)

    canvas = Image.new("RGB", (CANVAS_W, CANVAS_H), (255, 255, 255))
    paste_x = CENTER_X - new_w // 2
    paste_y = bottom_y - new_h

    # Clamp inside canvas with at least 4px margin if needed
    paste_x = max(4, min(CANVAS_W - new_w - 4, paste_x))
    paste_y = max(4, min(CANVAS_H - new_h - 4, paste_y))

    canvas.paste(resized, (paste_x, paste_y))
    out_path = os.path.join(OUT_DIR, out_name)
    canvas.save(out_path, "PNG")
    print(
        f"OK  {out_name:42s} fg={new_w:3d}x{new_h:3d} "
        f"pos=({paste_x:3d},{paste_y:3d})-({paste_x+new_w:3d},{paste_y+new_h:3d}) "
        f"scale={scale:.3f}"
    )


def main():
    for src_name, (th, mw, by, out_name) in SPECS.items():
        normalize_one(src_name, th, mw, by, out_name)
    print(f"\nSaved {len(os.listdir(OUT_DIR))} files to {OUT_DIR}")


if __name__ == "__main__":
    main()
