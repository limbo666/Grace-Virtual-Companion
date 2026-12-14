#!/usr/bin/env python3
"""Batch-converts verified WanGP MP4 videos (indices 4..32, skipping duplicate #12)."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from video_to_sprite import convert_video


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    videos_dir = root / "Assets" / "Videos"
    vids = sorted(videos_dir.glob("*.mp4"), key=lambda p: p.stat().st_mtime)

    # (0-based index, id, display_name, category, fps, loop, mirror, speed_x, anchor)
    jobs = [
        (3,  "black_idle_turn_360",            "Turn 360",                "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (4,  "black_emote_look_back_tease",    "Look Back Tease",         "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (5,  "black_trans_stand_to_hip",       "Stand to Hip",            "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (6,  "black_sit_floor_down",           "Sit Floor Down",          "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
        (7,  "black_idle_hair_flip",           "Hair Flip Wink",          "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (8,  "black_sit_ledge_dangle",         "Sit Ledge Dangle",        "Sit",     16.0, True,  False, 0.0,   "LedgeTop"),
        (9,  "black_move_walk",                "Walk",                    "Move",    16.0, True,  True,  62.0,  "BottomCenter"),
        (10, "black_sit_floor_standup",        "Sit Floor Standup",       "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
        # index 11 is duplicate of standup; skipped
        (12, "black_state_lie_down",           "Lie Down Sleep",          "State",   16.0, False, False, 0.0,   "BottomCenter"),
        (13, "black_react_wave_greet",         "Wave Greet",              "React",   16.0, False, False, 0.0,   "BottomCenter"),
        (14, "black_emote_dance",              "Dance",                   "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (15, "black_physics_held_dangle",      "Held Dangle",             "Physics", 16.0, True,  False, 0.0,   "Center"),
        (16, "black_move_run",                 "Run",                     "Move",    16.0, True,  True,  145.0, "BottomCenter"),
        (17, "black_trans_hip_to_crossed",     "Hip to Crossed",          "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (18, "black_trans_crossed_to_stand",   "Crossed to Stand",        "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (19, "black_idle_phone_scroll",        "Phone Scroll",            "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (20, "black_state_wake_up",            "Wake Up",                 "State",   16.0, False, False, 0.0,   "BottomCenter"),
        (21, "black_react_happy_hearts",       "Happy Hearts",            "React",   16.0, False, False, 0.0,   "BottomCenter"),
        (22, "black_physics_freefall",         "Freefall",                "Physics", 16.0, True,  True,  0.0,   "Center"),
        (23, "black_emote_turn_tease_360",     "Turn Tease 360",          "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (24, "black_emote_happy_hops",         "Happy Hops",              "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (25, "black_react_happy_claps",        "Happy Claps",             "React",   16.0, False, False, 0.0,   "BottomCenter"),
        (26, "black_emote_knock_glass",        "Knock Glass (Attention)", "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (27, "black_emote_playful_twerk_wink", "Playful Twerk Wink",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
        (28, "black_idle_shy_cover_mouth",     "Shy Cover Mouth",         "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
        (29, "black_sit_floor_idle",           "Sit Floor Idle",          "Sit",     16.0, True,  False, 0.0,   "BottomCenter"),
        (30, "black_pose_squat_to_sit",        "Hop to Floor Sit",        "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
        (31, "black_pose_squat_to_ledge",      "Hop to Ledge Sit",        "Sit",     16.0, False, False, 0.0,   "LedgeTop"),
    ]

    for idx, anim_id, display_name, category, fps, loop, mirror, speed_x, anchor in jobs:
        if idx >= len(vids):
            print(f"[SKIP] Missing video index {idx + 1}")
            continue
        convert_video(
            video_path=vids[idx],
            anim_id=anim_id,
            display_name=display_name,
            outfit="black",
            category=category,
            fps=fps,
            is_looping=loop,
            allow_mirror=mirror,
            move_speed_x=speed_x,
            anchor=anchor,
            step=1,
            workspace_root=root,
        )

    print(f"Batch complete: converted {len(jobs)} videos.")


if __name__ == "__main__":
    main()
