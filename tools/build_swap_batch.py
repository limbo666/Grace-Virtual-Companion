import copy
import json
import os

ROOT = r"d:\Develompent_Working_Folder\05.C#\Grace\Grace Virtual Companion"
TEMPLATE_PATH = os.path.join(ROOT, "tools", "wan_red_template.json")
BLACK_STAND = os.path.join(ROOT, "VideoRefs", "Grace_Stand_Black.png")
RED_STAND = os.path.join(ROOT, "VideoRefs", "New Red", "Normalized_480x832", "Grace_Stand_Red.png")

NEG_PROMPT = (
    "camera movement, zoom, pan, cut, shadow, floor shadow, gray background, "
    "text, watermark, blur, distortion, extra limbs, duplicate body, background objects"
)

STYLE_TAIL = (
    "pure solid flat white #FFFFFF studio background, locked static camera, "
    "full body centered in frame, consistent proportions, no shadows, no text."
)

# 6 Outfit-Swap Transitions (Black <-> Red: Snap, Jump, Spin/Twist)
SWAPS = [
    (
        "swap_black_to_red_snap",
        BLACK_STAND,
        RED_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her black lingerie set, lifts one hand with a confident smile and snaps her fingers, a quick magical sparkle shimmer ripples across her outfit transforming it cleanly into her shiny red satin lingerie with fishnet stockings as she lowers her hand back into her relaxed standing pose,",
    ),
    (
        "swap_red_to_black_snap",
        RED_STAND,
        BLACK_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her shiny red satin lingerie with fishnet stockings, lifts one hand with a cute wink and snaps her fingers, a quick sparkle shimmer ripples across her outfit transforming it cleanly into her sleek black lingerie set as she settles back into her relaxed standing pose,",
    ),
    (
        "swap_black_to_red_jump",
        BLACK_STAND,
        RED_STAND,
        49,
        "Energetic playful jump transformation: Grace bends her knees and leaps lightly upward into a cheerful mid-air hop, spinning her shoulders slightly while a bright shimmer transforms her black lingerie cleanly into her shiny red satin lingerie with fishnet stockings mid-jump, landing softly back in her relaxed standing pose,",
    ),
    (
        "swap_red_to_black_jump",
        RED_STAND,
        BLACK_STAND,
        49,
        "Energetic playful jump transformation: Grace bends her knees and leaps lightly upward into a cheerful mid-air hop, a bright shimmer transforming her shiny red satin lingerie with fishnet stockings cleanly into her sleek black lingerie set mid-jump, landing softly back in her relaxed standing pose,",
    ),
    (
        "swap_black_to_red_spin",
        BLACK_STAND,
        RED_STAND,
        49,
        "Graceful 360-degree twirl outfit transformation: Grace spins smoothly all the way around in place with her arms lifted lightly and hair sweeping outward, and halfway through the turn her black lingerie transforms seamlessly into her shiny red satin lingerie with fishnet stockings, finishing cleanly facing forward in her relaxed standing pose,",
    ),
    (
        "swap_red_to_black_spin",
        RED_STAND,
        BLACK_STAND,
        49,
        "Graceful 360-degree twirl outfit transformation: Grace spins smoothly all the way around in place with her arms lifted lightly and hair sweeping outward, and halfway through the turn her shiny red satin lingerie with fishnet stockings transforms seamlessly into her sleek black lingerie set, finishing cleanly facing forward in her relaxed standing pose,",
    ),
]


def main():
    with open(TEMPLATE_PATH, "r", encoding="utf-8") as f:
        template = json.load(f)

    tasks = []
    for name, start_path, end_path, length, body in SWAPS:
        if not os.path.exists(start_path):
            raise FileNotFoundError(start_path)
        if not os.path.exists(end_path):
            raise FileNotFoundError(end_path)

        t = copy.deepcopy(template)
        t["prompt"] = f"{body} {STYLE_TAIL}"
        t["negative_prompt"] = NEG_PROMPT
        t["video_length"] = length
        t["image_prompt_type"] = "SE"
        t["image_start"] = start_path
        t["image_end"] = end_path
        t["output_filename"] = name
        tasks.append(t)

    out_path = os.path.join(ROOT, "tools", "wan_batch4_outfit_swaps.json")
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(tasks, f, indent=2)
    print(f"Wrote {len(tasks)} outfit swap tasks -> {out_path}")


if __name__ == "__main__":
    main()
