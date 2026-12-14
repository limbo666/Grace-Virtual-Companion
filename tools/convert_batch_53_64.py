#!/usr/bin/env python3
"""Converts the 12 new WanGP videos (#53-#64) with exact world-space anchors."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from video_to_sprite import convert_video


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    vids = sorted((root / "Assets" / "Videos").glob("*.mp4"), key=lambda p: p.stat().st_mtime)

    jobs = [
        (52, "black_sit_ledge_hair_flip",          "Ledge Hair Flip",        "Sit",     16.0, False, False, 0.0, "BottomCenter"),
        (53, "black_emote_adjust_garter_hip",      "Adjust Garter (Hip)",    "Emote",   16.0, False, False, 0.0, "BottomCenter"),
        (54, "black_idle_crossed_play_necklace",   "Crossed Play Necklace",  "Idle",    16.0, False, False, 0.0, "BottomCenter"),
        (55, "black_sit_ledge_cross_legs",         "Ledge Cross Legs",       "Sit",     16.0, False, False, 0.0, "BottomCenter"),
        (56, "black_emote_squat_hip_sway",         "Squat Hip Sway",         "Emote",   16.0, False, False, 0.0, "BottomCenter"),
        (57, "black_emote_lift_leg_adjust_garters","Lift Leg Adjust Garters","Emote",   16.0, False, False, 0.0, "BottomCenter"),
        (58, "black_trans_walk_turn_180",          "Walk Turn 180",          "Move",    16.0, False, True,  0.0, "BottomCenter"),
        (59, "black_trans_stand_to_walk_v2",       "Stand to Walk v2",       "Move",    16.0, False, True,  0.0, "BottomCenter"),
        (60, "black_trans_walk_to_stand",          "Walk to Stand",          "Move",    16.0, False, True,  0.0, "BottomCenter"),
        (61, "black_trans_walk_to_run",            "Walk to Run",            "Move",    16.0, False, True,  90.0,"BottomCenter"),
        (62, "black_trans_ledge_to_stand",         "Ledge to Stand",         "Sit",     16.0, False, False, 0.0, "BottomCenter"),
        (63, "black_trans_ledge_to_freefall",      "Ledge to Freefall",      "Physics", 16.0, False, False, 0.0, "BottomCenter"),
    ]

    for idx, anim_id, name, cat, fps, loop, mirror, speed_x, anchor in jobs:
        convert_video(
            video_path=vids[idx],
            anim_id=anim_id,
            display_name=name,
            outfit="black",
            category=cat,
            fps=fps,
            is_looping=loop,
            allow_mirror=mirror,
            move_speed_x=speed_x,
            anchor=anchor,
            step=1,
            workspace_root=root,
        )

    print("Batch #53-#64 complete!")


if __name__ == "__main__":
    main()
