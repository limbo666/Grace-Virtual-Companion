#!/usr/bin/env python3
"""
Converts completed WanGP MP4s in Assets/Videos_Nun/ into 200/280/380px
premultiplied-alpha sprite strips and registers them in Companions/Grace/companion.json.
"""

import json
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from video_to_sprite import convert_video


# (mp4_stem, anim_id, display_name, category, is_looping, allow_mirror, move_speed_x, anchor)
JOBS = [
    ("nun_idle_breathe_blink",          "nun_idle_breathe_blink",          "Idle Breathe Blink",      "Idle",    True,  False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_hip",          "nun_trans_stand_to_hip",          "Stand to Hip",            "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_hip_to_crossed",        "nun_trans_hip_to_crossed",        "Hip to Crossed",          "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_crossed_to_stand",      "nun_trans_crossed_to_stand",      "Crossed to Stand",        "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_hip_to_stand",          "nun_trans_hip_to_stand",          "Hip to Stand",            "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_walk",         "nun_trans_stand_to_walk_v2",      "Stand to Walk",           "Move",    False, True,  0.0,   "BottomCenter"),
    ("nun_move_walk",                   "nun_move_walk",                   "Walk",                    "Move",    True,  True,  52.0,  "BottomCenter"),
    ("nun_trans_walk_to_stand",         "nun_trans_walk_to_stand",         "Walk to Stand",           "Move",    False, True,  0.0,   "BottomCenter"),
    ("nun_trans_walk_to_run",           "nun_trans_walk_to_run",           "Walk to Run",             "Move",    False, True,  82.0,  "BottomCenter"),
    ("nun_move_run",                    "nun_move_run",                    "Run",                     "Move",    True,  True,  122.0, "BottomCenter"),
    ("nun_trans_walk_to_hip",           "nun_trans_walk_to_hip",           "Walk to Hip",             "Move",    False, True,  0.0,   "BottomCenter"),
    ("nun_trans_walk_turn_180",         "nun_trans_walk_turn_180",         "Walk Turn 180",           "Move",    False, True,  0.0,   "BottomCenter"),
    ("nun_trans_stand_to_phone",        "nun_trans_stand_to_phone",        "Pull Out Phone",          "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_idle_phone_scroll",           "nun_idle_phone_scroll",           "Phone Scroll",            "Idle",    True,  False, 0.0,   "BottomCenter"),
    ("nun_trans_phone_to_stand",        "nun_trans_phone_to_stand",        "Put Phone Away",          "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_squat",        "nun_trans_stand_to_squat",        "Stand to Squat",          "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_trans_squat_to_stand",        "nun_trans_squat_to_stand",        "Squat to Stand",          "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_pose_squat_to_sit",           "nun_pose_squat_to_sit",           "Squat to Floor Sit",      "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_sit_floor_down",              "nun_sit_floor_down",              "Sit Floor Down",          "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_sit_floor_idle",              "nun_sit_floor_idle",              "Sit Floor Idle",          "Sit",     True,  False, 0.0,   "BottomCenter"),
    ("nun_sit_floor_standup",           "nun_sit_floor_standup",           "Sit Floor Standup",       "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_state_lie_down",              "nun_state_lie_down",              "Lie Down Sleep",          "State",   False, False, 0.0,   "BottomCenter"),
    ("nun_state_wake_up",               "nun_state_wake_up",               "Wake Up",                 "State",   False, False, 0.0,   "BottomCenter"),
    ("nun_sit_ledge_dangle",            "nun_sit_ledge_dangle",            "Sit Ledge Dangle",        "Sit",     True,  False, 0.0,   "LedgeTop"),
    ("nun_trans_ledge_to_stand",        "nun_trans_ledge_to_stand",        "Ledge to Stand",          "Sit",     False, False, 0.0,   "BottomCenter"),
    ("nun_trans_freefall_to_squat",     "nun_trans_freefall_to_squat",     "Freefall to Squat",       "Physics", False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_lift_skirt",   "nun_trans_stand_to_lift_skirt",   "Lift Skirt Tease",        "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_lift_skirt_to_stand",   "nun_trans_lift_skirt_to_stand",   "Lift Skirt to Stand",     "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_look_back",    "nun_trans_stand_to_look_back",    "Look Back Tease",         "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_look_back_to_stand",    "nun_trans_look_back_to_stand",    "Look Back to Stand",      "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_bend_tease",   "nun_trans_stand_to_bend_tease",   "Bend Tease",              "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_bend_tease_to_stand",   "nun_trans_bend_tease_to_stand",   "Bend Tease to Stand",     "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_adjust_stocking", "nun_trans_stand_to_adjust_stocking", "Adjust Stocking",   "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_adjust_stocking_to_stand", "nun_trans_adjust_stocking_to_stand", "Adjust Stocking to Stand", "Emote", False, False, 0.0, "BottomCenter"),
    ("nun_trans_stand_to_lollipop",        "nun_trans_stand_to_lollipop",        "Lollipop Tease",    "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_lollipop_to_stand",        "nun_trans_lollipop_to_stand",        "Lollipop to Stand", "Emote",   False, False, 0.0,   "BottomCenter"),
    ("nun_trans_stand_to_read_book",       "nun_trans_stand_to_read_book",       "Read Book",         "Idle",    False, False, 0.0,   "BottomCenter"),
    ("nun_trans_read_book_to_stand",       "nun_trans_read_book_to_stand",       "Read Book to Stand","Idle",    False, False, 0.0,   "BottomCenter"),
]


def main() -> None:
    ws_root = Path(__file__).resolve().parent.parent
    videos_dir = ws_root / "Assets" / "Videos_Nun"
    if not videos_dir.exists():
        videos_dir = Path(r"d:\Develompent_Working_Folder\05.C#\Grace\Grace Virtual Companion\Assets\Videos_Nun")
    repo_root = Path(r"d:\Develompent_Working_Folder\05.C#\Grace\Repo\Grace-Virtual-Companion")
    target_root = repo_root if (repo_root / "Companions" / "Grace" / "companion.json").exists() else ws_root

    converted = 0
    for mp4_stem, anim_id, display_name, category, loop, mirror, speed_x, anchor in JOBS:
        vp = videos_dir / f"{mp4_stem}.mp4"
        if not vp.exists():
            continue
        convert_video(
            video_path=vp,
            anim_id=anim_id,
            display_name=display_name,
            outfit="nun",
            category=category,
            fps=16.0,
            is_looping=loop,
            allow_mirror=mirror,
            move_speed_x=speed_x,
            anchor=anchor,
            step=1,
            workspace_root=target_root,
        )
        converted += 1

    walk_to_run_mp4 = videos_dir / "nun_trans_walk_to_run.mp4"
    if walk_to_run_mp4.exists() and not (videos_dir / "nun_trans_run_to_walk.mp4").exists():
        with tempfile.TemporaryDirectory() as tmp:
            rev_mp4 = Path(tmp) / "nun_trans_run_to_walk.mp4"
            subprocess.run(
                ["ffmpeg", "-y", "-v", "error", "-i", str(walk_to_run_mp4), "-vf", "reverse", str(rev_mp4)],
                check=True,
            )
            convert_video(
                video_path=rev_mp4,
                anim_id="nun_trans_run_to_walk",
                display_name="Run to Walk",
                outfit="nun",
                category="Move",
                fps=16.0,
                is_looping=False,
                allow_mirror=True,
                move_speed_x=82.0,
                anchor="BottomCenter",
                step=1,
                workspace_root=target_root,
            )
            converted += 1

    print(f"Nun conversion complete: {converted} animations updated in {target_root}.")


if __name__ == "__main__":
    main()
