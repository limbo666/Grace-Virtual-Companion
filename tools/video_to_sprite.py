#!/usr/bin/env python3
"""
Converts a WanGP pure-white-background MP4 video into clean, transparent,
premultiplied-alpha sprite strips at 200px, 280px, and 380px height presets,
and registers/updates the animation in Companions/Grace/companion.json.

Usage:
    python tools/video_to_sprite.py --input "Assets/Videos/clip.mp4" --id black_emote_blow_kiss --category Emote --fps 16
"""

import argparse
import collections
import json
import os
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image


TARGET_HEIGHTS = [200, 280, 380]
CANONICAL_REF_HEIGHT = 704  # Matches AssetPipeline scale convention (480x832 scaled so character ~260px at 280px preset)


def extract_frames(video_path: Path, temp_dir: Path) -> list[Path]:
    pattern = str(temp_dir / "frame_%04d.png")
    cmd = ["ffmpeg", "-y", "-i", str(video_path), "-vsync", "0", pattern]
    res = subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
    if res.returncode != 0:
        raise RuntimeError(f"ffmpeg failed:\n{res.stderr}")
    return sorted(temp_dir.glob("frame_*.png"))


def flood_fill_border(candidate_mask: np.ndarray) -> np.ndarray:
    """Fast BFS flood-fill from image borders inside candidate_mask."""
    h, w = candidate_mask.shape
    bg = np.zeros((h, w), dtype=bool)
    q = collections.deque()

    for x in range(w):
        if candidate_mask[0, x] and not bg[0, x]:
            bg[0, x] = True
            q.append((0, x))
        if candidate_mask[h - 1, x] and not bg[h - 1, x]:
            bg[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if candidate_mask[y, 0] and not bg[y, 0]:
            bg[y, 0] = True
            q.append((y, 0))
        if candidate_mask[y, w - 1] and not bg[y, w - 1]:
            bg[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        y, x = q.popleft()
        if y > 0 and candidate_mask[y - 1, x] and not bg[y - 1, x]:
            bg[y - 1, x] = True
            q.append((y - 1, x))
        if y + 1 < h and candidate_mask[y + 1, x] and not bg[y + 1, x]:
            bg[y + 1, x] = True
            q.append((y + 1, x))
        if x > 0 and candidate_mask[y, x - 1] and not bg[y, x - 1]:
            bg[y, x - 1] = True
            q.append((y, x - 1))
        if x + 1 < w and candidate_mask[y, x + 1] and not bg[y, x + 1]:
            bg[y, x + 1] = True
            q.append((y, x + 1))

    return bg


def remove_white_background(rgb: np.ndarray, remove_holes: bool = True) -> np.ndarray:
    """
    Removes pure-white exterior background using border flood-fill + connected-component
    enclosed-pocket removal + 2px anti-halo matting.
    Preserves internal white eye highlights, teeth, and silver hair highlights.
    """
    h, w, _ = rgb.shape
    r = rgb[:, :, 0].astype(np.int16)
    g = rgb[:, :, 1].astype(np.int16)
    b = rgb[:, :, 2].astype(np.int16)
    min_c = np.minimum(np.minimum(r, g), b)
    max_c = np.maximum(np.maximum(r, g), b)
    chroma = max_c - min_c

    # Exterior white candidate (tolerant to H.264 compression noise & light gray blocks)
    candidate = (min_c >= 198) & (chroma <= 28)
    bg = flood_fill_border(candidate)

    # Smart enclosed-pocket removal (between fingers, arms/torso, hair curls, or legs):
    # catches pockets >= 3 px with median >= 218 whose boundary touches dark ink or colored skin/outfit.
    if remove_holes:
        hole_cand = (min_c >= 210) & (chroma <= 22) & (~bg)
        ys, xs = np.where(hole_cand)
        visited = np.zeros((h, w), dtype=bool)
        for sy, sx in zip(ys.tolist(), xs.tolist()):
            if visited[sy, sx]:
                continue
            comp = [(sy, sx)]
            border_pts = set()
            visited[sy, sx] = True
            q = collections.deque([(sy, sx)])
            while q:
                cy, cx = q.popleft()
                for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                    if 0 <= ny < h and 0 <= nx < w:
                        if not visited[ny, nx] and hole_cand[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                            comp.append((ny, nx))
                        elif not hole_cand[ny, nx] and not bg[ny, nx]:
                            border_pts.add((ny, nx))
            if len(comp) >= 3 and len(border_pts) > 0:
                vals = [int(min_c[py, px]) for py, px in comp]
                med_val = float(np.median(vals))
                contrast_hits = sum(
                    1 for py, px in border_pts if min_c[py, px] < 150 or chroma[py, px] > 20
                )
                contrast_ratio = contrast_hits / len(border_pts)
                if med_val >= 218.0 and contrast_ratio >= 0.45:
                    for py, px in comp:
                        bg[py, px] = True

    # Remove tiny isolated 1-3px foreground noise specks floating in background
    fg_mask = ~bg
    ys_f, xs_f = np.where(fg_mask)
    vis_f = np.zeros((h, w), dtype=bool)
    for sy, sx in zip(ys_f.tolist(), xs_f.tolist()):
        if vis_f[sy, sx]:
            continue
        # Quick 8-neighbor check: if any neighbor is already visited, skip full BFS when large
        comp = [(sy, sx)]
        vis_f[sy, sx] = True
        q = collections.deque([(sy, sx)])
        while q:
            cy, cx = q.popleft()
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and not vis_f[ny, nx] and fg_mask[ny, nx]:
                    vis_f[ny, nx] = True
                    q.append((ny, nx))
                    comp.append((ny, nx))
                    if len(comp) > 4:
                        break
            if len(comp) > 4:
                break
        if len(comp) <= 3:
            for py, px in comp:
                bg[py, px] = True

    alpha = np.where(bg, 0, 255).astype(np.uint8)

    # Detect 1px and 2px edge bands touching background for aggressive white-halo removal
    edge1 = np.zeros_like(bg)
    edge1[:-1, :] |= bg[1:, :]
    edge1[1:, :] |= bg[:-1, :]
    edge1[:, :-1] |= bg[:, 1:]
    edge1[:, 1:] |= bg[:, :-1]
    edge1 &= ~bg

    edge2 = np.zeros_like(bg)
    edge2[:-1, :] |= edge1[1:, :]
    edge2[1:, :] |= edge1[:-1, :]
    edge2[:, :-1] |= edge1[:, 1:]
    edge2[:, 1:] |= edge1[:, :-1]
    edge2 &= ~(bg | edge1)

    fringe1 = edge1 & (min_c >= 150) & (chroma <= 34)
    if np.any(fringe1):
        t = np.clip((204.0 - min_c[fringe1]) / (204.0 - 115.0), 0.0, 1.0)
        alpha[fringe1] = (t * 255.0).astype(np.uint8)

    fringe2 = edge2 & (min_c >= 188) & (chroma <= 28)
    if np.any(fringe2):
        t2 = np.clip((218.0 - min_c[fringe2]) / (218.0 - 165.0), 0.15, 1.0)
        alpha[fringe2] = (t2 * 255.0).astype(np.uint8)

    # Un-premultiply white matte from fringe RGB and clamp neutral white spillover
    out_rgb = rgb.astype(np.float32)
    all_fringe = fringe1 | fringe2
    if np.any(all_fringe):
        a = np.maximum(alpha[all_fringe].astype(np.float32) / 255.0, 0.12)[:, None]
        fg = (out_rgb[all_fringe] - (1.0 - a) * 255.0) / a
        out_rgb[all_fringe] = np.clip(fg, 0.0, 220.0)

    rgba = np.empty((h, w, 4), dtype=np.uint8)
    rgba[:, :, :3] = out_rgb.astype(np.uint8)
    rgba[:, :, 3] = alpha
    return rgba


def resize_premultiplied(img: Image.Image, target_w: int, target_h: int) -> Image.Image:
    """Resizes RGBA image with premultiplied alpha to avoid edge halos."""
    arr = np.asarray(img, dtype=np.float32)
    a = arr[:, :, 3:4] / 255.0
    premul = arr.copy()
    premul[:, :, :3] *= a
    premul_img = Image.fromarray(np.clip(premul, 0, 255).astype(np.uint8), mode="RGBA")
    resized = premul_img.resize((target_w, target_h), resample=Image.Resampling.LANCZOS)
    r_arr = np.asarray(resized, dtype=np.float32)
    ra = r_arr[:, :, 3:4] / 255.0
    out = r_arr.copy()
    nonzero = ra[:, :, 0] > 0.004
    out[nonzero, :3] = np.clip(r_arr[nonzero, :3] / ra[nonzero], 0, 255)
    out[~nonzero, :3] = 0
    return Image.fromarray(out.astype(np.uint8), mode="RGBA")


def convert_video(
    video_path: Path,
    anim_id: str,
    display_name: str,
    outfit: str,
    category: str,
    fps: float,
    is_looping: bool,
    allow_mirror: bool,
    move_speed_x: float,
    anchor: str,
    step: int,
    workspace_root: Path,
) -> None:
    output_root = workspace_root / "Companions" / "Grace"
    sprites_root = output_root / "sprites"
    file_name = f"{anim_id}.png"

    with tempfile.TemporaryDirectory() as tmp:
        tmp_dir = Path(tmp)
        print(f"Extracting frames from {video_path.name}...")
        frame_paths = extract_frames(video_path, tmp_dir)
        if step > 1:
            frame_paths = frame_paths[::step]
        frame_count = len(frame_paths)
        print(f"  Using {frame_count} frames (step={step}). Removing white background...")

        rgba_frames: list[np.ndarray] = []
        min_x, min_y = 99999, 99999
        max_x, max_y = 0, 0

        for idx, fp in enumerate(frame_paths):
            rgb = np.asarray(Image.open(fp).convert("RGB"))
            rgba = remove_white_background(rgb, remove_holes=True)
            rgba_frames.append(rgba)

            # Ignore tiny 1px noise specks when measuring union bounding box
            row_counts = (rgba[:, :, 3] > 64).sum(axis=1)
            col_counts = (rgba[:, :, 3] > 64).sum(axis=0)
            ys = np.where(row_counts >= 3)[0]
            xs = np.where(col_counts >= 3)[0]
            if xs.size > 0 and ys.size > 0:
                min_x = min(min_x, int(xs.min()))
                max_x = max(max_x, int(xs.max()))
                min_y = min(min_y, int(ys.min()))
                max_y = max(max_y, int(ys.max()))

            if (idx + 1) % 10 == 0 or idx == frame_count - 1:
                print(f"    Keyed {idx + 1}/{frame_count} frames...")

        src_h, src_w = rgba_frames[0].shape[:2]
        pad = 4
        min_x = max(0, min_x - pad)
        min_y = max(0, min_y - pad)
        max_x = min(src_w - 1, max_x + pad)
        max_y = min(src_h - 1, max_y + pad)

        crop_w = max_x - min_x + 1
        crop_h = max_y - min_y + 1
        baseline_off = (src_h - 1) - max_y

        metrics_by_height = {}
        # Scale factor anchored to Grace's standing height inside 480x832 (~704px tall)
        for target_h in TARGET_HEIGHTS:
            scale = target_h / float(CANONICAL_REF_HEIGHT)
            dst_w = max(1, int(round(crop_w * scale)))
            dst_h = max(1, int(round(crop_h * scale)))

            strip = Image.new("RGBA", (dst_w * frame_count, dst_h), (0, 0, 0, 0))
            for i, rgba in enumerate(rgba_frames):
                cropped = Image.fromarray(rgba[min_y : max_y + 1, min_x : max_x + 1], mode="RGBA")
                resized = resize_premultiplied(cropped, dst_w, dst_h)
                strip.paste(resized, (i * dst_w, 0))

            out_dir = sprites_root / str(target_h)
            out_dir.mkdir(parents=True, exist_ok=True)
            out_path = out_dir / file_name
            strip.save(out_path, optimize=True)

            metrics_by_height[str(target_h)] = {
                "FrameWidth": dst_w,
                "FrameHeight": dst_h,
                "FrameCount": frame_count,
                "BaselineOffsetFromBottom": int(round(baseline_off * scale)),
                "AnchorOffsetX": int(round((min_x - 240) * scale)),
                "AnchorOffsetY": int(round((max_y - 795) * scale)),
            }

        # Update companion.json
        manifest_path = output_root / "companion.json"
        with open(manifest_path, "r", encoding="utf-8") as f:
            manifest = json.load(f)

        new_entry = {
            "Id": anim_id,
            "DisplayName": display_name,
            "Outfit": outfit,
            "Category": category,
            "FileName": file_name,
            "FrameCount": frame_count,
            "LoopStartFrame": 0,
            "LoopEndFrame": frame_count - 1,
            "Fps": fps,
            "IsLooping": is_looping,
            "AllowMirror": allow_mirror,
            "MoveSpeedX": move_speed_x,
            "Anchor": anchor,
            "Weight": 16,
            "MetricsByHeight": metrics_by_height,
        }

        replaced = False
        for idx, entry in enumerate(manifest["Animations"]):
            if entry["Id"].lower() == anim_id.lower():
                manifest["Animations"][idx] = new_entry
                replaced = True
                break
        if not replaced:
            manifest["Animations"].append(new_entry)

        with open(manifest_path, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2)

        print(
            f"  [DONE] {anim_id}: {frame_count} frames, crop={crop_w}x{crop_h}, "
            f"280px={metrics_by_height['280']['FrameWidth']}x{metrics_by_height['280']['FrameHeight']} -> updated companion.json"
        )


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True)
    parser.add_argument("--id", required=True)
    parser.add_argument("--name", default=None)
    parser.add_argument("--outfit", default="black")
    parser.add_argument("--category", default="Emote")
    parser.add_argument("--fps", type=float, default=16.0)
    parser.add_argument("--loop", action="store_true")
    parser.add_argument("--mirror", action="store_true")
    parser.add_argument("--speed-x", type=float, default=0.0)
    parser.add_argument("--anchor", default="BottomCenter")
    parser.add_argument("--step", type=int, default=1, help="Keep every Nth frame (1=all, 2=half)")
    args = parser.parse_args()

    workspace_root = Path(__file__).resolve().parent.parent
    display_name = args.name or args.id.replace("_", " ").title()
    convert_video(
        video_path=Path(args.input),
        anim_id=args.id,
        display_name=display_name,
        outfit=args.outfit,
        category=args.category,
        fps=args.fps,
        is_looping=args.loop,
        allow_mirror=args.mirror,
        move_speed_x=args.speed_x,
        anchor=args.anchor,
        step=args.step,
        workspace_root=workspace_root,
    )


if __name__ == "__main__":
    main()
