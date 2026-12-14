#!/usr/bin/env python3
"""
Batch-converts all 46 generated WanGP MP4s in Assets/Videos_Red/ into
200/280/380px premultiplied-alpha sprite strips, derives red_trans_run_to_walk
and red_state_sleep, and registers all 48 anchored Red animations in
Companions/Grace/companion.json.
"""

import json
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from video_to_sprite import convert_video


# (mp4_stem, anim_id, display_name, category, fps, is_looping, allow_mirror, move_speed_x, anchor)
JOBS = [
    ("red_test_01_idle_breathe",          "red_idle_breathe_blink",          "Idle Breathe Blink",      "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_test_02_stand_to_hip",          "red_trans_stand_to_hip",         "Stand to Hip",            "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_hip_to_crossed",          "red_trans_hip_to_crossed",         "Hip to Crossed",          "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_crossed_to_stand",        "red_trans_crossed_to_stand",       "Crossed to Stand",        "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_walk",           "red_trans_stand_to_walk_v2",       "Stand to Walk",           "Move",    16.0, False, True,  0.0,   "BottomCenter"),
    ("red_move_walk",                     "red_move_walk",                    "Walk",                    "Move",    16.0, True,  True,  62.0,  "BottomCenter"),
    ("red_trans_walk_to_stand",           "red_trans_walk_to_stand",          "Walk to Stand",           "Move",    16.0, False, True,  0.0,   "BottomCenter"),
    ("red_trans_walk_to_run",             "red_trans_walk_to_run",            "Walk to Run",             "Move",    16.0, False, True,  0.0,   "BottomCenter"),
    ("red_move_run",                      "red_move_run",                     "Run",                     "Move",    16.0, True,  True,  145.0, "BottomCenter"),
    ("red_trans_walk_to_hip",             "red_trans_walk_to_hip",            "Walk to Hip",             "Move",    16.0, False, True,  0.0,   "BottomCenter"),
    ("red_trans_walk_turn_180",           "red_trans_walk_turn_180",          "Walk Turn 180",           "Move",    16.0, False, True,  0.0,   "BottomCenter"),
    ("red_trans_stand_to_phone",          "red_trans_stand_to_phone",         "Pull Out Phone",          "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_idle_phone_scroll",             "red_idle_phone_scroll",            "Phone Scroll",            "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_emote_phone_selfie",            "red_emote_phone_selfie",           "Phone Selfie",            "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_phone_to_stand",          "red_trans_phone_to_stand",         "Put Phone Away",          "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_squat",          "red_trans_stand_to_squat",         "Stand to Squat",          "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_squat_to_stand",          "red_trans_squat_to_stand",         "Squat to Stand",          "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_pose_squat_to_sit",             "red_pose_squat_to_sit",            "Squat to Floor Sit",      "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_sit_floor_down",                "red_sit_floor_down",               "Sit Floor Down",          "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_sit_floor_idle",                "red_sit_floor_idle",               "Sit Floor Idle",          "Sit",     16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_sit_floor_standup",             "red_sit_floor_standup",            "Sit Floor Standup",       "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_sit_to_lean",             "red_trans_sit_to_lean",            "Sit to Floor Lean",       "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_idle_sit_floor_lean",           "red_idle_sit_floor_lean",          "Sit Floor Lean Idle",     "Sit",     16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_state_lie_down",                "red_state_lie_down",               "Lie Down Sleep",          "State",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_state_wake_up",                 "red_state_wake_up",                "Wake Up",                 "State",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_sit_ledge_dangle",              "red_sit_ledge_dangle",             "Sit Ledge Dangle",        "Sit",     16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_trans_ledge_to_stand",          "red_trans_ledge_to_stand",         "Ledge to Stand",          "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_hang_ledge",     "red_trans_stand_to_hang_ledge",    "Stand to Hang Ledge",     "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_idle_hang_ledge",               "red_idle_hang_ledge",              "Hang Ledge Idle",         "Sit",     16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_held",           "red_trans_stand_to_held",          "Stand to Held",           "Physics", 16.0, False, False, 0.0,   "Center"),
    ("red_physics_held_dangle",           "red_physics_held_dangle",          "Held Dangle",             "Physics", 16.0, True,  False, 0.0,   "Center"),
    ("red_trans_held_to_freefall",        "red_trans_held_to_freefall",       "Held to Freefall",        "Physics", 16.0, False, False, 0.0,   "Center"),
    ("red_physics_freefall",              "red_physics_freefall",             "Freefall",                "Physics", 16.0, True,  True,  0.0,   "Center"),
    ("red_trans_freefall_to_squat",       "red_trans_freefall_to_squat",      "Freefall to Squat",       "Physics", 16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_bend_tease",     "red_trans_stand_to_bend_tease",    "Stand to Bend Pose",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_bend_tease_loop",         "red_emote_bend_tease_loop",        "Bend Pose Loop",          "Emote",   16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_trans_bend_tease_to_stand",     "red_trans_bend_tease_to_stand",    "Bend Pose to Stand",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_bend_wink",      "red_trans_stand_to_bend_wink",     "Stand to Bend Wink",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_bend_wink_to_stand",      "red_trans_bend_wink_to_stand",     "Bend Wink to Stand",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_crossed_to_adjust_strap", "red_trans_crossed_to_adjust_strap","Crossed to Adjust Strap", "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_adjust_strap_to_crossed", "red_trans_adjust_strap_to_crossed","Adjust Strap to Crossed", "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_lean_wall",      "red_trans_stand_to_lean_wall",     "Stand to Side Lean",      "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_lean_wall_to_stand",      "red_trans_lean_wall_to_stand",     "Side Lean to Stand",      "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_sit_to_kneel",            "red_trans_sit_to_kneel",           "Sit to Kneel",            "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_kneel_to_all_fours",      "red_trans_kneel_to_all_fours",     "Kneel to All Fours",      "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_sit_to_recline_side",     "red_trans_sit_to_recline_side",    "Sit to Recline Side",     "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    # Batch 3 (newly available)
    ("red_emote_happy_hops",              "red_emote_happy_hops",             "Happy Hops",              "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_hop_left_right",          "red_emote_hop_left_right",         "Hop Left Right",          "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_react_clap_happy",              "red_react_clap_happy",             "Clap Happy",              "React",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_react_wave_greet",              "red_react_wave_greet",             "Wave Greet",              "React",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_blow_kiss",               "red_emote_blow_kiss",              "Blow Kiss",               "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_hip_to_stand",            "red_trans_hip_to_stand",           "Hip to Stand",            "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_stand_to_crossed",        "red_trans_stand_to_crossed",       "Stand to Crossed",        "Idle",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_kneel_to_sit",            "red_trans_kneel_to_sit",           "Kneel to Sit",            "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_all_fours_to_kneel",      "red_trans_all_fours_to_kneel",     "All Fours to Kneel",      "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_recline_side_to_sit",     "red_trans_recline_side_to_sit",    "Recline Side to Sit",     "Pose",    16.0, False, False, 0.0,   "BottomCenter"),
    ("red_trans_sit_lean_to_sit",         "red_trans_sit_lean_to_sit",        "Floor Lean to Sit",       "Sit",     16.0, False, False, 0.0,   "BottomCenter"),
    ("red_idle_hip_sway",                 "red_idle_hip_sway",                "Hip Sway Idle",           "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_emote_hip_turn_tease_360",      "red_emote_hip_turn_tease_360",     "Hip Turn 360",            "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_hip_adjust_belt",         "red_emote_hip_adjust_belt",        "Hip Adjust Belt",         "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_lift_leg_adjust_garter",  "red_emote_lift_leg_adjust_garter", "Lift Leg Adjust Garter",  "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_adjust_bra_fit",          "red_emote_adjust_bra_fit",         "Adjust Bra Fit",          "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_adjust_waistband",        "red_emote_adjust_waistband",       "Adjust Waistband",        "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_touch_knees_stretch",     "red_emote_touch_knees_stretch",    "Touch Knees Stretch",     "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_playful_hip_tap",         "red_emote_playful_hip_tap",        "Playful Hip Tap",         "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_emote_playful_sway_tease",      "red_emote_playful_sway_tease",     "Playful Sway Tease",      "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_idle_crossed_arms_shift",       "red_idle_crossed_arms_shift",      "Crossed Arms Shift",      "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_idle_lean_wall_breathe",        "red_idle_lean_wall_breathe",       "Side Lean Breathe",       "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_idle_kneel_hair_play",          "red_idle_kneel_hair_play",         "Kneel Hair Play",         "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_idle_all_fours_sway",           "red_idle_all_fours_sway",          "All Fours Sway",          "Idle",    16.0, True,  False, 0.0,   "BottomCenter"),
    ("red_yoga_cat_cow",                  "red_yoga_cat_cow",                 "Yoga Cat Cow",            "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_yoga_all_fours_leg_lift",       "red_yoga_all_fours_leg_lift",      "Yoga All Fours Leg Lift", "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_yoga_squat_side_reach",         "red_yoga_squat_side_reach",        "Yoga Squat Side Reach",   "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_yoga_squat_pulse_breath",       "red_yoga_squat_pulse_breath",      "Yoga Squat Pulse Breath", "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_yoga_sit_side_stretch",         "red_yoga_sit_side_stretch",        "Yoga Sit Side Stretch",   "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
    ("red_yoga_sit_shoulder_twist",       "red_yoga_sit_shoulder_twist",      "Yoga Sit Shoulder Twist", "Emote",   16.0, False, False, 0.0,   "BottomCenter"),
]


def add_derived_sleep_entry(manifest_path: Path) -> None:
    with open(manifest_path, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    lie_down = next((a for a in manifest["Animations"] if a["Id"] == "red_state_lie_down"), None)
    if lie_down is None:
        return

    sleep_entry = dict(lie_down)
    sleep_entry["Id"] = "red_state_sleep"
    sleep_entry["DisplayName"] = "Sleep Loop"
    sleep_entry["Category"] = "State"
    sleep_entry["IsLooping"] = True
    sleep_entry["LoopStartFrame"] = max(0, lie_down["FrameCount"] - 9)
    sleep_entry["LoopEndFrame"] = lie_down["FrameCount"] - 1

    replaced = False
    for idx, entry in enumerate(manifest["Animations"]):
        if entry["Id"] == "red_state_sleep":
            manifest["Animations"][idx] = sleep_entry
            replaced = True
            break
    if not replaced:
        manifest["Animations"].append(sleep_entry)

    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"  [DERIVED] red_state_sleep -> {sleep_entry['FileName']} frames {sleep_entry['LoopStartFrame']}..{sleep_entry['LoopEndFrame']}")


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    videos_dir = root / "Assets" / "Videos_Red"
    manifest_path = root / "Companions" / "Grace" / "companion.json"

    for mp4_stem, anim_id, display_name, category, fps, loop, mirror, speed_x, anchor in JOBS:
        vp = videos_dir / f"{mp4_stem}.mp4"
        if not vp.exists():
            print(f"[MISSING] {vp}")
            continue
        convert_video(
            video_path=vp,
            anim_id=anim_id,
            display_name=display_name,
            outfit="red",
            category=category,
            fps=fps,
            is_looping=loop,
            allow_mirror=mirror,
            move_speed_x=speed_x,
            anchor=anchor,
            step=1,
            workspace_root=root,
        )

    # Derive symmetric return bridges + run_to_walk ONLY if dedicated forward MP4 doesn't exist
    reverses = [
        ("red_trans_walk_to_run",         "red_trans_run_to_walk",         "Run to Walk",         "Move", True),
        ("red_trans_stand_to_hang_ledge", "red_trans_hang_ledge_to_stand", "Hang Ledge to Stand", "Sit",  False),
        ("red_trans_sit_to_lean",         "red_trans_sit_lean_to_sit",       "Floor Lean to Sit",   "Sit",  False),
        ("red_trans_sit_to_kneel",        "red_trans_kneel_to_sit",          "Kneel to Sit",        "Pose", False),
        ("red_trans_kneel_to_all_fours",  "red_trans_all_fours_to_kneel",    "All Fours to Kneel",  "Pose", False),
        ("red_trans_sit_to_recline_side", "red_trans_recline_side_to_sit",   "Recline Side to Sit", "Pose", False),
    ]
    with tempfile.TemporaryDirectory() as tmp:
        for src_stem, dst_id, dname, cat, mirror in reverses:
            if (videos_dir / f"{dst_id}.mp4").exists():
                continue
            src_mp4 = videos_dir / f"{src_stem}.mp4"
            if not src_mp4.exists():
                continue
            rev_mp4 = Path(tmp) / f"{dst_id}.mp4"
            subprocess.run(
                ["ffmpeg", "-y", "-v", "error", "-i", str(src_mp4), "-vf", "reverse", str(rev_mp4)],
                check=True,
            )
            convert_video(
                video_path=rev_mp4,
                anim_id=dst_id,
                display_name=dname,
                outfit="red",
                category=cat,
                fps=16.0,
                is_looping=False,
                allow_mirror=mirror,
                move_speed_x=0.0,
                anchor="BottomCenter",
                step=1,
                workspace_root=root,
            )

    add_derived_sleep_entry(manifest_path)
    print("\nAll Red conversions & derived animations complete!")


if __name__ == "__main__":
    main()
