#!/usr/bin/env python3
"""
Computes exact universal world-space AnchorOffsetX and AnchorOffsetY
for all 31 WanGP video-converted animations relative to (WORLD_ORIGIN_X=240, WORLD_ORIGIN_Y=795)
inside the original 480x832 video coordinate space, eliminating ALL scene-to-scene jumps.
"""

import json
import subprocess
import sys
from io import BytesIO
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from video_to_sprite import remove_white_background, CANONICAL_REF_HEIGHT, TARGET_HEIGHTS

WORLD_ORIGIN_X = 240
WORLD_ORIGIN_Y = 795

# Map 0-based video index -> animation Id
VIDEO_MAP = [
    (0,  "black_emote_blow_kiss"),
    (1,  "black_emote_adjust_garter"),
    (2,  "black_emote_bend_tease"),
    (3,  "black_idle_turn_360"),
    (4,  "black_emote_look_back_tease"),
    (5,  "black_trans_stand_to_hip"),
    (6,  "black_sit_floor_down"),
    (7,  "black_idle_hair_flip"),
    (8,  "black_sit_ledge_dangle"),
    (9,  "black_move_walk"),
    (10, "black_sit_floor_standup"),
    (12, "black_state_lie_down"),
    (13, "black_react_wave_greet"),
    (14, "black_emote_dance"),
    (15, "black_physics_held_dangle"),
    (16, "black_move_run"),
    (17, "black_trans_hip_to_crossed"),
    (18, "black_trans_crossed_to_stand"),
    (19, "black_idle_phone_scroll"),
    (20, "black_state_wake_up"),
    (21, "black_react_happy_hearts"),
    (22, "black_physics_freefall"),
    (23, "black_emote_turn_tease_360"),
    (24, "black_emote_happy_hops"),
    (25, "black_react_happy_claps"),
    (26, "black_emote_knock_glass"),
    (27, "black_emote_playful_twerk_wink"),
    (28, "black_idle_shy_cover_mouth"),
    (29, "black_sit_floor_idle"),
    (30, "black_pose_squat_to_sit"),
    (31, "black_pose_squat_to_ledge"),
]


def grab_raw_frame(video_path: Path, frame_idx: int) -> np.ndarray:
    cmd = [
        "ffmpeg", "-v", "error", "-i", str(video_path),
        "-vf", f"select=eq(n\\,{frame_idx})", "-vframes", "1",
        "-f", "image2pipe", "-vcodec", "png", "-"
    ]
    raw = subprocess.check_output(cmd)
    return np.asarray(Image.open(BytesIO(raw)).convert("RGB"))


def find_frame0_bbox(rgba: np.ndarray) -> tuple[int, int, int, int]:
    row_counts = (rgba[:, :, 3] > 64).sum(axis=1)
    col_counts = (rgba[:, :, 3] > 64).sum(axis=0)
    ys = np.where(row_counts >= 3)[0]
    xs = np.where(col_counts >= 3)[0]
    return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    videos_dir = root / "Assets" / "Videos"
    vids = sorted(videos_dir.glob("*.mp4"), key=lambda p: p.stat().st_mtime)
    manifest_path = root / "Companions" / "Grace" / "companion.json"

    with open(manifest_path, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    by_id = {a["Id"]: a for a in manifest["Animations"]}

    print(f"Calibrating exact world-space anchors against (originX={WORLD_ORIGIN_X}, originY={WORLD_ORIGIN_Y})...")
    for idx, anim_id in VIDEO_MAP:
        anim = by_id.get(anim_id)
        if not anim:
            continue

        # Key frame 0 of the source video to find its EXACT pixel position in 480x832
        raw_f0 = grab_raw_frame(vids[idx], 0)
        rgba_f0 = remove_white_background(raw_f0, remove_holes=True)
        rx0, ry0, rx1, ry1 = find_frame0_bbox(rgba_f0)

        # Load frame 0 of the converted 280px sprite strip to find where the character sits inside the cropped cell
        met280 = anim["MetricsByHeight"]["280"]
        fw = met280["FrameWidth"]
        fh = met280["FrameHeight"]
        strip = Image.open(root / "Companions" / "Grace" / "sprites" / "280" / anim["FileName"])
        f0_crop = np.asarray(strip.crop((0, 0, fw, fh)))
        cx0, cy0, cx1, cy1 = find_frame0_bbox(f0_crop)

        scale280 = 280.0 / float(CANONICAL_REF_HEIGHT)
        # In raw 480x832 space, where was the cropped frame's LEFT edge (min_x) and BOTTOM edge (max_y)?
        est_crop_min_x = rx0 - (cx0 / scale280)
        est_crop_max_y = ry1 + ((fh - 1 - cy1) / scale280)

        for target_h in TARGET_HEIGHTS:
            scale = target_h / float(CANONICAL_REF_HEIGHT)
            met = anim["MetricsByHeight"][str(target_h)]
            # AnchorOffsetX: left edge of cropped frame relative to WORLD_ORIGIN_X (240)
            # AnchorOffsetY: bottom edge of cropped frame relative to WORLD_ORIGIN_Y (795)
            met["AnchorOffsetX"] = int(round((est_crop_min_x - WORLD_ORIGIN_X) * scale))
            met["AnchorOffsetY"] = int(round((est_crop_max_y - WORLD_ORIGIN_Y) * scale))

        ox = anim["MetricsByHeight"]["280"]["AnchorOffsetX"]
        oy = anim["MetricsByHeight"]["280"]["AnchorOffsetY"]
        print(f"  [LOCKED] {anim_id:<32} raw_f0=({rx0:3d},{ry1:3d}) cell_f0=({cx0:2d},{cy1:3d}) -> offset=({ox:+4d},{oy:+4d})")

    # Keep black_state_sleep perfectly synced with black_state_lie_down!
    lie = by_id["black_state_lie_down"]
    sleep = by_id["black_state_sleep"]
    sleep["FileName"] = lie["FileName"]
    sleep["FrameCount"] = lie["FrameCount"]
    sleep["LoopStartFrame"] = 40
    sleep["LoopEndFrame"] = 48
    sleep["Fps"] = 5.0
    sleep["IsLooping"] = True
    sleep["MetricsByHeight"] = lie["MetricsByHeight"]
    print(f"  [SYNCED] black_state_sleep -> mirrors black_state_lie_down frames 40..48")

    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    print("Done! All 31 WanGP animations are now mathematically locked to world origin (240, 795).")


if __name__ == "__main__":
    main()
