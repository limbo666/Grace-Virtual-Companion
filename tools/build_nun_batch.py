import copy
import json
import os

ROOT = r"d:\Develompent_Working_Folder\05.C#\Grace\Grace Virtual Companion"
TEMPLATE_PATH = os.path.join(ROOT, "tools", "wan_red_template.json")
REF_DIR = os.path.join(ROOT, "VideoRefs", "Nun", "Normalized_480x832")
BLACK_STAND = os.path.join(ROOT, "VideoRefs", "Grace_Stand_Black.png")
RED_STAND = os.path.join(ROOT, "VideoRefs", "New Red", "Normalized_480x832", "Grace_Stand_Red.png")
NUN_STAND = os.path.join(REF_DIR, "Grace_Stand_Nun.png")

NEG_PROMPT = (
    "camera movement, zoom, pan, cut, shadow, floor shadow, gray background, "
    "text, watermark, blur, distortion, extra limbs, duplicate body, background objects"
)

STYLE_TAIL = (
    "pure solid flat white #FFFFFF studio background, locked static camera, "
    "full body centered in frame, consistent proportions, no shadows, no text."
)

# Batch 1 (~10 hours on RTX 4060 8GB: 38 clips x ~15.5 min = ~9.8 hours)
BATCH_1_10H = [
    # --- A. Core Stand & Pose Bridges (5) ---
    (
        "nun_idle_breathe_blink",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Calm looping idle animation: Grace stands calmly in her nun habit holding her rosary, gentle breathing, soft blinking, subtle relaxed sway, veil and silver hair shifting lightly, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_stand_to_hip",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Hip_Nun.png",
        49,
        "Smooth natural transition: Grace lowers her rosary hands and shifts smoothly into a confident hands-on-hip pose with a subtle playful smile, veil and hair moving naturally,",
    ),
    (
        "nun_trans_hip_to_crossed",
        "Grace_Stand_Hip_Nun.png",
        "Grace_Stand_Crossed_Nun.png",
        49,
        "Smooth natural transition: Grace shifts smoothly from her hands-on-hip pose into her poised crossed-arm standing pose, ankles neatly together, calm expression,",
    ),
    (
        "nun_trans_crossed_to_stand",
        "Grace_Stand_Crossed_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace unfolds her arms and brings her hands gently together holding her rosary back in her neutral standing pose, veil settling softly,",
    ),
    (
        "nun_trans_hip_to_stand",
        "Grace_Stand_Hip_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace relaxes her hands off her hips and brings them gently together holding her rosary in her neutral standing pose,",
    ),
    # --- B. Locomotion (7) ---
    (
        "nun_trans_stand_to_walk",
        "Grace_Stand_Nun.png",
        "Grace_Walk_Side_Nun.png",
        49,
        "Smooth natural transition: Grace turns to face right in profile holding her rosary in one hand and takes her first calm step forward into her side-view walking stride, veil flowing lightly behind her,",
    ),
    (
        "nun_move_walk",
        "Grace_Walk_Side_Nun.png",
        "Grace_Walk_Side_Nun.png",
        49,
        "Seamless side-view walk cycle facing right in place: Grace walks calmly with balanced stride, subtle hip sway, gentle arm swing holding her rosary, veil and hair bouncing lightly, returns seamlessly to starting stride,",
    ),
    (
        "nun_trans_walk_to_stand",
        "Grace_Walk_Side_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace slows from her side-view walk, plants her heels cleanly, and turns forward bringing both hands gently to her rosary in her neutral standing pose,",
    ),
    (
        "nun_trans_walk_to_run",
        "Grace_Walk_Side_Nun.png",
        "Grace_Run_Side_Nun.png",
        49,
        "Smooth natural transition: Grace accelerates smoothly from her side-view walk into a lively jogging stride facing right, arms bent naturally, veil and silver hair trailing softly behind her,",
    ),
    (
        "nun_move_run",
        "Grace_Run_Side_Nun.png",
        "Grace_Run_Side_Nun.png",
        49,
        "Seamless side-view running cycle facing right in place: Grace jogs smoothly with balanced leg stride and natural arm pump, veil and hair streaming lightly behind her, returns seamlessly to starting pose,",
    ),
    (
        "nun_trans_walk_to_hip",
        "Grace_Walk_Side_Nun.png",
        "Grace_Stand_Hip_Nun.png",
        49,
        "Smooth natural transition: Grace slows from her walk, pivots cleanly to face the camera, and places both hands confidently on her hips in her standing hip pose,",
    ),
    (
        "nun_trans_walk_turn_180",
        "Grace_Walk_Side_Nun.png",
        "Grace_Walk_Side_Left_Nun.png",
        49,
        "Smooth natural 180-degree pivot turn in place: Grace pauses her right-facing walk, pivots smoothly through the front toward the left side, and steps naturally into her left-facing walk stride, veil sweeping softly,",
    ),
    # --- C. Phone Routine (3) ---
    (
        "nun_trans_stand_to_phone",
        "Grace_Stand_Nun.png",
        "Grace_Phone_Nun.png",
        49,
        "Smooth natural transition: Grace brings her smartphone up into view from her neutral standing pose, tilting her head gently down toward the screen with a soft smile,",
    ),
    (
        "nun_idle_phone_scroll",
        "Grace_Phone_Nun.png",
        "Grace_Phone_Nun.png",
        49,
        "Calm looping idle animation: Grace stands looking at her smartphone, gently scrolling with her thumb, soft blinking and subtle breathing, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_phone_to_stand",
        "Grace_Phone_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace lowers her smartphone away cleanly and raises her gaze forward returning to her neutral standing pose,",
    ),
    # --- D. Squat, Floor Sit, Sleep & Ledge (11) ---
    (
        "nun_trans_stand_to_squat",
        "Grace_Stand_Nun.png",
        "Grace_Squat_Nun.png",
        49,
        "Smooth natural transition: Grace bends her knees and lowers smoothly from her standing pose into her balanced crouched squat pose, heels grounded on the floor plane, veil draping softly,",
    ),
    (
        "nun_trans_squat_to_stand",
        "Grace_Squat_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace rises steadily straight up from her crouched squat pose back into her neutral standing pose, balanced posture,",
    ),
    (
        "nun_pose_squat_to_sit",
        "Grace_Squat_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: from her crouched squat pose Grace shifts smoothly onto her knees and settles neatly onto the invisible floor plane in her seated kneeling pose holding her rosary,",
    ),
    (
        "nun_sit_floor_down",
        "Grace_Stand_Hip_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: Grace lowers herself gracefully from her standing hip pose down onto the invisible floor plane, folding her legs neatly underneath her into her seated floor pose with her rosary,",
    ),
    (
        "nun_sit_floor_idle",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Calm looping idle animation: Grace sits peacefully on the invisible floor plane holding her rosary, gentle breathing, soft blinking, slight relaxed head tilt, returns smoothly to starting pose,",
    ),
    (
        "nun_sit_floor_standup",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace shifts weight forward, presses gracefully up from the invisible floor plane, and rises steadily back into her neutral standing pose,",
    ),
    (
        "nun_state_lie_down",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Sleep_Nun.png",
        49,
        "Smooth natural transition: from her seated floor pose Grace lowers herself gently onto her side, tucking her hands near her cheek and closing her eyes peacefully into her sleeping pose,",
    ),
    (
        "nun_state_wake_up",
        "Grace_Sleep_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: Grace gently opens her eyes, stirs calmly from her sleeping pose, and pushes herself smoothly back up into her seated floor pose,",
    ),
    (
        "nun_sit_ledge_dangle",
        "Grace_Ledge_Sit_Nun.png",
        "Grace_Ledge_Sit_Nun.png",
        49,
        "Calm looping idle animation: Grace sits perched on an invisible window ledge, gently swinging her heels, soft breathing, natural blinking, hands resting beside her, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_ledge_to_stand",
        "Grace_Ledge_Sit_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace pushes cleanly off the invisible ledge, brings her heels down smoothly to the floor plane, and lands upright in her neutral standing pose,",
    ),
    (
        "nun_trans_freefall_to_squat",
        "Grace_Freefall_Nun.png",
        "Grace_Squat_Nun.png",
        49,
        "Smooth natural landing transition: Grace touches down gracefully onto the invisible floor plane, absorbing the landing smoothly into her balanced crouched squat pose, veil settling softly,",
    ),
    # --- E. Teasy Nun Gestures & Sealed Transitions (12) ---
    (
        "nun_trans_stand_to_lift_skirt",
        "Grace_Stand_Nun.png",
        "Grace_Lift_Skirt_Tease_Nun.png",
        49,
        "Playful teasing transition: from her neutral standing pose Grace reaches down with one hand and lightly pinches the side of her black mini dress hem lifting it slightly with a coy smile,",
    ),
    (
        "nun_trans_lift_skirt_to_stand",
        "Grace_Lift_Skirt_Tease_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth playful transition: Grace lets go of her dress hem, smooths her posture with a sweet smile, and returns cleanly to her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_look_back",
        "Grace_Stand_Nun.png",
        "Grace_Look_Back_Tease_Nun.png",
        49,
        "Playful teasing transition: Grace turns gracefully away while glancing back over her shoulder at the camera with one hand resting lightly on her hip and a sly smile,",
    ),
    (
        "nun_trans_look_back_to_stand",
        "Grace_Look_Back_Tease_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace turns smoothly back around to face forward, lowering her arm cleanly back into her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_bend_tease",
        "Grace_Stand_Nun.png",
        "Grace_Bend_Tease_Nun.png",
        49,
        "Playful teasing transition: Grace turns sideways and leans forward playfully from the waist, glancing back toward the camera with a charming smile and flowing veil,",
    ),
    (
        "nun_trans_bend_tease_to_stand",
        "Grace_Bend_Tease_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace straightens up gracefully from her leaned teasing pose and turns forward back into her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_adjust_stocking",
        "Grace_Stand_Nun.png",
        "Grace_Adjust_Stocking_Nun.png",
        49,
        "Playful natural transition: Grace leans slightly forward looking toward the camera with a soft smile while reaching down with both hands to neatly adjust her stocking lace,",
    ),
    (
        "nun_trans_adjust_stocking_to_stand",
        "Grace_Adjust_Stocking_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace finishes adjusting her stocking lace and rises upright smoothly back into her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_lollipop",
        "Grace_Stand_Nun.png",
        "Grace_Lollipop_Stand_Nun.png",
        49,
        "Playful teasing transition: Grace shifts lightly forward resting one hand on her thigh and brings a red lollipop up near her lips with a sweet playful gaze,",
    ),
    (
        "nun_trans_lollipop_to_stand",
        "Grace_Lollipop_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace lowers the lollipop away cleanly, straightens her knees, and returns smoothly to her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_read_book",
        "Grace_Stand_Nun.png",
        "Grace_Read_Book_Nun.png",
        49,
        "Smooth natural transition: Grace opens a small dark leather book in both hands and glances gently down at the pages with a calm, knowing smile,",
    ),
    (
        "nun_trans_read_book_to_stand",
        "Grace_Read_Book_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace closes her book neatly, lowers her hands, and returns smoothly to her neutral standing pose,",
    ),
]


# Batch 2: Rich Gestures, Hair/Dress Idles, Remaining Floor/Physics & Cross-Outfit Swaps (39 clips, ~10 hrs)
BATCH_2_RICH = [
    # --- A. Physics & Airborne (4) ---
    (
        "nun_trans_stand_to_held",
        "Grace_Stand_Nun.png",
        "Grace_Held_Dangle_Nun.png",
        49,
        "Smooth natural transition: Grace reacts with light surprise as she is lifted off the floor plane into her dangling held pose, arms raised lightly, heels lifting gently,",
    ),
    (
        "nun_physics_held_dangle",
        "Grace_Held_Dangle_Nun.png",
        "Grace_Held_Dangle_Nun.png",
        49,
        "Playful looping animation: Grace dangles lightly in mid-air with a surprised expression, gentle swaying legs and shoulders, soft blinking, veil shifting naturally, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_held_to_freefall",
        "Grace_Held_Dangle_Nun.png",
        "Grace_Freefall_Nun.png",
        49,
        "Smooth natural transition: released from being held, Grace tilts slightly into her mid-air falling pose with arms raised high for balance, veil and hair lifting upward naturally,",
    ),
    (
        "nun_physics_freefall",
        "Grace_Freefall_Nun.png",
        "Grace_Freefall_Nun.png",
        49,
        "Looping mid-air falling animation: Grace falls softly through the air with balanced arms and trailing upward veil and hair motion, slight dynamic leg movement, returns smoothly to starting pose,",
    ),
    # --- B. Remaining Floor, Kneel, Lean, Happy & Wide Squat Chains (17) ---
    (
        "nun_trans_sit_to_pray_kneel",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Pray_Kneel_Nun.png",
        49,
        "Smooth graceful transition: from her seated floor pose Grace rises onto both knees and clasps her hands peacefully together holding her rosary in her kneeling pose, gentle serene smile,",
    ),
    (
        "nun_idle_pray_kneel",
        "Grace_Pray_Kneel_Nun.png",
        "Grace_Pray_Kneel_Nun.png",
        49,
        "Calm looping idle animation: Grace kneels peacefully holding her rosary beads, gentle breathing, soft blinking, slight serene head tilt, returns smoothly to starting kneeling pose,",
    ),
    (
        "nun_trans_pray_kneel_to_sit",
        "Grace_Pray_Kneel_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: Grace lowers her hips gently back onto her heels and rests her rosary hands calmly on her lap in her seated floor pose,",
    ),
    (
        "nun_trans_sit_to_lean",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Sit_Floor_Lean_Nun.png",
        49,
        "Smooth natural transition: from her seated floor pose Grace tucks her legs softly to the side and leans back comfortably onto one palm while raising the other hand gently near her shoulder,",
    ),
    (
        "nun_idle_sit_floor_lean",
        "Grace_Sit_Floor_Lean_Nun.png",
        "Grace_Sit_Floor_Lean_Nun.png",
        49,
        "Calm looping lounging idle: Grace relaxes in her leaning floor-sit pose, gentle breathing, soft blinking, subtle relaxed head tilt, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_sit_lean_to_sit",
        "Grace_Sit_Floor_Lean_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: from her leaning floor-sit pose Grace sits upright evenly and folds her legs neatly back into her centered seated floor pose,",
    ),
    (
        "nun_trans_sit_to_cross_legged",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Sit_Cross_Legged_Nun.png",
        49,
        "Smooth natural transition: Grace shifts smoothly into a comfortable cross-legged seated floor pose facing forward with both hands resting neatly in front of her,",
    ),
    (
        "nun_trans_cross_legged_to_sit",
        "Grace_Sit_Cross_Legged_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: Grace unfolds her cross-legged pose neatly back into her kneeling seated floor pose holding her rosary,",
    ),
    (
        "nun_trans_sit_to_recline_side",
        "Grace_Sit_Floor_Nun.png",
        "Grace_Recline_Side_Nun.png",
        49,
        "Smooth natural transition: from her seated floor pose Grace lowers smoothly onto her side, propping her head relaxedly on one elbow in a comfortable side-reclining pose,",
    ),
    (
        "nun_trans_recline_side_to_sit",
        "Grace_Recline_Side_Nun.png",
        "Grace_Sit_Floor_Nun.png",
        49,
        "Smooth natural transition: from her side-reclining pose Grace presses herself smoothly upward with her arm and tucks her legs neatly back into her seated floor pose,",
    ),
    (
        "nun_trans_stand_to_lean_wall",
        "Grace_Stand_Nun.png",
        "Grace_Lean_Wall_Nun.png",
        49,
        "Smooth natural transition: Grace crosses her ankles gracefully and leans softly to the side placing one palm against an invisible wall edge and raising the other hand lightly to her veil,",
    ),
    (
        "nun_idle_lean_wall_breathe",
        "Grace_Lean_Wall_Nun.png",
        "Grace_Lean_Wall_Nun.png",
        49,
        "Relaxed looping idle animation: Grace holds her crossed-leg side-lean pose, breathing gently and adjusting a curl of silver hair near her veil, calm smile, returns smoothly to starting pose,",
    ),
    (
        "nun_trans_lean_wall_to_stand",
        "Grace_Lean_Wall_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth natural transition: Grace pushes gently off the invisible side edge, uncrosses her legs, and returns smoothly to her neutral standing pose,",
    ),
    (
        "nun_trans_stand_to_happy_arms",
        "Grace_Stand_Nun.png",
        "Grace_Happy_Arms_Up_Nun.png",
        49,
        "Cheerful joyful transition: Grace beams with a bright open smile and throws both arms happily high into the air in celebration,",
    ),
    (
        "nun_trans_happy_arms_to_stand",
        "Grace_Happy_Arms_Up_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Smooth cheerful transition: Grace lowers both arms gracefully back down to her rosary and settles calmly into her neutral standing pose,",
    ),
    (
        "nun_trans_squat_to_wide",
        "Grace_Squat_Nun.png",
        "Grace_Squat_Wide_Nun.png",
        49,
        "Smooth balanced transition: from her crouched squat pose Grace opens her knees wide into a balanced garland squat facing forward with fingertips lightly centered,",
    ),
    (
        "nun_trans_wide_to_squat",
        "Grace_Squat_Wide_Nun.png",
        "Grace_Squat_Nun.png",
        49,
        "Smooth balanced transition: Grace shifts smoothly from her wide squat back into her compact three-quarter crouched squat pose,",
    ),
    # --- C. Rich Idle Gestures, Hair/Dress Fixes & Sideways Hops (10) ---
    (
        "nun_emote_hop_left_right",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Playful short-range movement animation: Grace does a light little hop sideways to the left, bounces softly, then hops neatly sideways to the right back to center, veil and hair bouncing lively, lands cleanly in her starting standing pose,",
    ),
    (
        "nun_emote_happy_hops",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Playful looping animation: Grace performs two quick cheerful little vertical hops in place with a bright smile, veil and silver hair bouncing lightly with each hop, landing smoothly back in her starting pose,",
    ),
    (
        "nun_react_clap_happy",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Cheerful looping reaction: Grace brings her hands up and gives quick happy little claps with a gentle knee bounce and warm smile, returning cleanly to her neutral standing pose,",
    ),
    (
        "nun_react_wave_greet",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Friendly greeting animation: Grace raises her right hand and waves warmly toward the camera with a cheerful smile and gentle head tilt, then lowers her arm softly back into her starting standing pose,",
    ),
    (
        "nun_emote_blow_kiss",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Charming emote animation: Grace raises one hand softly to her lips, tilts her head playfully, and blows a kiss toward the camera with a gentle wink, returning smoothly to her neutral standing pose,",
    ),
    (
        "nun_idle_fix_veil_hair",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Natural subtle idle gesture: Grace raises both hands gently to smooth her white headband, adjust the drape of her black nun veil, and tuck stray silver hair curls neatly behind her ears before returning calmly to her starting pose,",
    ),
    (
        "nun_idle_smooth_dress_ties",
        "Grace_Stand_Nun.png",
        "Grace_Stand_Nun.png",
        49,
        "Natural subtle idle gesture: Grace lets go of her rosary briefly to smooth the fitted waist of her black mini dress and adjust the side drawstring ties on her hips with a soft smile, then returns calmly to her starting pose,",
    ),
    (
        "nun_idle_hip_adjust_veil",
        "Grace_Stand_Hip_Nun.png",
        "Grace_Stand_Hip_Nun.png",
        49,
        "Confident looping idle: holding one hand on her hip, Grace lifts her other hand gracefully to adjust her veil and white collar with a slight hip sway, then rests both hands back on her hips cleanly,",
    ),
    (
        "nun_emote_hip_turn_tease_360",
        "Grace_Stand_Hip_Nun.png",
        "Grace_Stand_Hip_Nun.png",
        49,
        "Smooth playful 360-degree turn in place: starting from her hands-on-hip pose Grace turns gracefully all the way around with a confident smile, veil and hair sweeping smoothly with the spin, finishing back in her exact hands-on-hip pose,",
    ),
    (
        "nun_idle_crossed_play_rosary",
        "Grace_Stand_Crossed_Nun.png",
        "Grace_Stand_Crossed_Nun.png",
        49,
        "Calm looping idle animation: standing poised in her crossed pose, Grace gently shifts her weight, fingertips lightly touching the cross necklace at her collar with a soft thoughtful smile, returning smoothly to starting pose,",
    ),
    # --- D. Cross-Outfit Swaps: Black <-> Nun & Red <-> Nun (Snap + Sideways Hop) (8) ---
    (
        "swap_black_to_nun_snap",
        BLACK_STAND,
        NUN_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her black lingerie set, lifts one hand with a confident smile and snaps her fingers, a quick magical sparkle shimmer ripples across her transforming it cleanly into her nun mini habit, veil, rosary, and cross stockings as she lowers her hands,",
    ),
    (
        "swap_nun_to_black_snap",
        NUN_STAND,
        BLACK_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her nun habit holding her rosary, lifts one hand with a cute wink and snaps her fingers, a quick sparkle shimmer ripples across her transforming it cleanly into her sleek black lingerie set as she settles back into her relaxed standing pose,",
    ),
    (
        "swap_red_to_nun_snap",
        RED_STAND,
        NUN_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her shiny red satin lingerie with fishnet stockings, lifts one hand with a playful smile and snaps her fingers, a quick sparkle shimmer ripples across her transforming it cleanly into her nun mini habit, veil, rosary, and cross stockings,",
    ),
    (
        "swap_nun_to_red_snap",
        NUN_STAND,
        RED_STAND,
        49,
        "Playful magical outfit transformation: Grace starts in her nun habit holding her rosary, lifts one hand with a cute wink and snaps her fingers, a quick sparkle shimmer ripples across her transforming it cleanly into her shiny red satin lingerie with fishnet stockings,",
    ),
    (
        "swap_black_to_nun_hop",
        BLACK_STAND,
        NUN_STAND,
        49,
        "Playful sideways hop outfit transformation: Grace starts in her black lingerie set, does a quick little hop sideways to the left and hops back right to center with a bright shimmer mid-hop that transforms her outfit seamlessly into her nun mini habit, veil, rosary, and cross stockings,",
    ),
    (
        "swap_nun_to_black_hop",
        NUN_STAND,
        BLACK_STAND,
        49,
        "Playful sideways hop outfit transformation: Grace starts in her nun habit, does a quick little hop sideways to the right and hops back left to center with a bright shimmer mid-hop that transforms her outfit seamlessly into her sleek black lingerie set,",
    ),
    (
        "swap_red_to_nun_hop",
        RED_STAND,
        NUN_STAND,
        49,
        "Playful sideways hop outfit transformation: Grace starts in her shiny red satin lingerie, does a quick little hop sideways to the left and hops back right to center with a bright shimmer mid-hop that transforms her outfit seamlessly into her nun mini habit, veil, rosary, and cross stockings,",
    ),
    (
        "swap_nun_to_red_hop",
        NUN_STAND,
        RED_STAND,
        49,
        "Playful sideways hop outfit transformation: Grace starts in her nun habit, does a quick little hop sideways to the right and hops back left to center with a bright shimmer mid-hop that transforms her outfit seamlessly into her shiny red satin lingerie with fishnet stockings,",
    ),
]


def build_batch(items, out_path):
    with open(TEMPLATE_PATH, "r", encoding="utf-8") as f:
        template = json.load(f)

    tasks = []
    for name, start_img, end_img, length, body in items:
        start_path = start_img if os.path.isabs(start_img) else os.path.join(REF_DIR, start_img)
        end_path = end_img if os.path.isabs(end_img) else os.path.join(REF_DIR, end_img)
        if not os.path.exists(start_path):
            raise FileNotFoundError(f"Missing start image: {start_path}")
        if not os.path.exists(end_path):
            raise FileNotFoundError(f"Missing end image: {end_path}")

        t = copy.deepcopy(template)
        t["prompt"] = f"{body} {STYLE_TAIL}"
        t["negative_prompt"] = NEG_PROMPT
        t["video_length"] = length
        t["image_prompt_type"] = "SE"
        t["image_start"] = start_path
        t["image_end"] = end_path
        t["output_filename"] = name
        tasks.append(t)

    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(tasks, f, indent=2)
    print(f"Wrote {len(tasks)} tasks -> {out_path}")


if __name__ == "__main__":
    build_batch(BATCH_1_10H, os.path.join(ROOT, "tools", "wan_nun_batch1_10h.json"))
    build_batch(BATCH_2_RICH, os.path.join(ROOT, "tools", "wan_nun_batch2_rich.json"))
