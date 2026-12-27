using Companion.Core.Models;

namespace Companion.Core.Engine;

public enum CompanionActivity
{
    Greeting,
    Idle,
    Resting,
    Walking,
    Running,
    Jumping,
    SittingFloor,
    SittingLedge,
    Sleeping,
    Dragged,
    Falling,
    Landing,
    OutfitSwapping,
    Emote
}

public sealed class BehaviorEngine
{
    private readonly CompanionManifest _manifest;
    private readonly Random _rng = new();
    private readonly Queue<string> _queuedAnimations = new();

    private double _frameAccumulator;
    private double _restRemainingSec;
    private int _loopRemaining;
    private int _recentClickCount;
    private DateTime _lastClickUtc = DateTime.MinValue;
    private string? _lastRandomId;
    private bool _flipAfterCurrentAnimation;
    private int _turnsDuringCurrentWalk;
    private string? _tempReturnOutfit;
    private int _tempSwapRoutinesLeft;

    public string CurrentOutfit { get; private set; }
    public CompanionActivity Activity { get; private set; } = CompanionActivity.Greeting;
    public AnimationDefinition CurrentAnimation { get; private set; }
    public int CurrentFrame { get; private set; }
    public bool FacingRight { get; set; } = true;
    public bool AutoRoamEnabled { get; set; } = true;

    public event Action<AnimationDefinition, int, bool, bool>? AnimationChanged;
    public event Action<string>? OutfitChanged;

    public BehaviorEngine(CompanionManifest manifest, string? initialOutfit = null)
    {
        _manifest = manifest;
        var candidate = string.IsNullOrWhiteSpace(initialOutfit)
            ? manifest.DefaultOutfit
            : initialOutfit.ToLowerInvariant();
        CurrentOutfit = GetAvailableOutfits().Contains(candidate, StringComparer.OrdinalIgnoreCase)
            ? candidate
            : manifest.DefaultOutfit;

        CurrentAnimation = ResolveFallback($"{CurrentOutfit}_react_wave_greet")
            ?? ResolveFallback($"{CurrentOutfit}_idle_breathe_blink")
            ?? ResolveFallback("black_react_wave_greet")
            ?? manifest.Animations.First();
        Activity = CompanionActivity.Greeting;
    }

    public void TriggerGreeting()
    {
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (TryPlay("react_wave_greet", CompanionActivity.Greeting))
            return;
        EnterRestPeriod(onSurface: true, canLedgeSit: false);
    }

    public void BeginDrag()
    {
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (!HasAnim("physics_held_dangle") && !string.Equals(CurrentOutfit, "black", StringComparison.OrdinalIgnoreCase))
            CurrentOutfit = "black";

        if (Activity is CompanionActivity.Idle or CompanionActivity.Resting or CompanionActivity.Greeting
                or CompanionActivity.Emote or CompanionActivity.Walking or CompanionActivity.Running
            && HasAnim("trans_stand_to_held") && HasAnim("physics_held_dangle"))
        {
            PlayExact(BuildId("trans_stand_to_held"), CompanionActivity.Dragged, instantCut: true);
            _queuedAnimations.Enqueue(BuildId("physics_held_dangle"));
            return;
        }

        if (TryPlay("physics_held_dangle", CompanionActivity.Dragged, loops: 999, instantCut: true))
            return;
        TryPlay("idle_breathe_blink", CompanionActivity.Dragged, loops: 999, instantCut: true);
    }

    public void BeginFall()
    {
        var prevAct = Activity;
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (!HasAnim("physics_freefall") && !string.Equals(CurrentOutfit, "black", StringComparison.OrdinalIgnoreCase))
            CurrentOutfit = "black";

        if (prevAct == CompanionActivity.Dragged && HasAnim("trans_held_to_freefall") && HasAnim("physics_freefall"))
        {
            PlayExact(BuildId("trans_held_to_freefall"), CompanionActivity.Falling, instantCut: true);
            _queuedAnimations.Enqueue(BuildId("physics_freefall"));
            return;
        }

        if (prevAct == CompanionActivity.SittingLedge && HasAnim("trans_ledge_to_freefall") && HasAnim("physics_freefall"))
        {
            PlayExact(BuildId("trans_ledge_to_freefall"), CompanionActivity.Falling, instantCut: true);
            _queuedAnimations.Enqueue(BuildId("physics_freefall"));
            return;
        }

        if (prevAct == CompanionActivity.SittingFloor && HasAnim("trans_sit_to_freefall") && HasAnim("physics_freefall"))
        {
            PlayExact(BuildId("trans_sit_to_freefall"), CompanionActivity.Falling, instantCut: true);
            _queuedAnimations.Enqueue(BuildId("physics_freefall"));
            return;
        }

        if (CurrentAnimation.Id.Contains("squat") && HasAnim("trans_squat_to_freefall") && HasAnim("physics_freefall"))
        {
            PlayExact(BuildId("trans_squat_to_freefall"), CompanionActivity.Falling, instantCut: true);
            _queuedAnimations.Enqueue(BuildId("physics_freefall"));
            return;
        }

        TryPlay("physics_freefall", CompanionActivity.Falling, loops: 999, instantCut: true);
    }

    public void LandOnSurface(bool isLedge)
    {
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;

        if (HasAnim("trans_freefall_to_squat"))
        {
            PlayExact(BuildId("trans_freefall_to_squat"), CompanionActivity.Landing, instantCut: true);
            int choice = _rng.Next(100);
            if (isLedge && choice < 45 && HasAnim("pose_squat_to_ledge") && HasAnim("sit_ledge_dangle"))
            {
                _queuedAnimations.Enqueue(BuildId("pose_squat_to_ledge"));
                EnqueueLedgeRoutineAndExit();
            }
            else if (choice >= 75 && HasAnim("pose_squat_to_sit") && HasAnim("sit_floor_idle"))
            {
                _queuedAnimations.Enqueue(BuildId("pose_squat_to_sit"));
                EnqueueFloorSitMoves();
                EnqueueFloorStandup();
            }
            else if (HasAnim("trans_squat_to_stand"))
            {
                var squatYoga = new[] { "yoga_squat_side_reach", "yoga_squat_pulse_breath" }
                    .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
                if (squatYoga.Count > 0 && _rng.Next(100) < 50)
                    _queuedAnimations.Enqueue(PickNoRepeat(squatYoga));
                _queuedAnimations.Enqueue(BuildId("trans_squat_to_stand"));
            }
            return;
        }

        if (TryPlay("physics_land_recover", CompanionActivity.Landing, instantCut: true))
        {
            if (isLedge && HasAnim("sit_ledge_dangle"))
                EnqueueLedgeRoutineAndExit();
            return;
        }
        EnterRestPeriod(onSurface: true, canLedgeSit: isLedge);
    }

    public void OnSingleClick()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastClickUtc).TotalSeconds < 2.5)
            _recentClickCount++;
        else
            _recentClickCount = 1;
        _lastClickUtc = now;

        _restRemainingSec = 0;

        if (Activity == CompanionActivity.Sleeping)
        {
            WakeUp();
            return;
        }

        if (Activity == CompanionActivity.SittingLedge && HasAnim("sit_ledge_hair_flip"))
        {
            _queuedAnimations.Clear();
            var ledgeReacts = new[]
            {
                "sit_ledge_hair_flip", "sit_ledge_legs_spread", "sit_ledge_cross_legs",
                "sit_ledge_adjust_top", "sit_ledge_swing_feet",
                "sit_ledge_lean_back_wave", "sit_ledge_look_cross"
            }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
            PlayExact(PickNoRepeat(ledgeReacts), CompanionActivity.SittingLedge);
            if (HasAnim("trans_ledge_to_stand"))
                _queuedAnimations.Enqueue(BuildId("trans_ledge_to_stand"));
            return;
        }

        if (Activity == CompanionActivity.SittingFloor && HasAnim("sit_floor_hair_flip"))
        {
            _queuedAnimations.Clear();
            PlayExact(BuildId("sit_floor_hair_flip"), CompanionActivity.SittingFloor);
            if (HasAnim("sit_floor_standup"))
                _queuedAnimations.Enqueue(BuildId("sit_floor_standup"));
            return;
        }

        if (_recentClickCount >= 4 && HasAnim("react_angry_scold"))
        {
            _recentClickCount = 0;
            _queuedAnimations.Clear();
            PrependExitIfNeeded();
            EnqueueOrPlay(BuildId("react_angry_scold"), CompanionActivity.Emote);
            return;
        }

        _queuedAnimations.Clear();
        PrependExitIfNeeded();
        var reactions = new[]
        {
            "react_happy_hearts",
            "react_happy_claps",
            "react_wave_greet",
            "emote_blow_kiss",
            "emote_knock_glass",
            "emote_lift_leg_adjust_garter",
            "emote_lift_leg_adjust_garters",
            "emote_adjust_bra_fit",
            "emote_adjust_waistband",
            "emote_playful_sway_tease",
            "react_clap_happy"
        };
        var available = reactions.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
        if (available.Count > 0)
            EnqueueOrPlay(PickNoRepeat(available), CompanionActivity.Emote);
    }

    public void OnDoubleClick()
    {
        _restRemainingSec = 0;
        if (Activity == CompanionActivity.Sleeping)
        {
            WakeUp();
            return;
        }

        _queuedAnimations.Clear();
        PrependExitIfNeeded();
        var dances = new[]
        {
            "emote_happy_hops",
            "emote_hop_left_right",
            "emote_blow_kiss",
            "react_happy_claps",
            "react_clap_happy",
            "emote_touch_knees_stretch",
            "emote_playful_sway_tease",
            "emote_look_back_tease",
            "emote_spin_pirouette"
        };
        var available = dances.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
        if (available.Count > 0)
            EnqueueOrPlay(PickNoRepeat(available), CompanionActivity.Emote);
    }

    public void RequestOutfitSwap(string targetOutfit, bool forcePersist = true)
    {
        if (string.Equals(CurrentOutfit, targetOutfit, StringComparison.OrdinalIgnoreCase))
            return;

        _tempReturnOutfit = null;
        _tempSwapRoutinesLeft = 0;
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;

        string from = CurrentOutfit.ToLowerInvariant();
        string to = targetOutfit.ToLowerInvariant();
        var swapClips = GetSwapClips(from, to);

        if (swapClips.Count > 0)
        {
            PrependExitIfNeeded();
            CurrentOutfit = to;
            if (forcePersist) OutfitChanged?.Invoke(CurrentOutfit);
            EnqueueOrPlay(PickNoRepeat(swapClips), CompanionActivity.OutfitSwapping);
            return;
        }

        CurrentOutfit = to;
        if (forcePersist) OutfitChanged?.Invoke(CurrentOutfit);
        EnterRestPeriod(onSurface: true, canLedgeSit: false);
    }

    public void CtrlClickOutfitSwitch()
    {
        var outfits = GetAvailableOutfits();
        if (outfits.Count <= 1) return;
        int curIdx = outfits.FindIndex(o => string.Equals(o, CurrentOutfit, StringComparison.OrdinalIgnoreCase));
        string targetOutfit = outfits[(curIdx + 1) % outfits.Count];

        _tempReturnOutfit = null;
        _tempSwapRoutinesLeft = 0;
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;

        string from = CurrentOutfit.ToLowerInvariant();
        var swapClips = GetSwapClips(from, targetOutfit);

        PrependExitIfNeeded();
        CurrentOutfit = targetOutfit;
        OutfitChanged?.Invoke(CurrentOutfit);

        if (swapClips.Count > 0)
            EnqueueOrPlay(PickNoRepeat(swapClips), CompanionActivity.OutfitSwapping);

        // Follow the outfit switch with a fun random action in the new outfit
        var followUps = new[]
        {
            "emote_blow_kiss", "emote_happy_hops", "emote_hop_left_right",
            "react_happy_claps", "react_clap_happy", "react_wave_greet",
            "emote_playful_sway_tease", "emote_look_back_tease", "emote_touch_knees_stretch"
        }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
        if (followUps.Count > 0)
            _queuedAnimations.Enqueue(PickNoRepeat(followUps));

        if (_queuedAnimations.Count == 0 && CurrentAnimation.Outfit != CurrentOutfit)
            EnterRestPeriod(onSurface: true, canLedgeSit: false);
    }

    private List<string> GetAvailableOutfits()
    {
        return _manifest.Animations
            .Select(a => a.Outfit?.ToLowerInvariant())
            .Where(o => !string.IsNullOrWhiteSpace(o) && o != "shared" && o != "white")
            .Distinct()
            .OrderBy(o => o switch { "black" => 0, "red" => 1, "nun" => 2, _ => 3 })
            .ThenBy(o => o)
            .ToList()!;
    }

    private List<string> GetSwapClips(string fromOutfit, string toOutfit)
    {
        return new[] { "snap", "jump", "spin", "hop" }
            .Select(style => $"swap_{fromOutfit}_to_{toOutfit}_{style}")
            .Where(_manifest.AnimationMap.ContainsKey)
            .ToList();
    }

    public void ForceAction(string animationId)
    {
        if (!_manifest.AnimationMap.TryGetValue(animationId, out var anim))
            return;

        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (anim.Outfit is "black" or "red" or "nun" or "white")
            CurrentOutfit = anim.Outfit;

        // Gracefully exit sleeping/sitting/walking before jumping to a requested action!
        PrependExitIfNeeded();

        if ((anim.Id.Contains("idle_phone_scroll") || anim.Id.Contains("emote_phone_selfie")) && HasAnim("trans_stand_to_phone"))
            _queuedAnimations.Enqueue(BuildId("trans_stand_to_phone"));
        else if (anim.Id.Contains("emote_bend_tease_loop") && HasAnim("trans_stand_to_bend_tease"))
            _queuedAnimations.Enqueue(BuildId("trans_stand_to_bend_tease"));
        else if (anim.Id.Contains("idle_hang_ledge") && HasAnim("trans_stand_to_hang_ledge"))
            _queuedAnimations.Enqueue(BuildId("trans_stand_to_hang_ledge"));
        else if ((anim.Id.EndsWith("sit_floor_down") || anim.Id.Contains("hip_turn_tease") || anim.Id.Contains("playful_hip_tap")) && HasAnim("trans_stand_to_hip"))
            _queuedAnimations.Enqueue(BuildId("trans_stand_to_hip"));
        else if (anim.Id.Contains("idle_sit_floor_lean") && HasAnim("sit_floor_down") && HasAnim("trans_sit_to_lean"))
        {
            if (HasAnim("trans_stand_to_hip")) _queuedAnimations.Enqueue(BuildId("trans_stand_to_hip"));
            _queuedAnimations.Enqueue(BuildId("sit_floor_down"));
            _queuedAnimations.Enqueue(BuildId("trans_sit_to_lean"));
        }
        else if (anim.Id.Contains("idle_pray_kneel") && HasAnim("sit_floor_down") && HasAnim("trans_sit_to_pray_kneel"))
        {
            if (HasAnim("trans_stand_to_hip")) _queuedAnimations.Enqueue(BuildId("trans_stand_to_hip"));
            _queuedAnimations.Enqueue(BuildId("sit_floor_down"));
            _queuedAnimations.Enqueue(BuildId("trans_sit_to_pray_kneel"));
        }
        else if ((anim.Id.Contains("trans_sit_to_kneel") || anim.Id.Contains("trans_sit_to_recline_side")
               || anim.Id.Contains("yoga_sit_side_stretch") || anim.Id.Contains("yoga_sit_shoulder_twist")) && HasAnim("sit_floor_down"))
        {
            if (HasAnim("trans_stand_to_hip")) _queuedAnimations.Enqueue(BuildId("trans_stand_to_hip"));
            _queuedAnimations.Enqueue(BuildId("sit_floor_down"));
        }
        else if ((anim.Id.Contains("trans_kneel_to_all_fours") || anim.Id.Contains("yoga_cat_cow") || anim.Id.Contains("yoga_all_fours_leg_lift"))
              && HasAnim("sit_floor_down") && HasAnim("trans_sit_to_kneel"))
        {
            if (HasAnim("trans_stand_to_hip")) _queuedAnimations.Enqueue(BuildId("trans_stand_to_hip"));
            _queuedAnimations.Enqueue(BuildId("sit_floor_down"));
            _queuedAnimations.Enqueue(BuildId("trans_sit_to_kneel"));
            if (!anim.Id.Contains("trans_kneel_to_all_fours") && HasAnim("trans_kneel_to_all_fours"))
                _queuedAnimations.Enqueue(BuildId("trans_kneel_to_all_fours"));
        }
        else if ((anim.Id.Contains("yoga_squat_side_reach") || anim.Id.Contains("yoga_squat_pulse_breath")) && HasAnim("trans_stand_to_squat"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_stand_to_squat"));
        }

        var act = InferActivity(anim);
        EnqueueOrPlay(anim.Id, act, anim.IsLooping ? 3 : 0);

        // Always pair exit transitions so ForceAction never strands Grace in a dead-end pose
        if (anim.Id.Contains("sit_ledge") && HasAnim("trans_ledge_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_ledge_to_stand"));
        else if (anim.Id.Contains("move_walk") && HasAnim("trans_walk_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
        else if ((anim.Id.Contains("phone_selfie") || anim.Id.Contains("phone_scroll")) && HasAnim("trans_phone_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_phone_to_stand"));
        else if (anim.Id.Contains("bend_tease") && HasAnim("trans_bend_tease_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_bend_tease_to_stand"));
        else if (anim.Id.Contains("bend_wink") && HasAnim("trans_bend_wink_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_bend_wink_to_stand"));
        else if (anim.Id.Contains("lift_skirt") && HasAnim("trans_lift_skirt_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_lift_skirt_to_stand"));
        else if (anim.Id.Contains("look_back") && HasAnim("trans_look_back_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_look_back_to_stand"));
        else if (anim.Id.Contains("adjust_stocking") && HasAnim("trans_adjust_stocking_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_adjust_stocking_to_stand"));
        else if (anim.Id.Contains("lollipop") && HasAnim("trans_lollipop_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_lollipop_to_stand"));
        else if (anim.Id.Contains("read_book") && HasAnim("trans_read_book_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_read_book_to_stand"));
        else if (anim.Id.Contains("happy_arms") && HasAnim("trans_happy_arms_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_happy_arms_to_stand"));
        else if (anim.Id.Contains("lean_wall") && HasAnim("trans_lean_wall_to_stand"))
        {
            if (HasAnim("idle_lean_wall_breathe")) _queuedAnimations.Enqueue(BuildId("idle_lean_wall_breathe"));
            _queuedAnimations.Enqueue(BuildId("trans_lean_wall_to_stand"));
        }
        else if (anim.Id.Contains("hang_ledge") && HasAnim("trans_hang_ledge_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_hang_ledge_to_stand"));
        else if ((anim.Id.Contains("all_fours") || anim.Id.Contains("yoga_cat_cow") || anim.Id.Contains("yoga_all_fours"))
              && HasAnim("trans_all_fours_to_kneel") && HasAnim("trans_kneel_to_sit"))
        {
            if (anim.Id.Contains("trans_kneel_to_all_fours") && HasAnim("idle_all_fours_sway"))
                _queuedAnimations.Enqueue(BuildId("idle_all_fours_sway"));
            _queuedAnimations.Enqueue(BuildId("trans_all_fours_to_kneel"));
            _queuedAnimations.Enqueue(BuildId("trans_kneel_to_sit"));
            EnqueueFloorStandup();
        }
        else if (anim.Id.Contains("yoga_sit_"))
        {
            EnqueueFloorStandup();
        }
        else if (anim.Id.Contains("yoga_squat_") && HasAnim("trans_squat_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_squat_to_stand"));
        }
        else if (anim.Id.Contains("idle_pray_kneel") && HasAnim("trans_pray_kneel_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_pray_kneel_to_sit"));
            EnqueueFloorStandup();
        }
        else if (anim.Id.Contains("kneel") && HasAnim("trans_kneel_to_sit"))
        {
            if (anim.Id.Contains("trans_sit_to_kneel") && HasAnim("idle_kneel_hair_play"))
                _queuedAnimations.Enqueue(BuildId("idle_kneel_hair_play"));
            _queuedAnimations.Enqueue(BuildId("trans_kneel_to_sit"));
            EnqueueFloorStandup();
        }
        else if (anim.Id.Contains("recline_side") && HasAnim("trans_recline_side_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_recline_side_to_sit"));
            EnqueueFloorStandup();
        }
        else if (anim.Id.Contains("sit_floor_lean") && HasAnim("trans_sit_lean_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_sit_lean_to_sit"));
            EnqueueFloorStandup();
        }
        else if ((anim.Id.Contains("hip_turn_tease") || anim.Id.Contains("playful_hip_tap")) && HasAnim("trans_hip_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_hip_to_stand"));
        }
    }

    /// <summary>
    /// Plays a single animation immediately without entry/exit framing (used by the Dev Audit Studio).
    /// </summary>
    public void PlayAuditIsolated(string animationId)
    {
        if (!_manifest.AnimationMap.TryGetValue(animationId, out var anim))
            return;

        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (anim.Outfit is "black" or "red" or "nun" or "white")
            CurrentOutfit = anim.Outfit;

        PlayExact(anim.Id, InferActivity(anim), anim.IsLooping ? 2 : 0);
    }

    /// <summary>
    /// Plays an explicit Entry -> Target -> Exit animation sequence (used by the Dev Audit Studio).
    /// </summary>
    public void PlayAuditSequence(IReadOnlyList<string> animationIds)
    {
        if (animationIds.Count == 0)
            return;

        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;

        bool started = false;
        foreach (var id in animationIds)
        {
            if (!_manifest.AnimationMap.TryGetValue(id, out var anim))
                continue;
            if (!started)
            {
                if (anim.Outfit is "black" or "red" or "nun" or "white")
                    CurrentOutfit = anim.Outfit;
                PlayExact(anim.Id, InferActivity(anim), anim.IsLooping ? 2 : 0);
                started = true;
            }
            else
            {
                _queuedAnimations.Enqueue(anim.Id);
            }
        }
    }

    public void TurnAround()
    {
        if (CurrentAnimation.Id.Contains("walk_turn_180"))
            return;

        if (Activity is CompanionActivity.Walking or CompanionActivity.Running)
        {
            _turnsDuringCurrentWalk++;
            bool shouldStopAfterTurn = _turnsDuringCurrentWalk >= 2;
            bool wasRunning = CurrentAnimation.Id.Contains("move_run");
            _queuedAnimations.Clear();

            var turnClips = new[] { "trans_walk_turn_180", "trans_walk_turn_180_dance" }
                .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
            if (turnClips.Count > 0)
            {
                var chosenTurn = PickNoRepeat(turnClips);
                // Keep the CURRENT FacingRight while the pivot clip plays (Right->Left unmirrored, Left->Right mirrored),
                // then flip FacingRight once the pivot finishes so the resumed walk/stand faces the new direction!
                if (wasRunning && HasAnim("trans_run_to_walk"))
                {
                    PlayExact(BuildId("trans_run_to_walk"), CompanionActivity.Walking);
                    _queuedAnimations.Enqueue(chosenTurn);
                    _flipAfterCurrentAnimation = false;
                }
                else
                {
                    _flipAfterCurrentAnimation = true;
                    PlayExact(chosenTurn, CompanionActivity.Walking);
                }

                // Always guarantee a clean exit transition so Grace can NEVER loop forever between edges!
                if (shouldStopAfterTurn)
                {
                    if (HasAnim("trans_walk_to_stand"))
                        _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
                }
                else if (wasRunning && HasAnim("trans_walk_to_run"))
                {
                    _queuedAnimations.Enqueue(BuildId("trans_walk_to_run"));
                    _queuedAnimations.Enqueue(BuildId("move_run"));
                    if (HasAnim("trans_run_to_walk"))
                        _queuedAnimations.Enqueue(BuildId("trans_run_to_walk"));
                    if (HasAnim("trans_walk_to_stand"))
                        _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
                }
                else
                {
                    _queuedAnimations.Enqueue(BuildId("move_walk"));
                    if (HasAnim("trans_walk_to_stand"))
                        _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
                }
                return;
            }
            FacingRight = !FacingRight;
            if (HasAnim("trans_walk_to_stand"))
                PlayExact(BuildId("trans_walk_to_stand"), CompanionActivity.Idle);
            else
                EnterRestPeriod(onSurface: true, canLedgeSit: false);
        }
        else
        {
            FacingRight = !FacingRight;
        }
    }

    public void WakeUp()
    {
        _queuedAnimations.Clear();
        _restRemainingSec = 0;
        _flipAfterCurrentAnimation = false;
        if (HasAnim("state_wake_up"))
        {
            PlayExact(BuildId("state_wake_up"), CompanionActivity.Emote);
            if (HasAnim("sit_floor_standup"))
                _queuedAnimations.Enqueue(BuildId("sit_floor_standup"));
            return;
        }
        EnterRestPeriod(onSurface: true, canLedgeSit: false);
    }

    public bool Update(double dtSeconds, bool onSurface, bool canLedgeSit)
    {
        if (Activity == CompanionActivity.Resting)
        {
            _restRemainingSec -= dtSeconds;
            if (_restRemainingSec <= 0)
            {
                PickNextAutonomousBehavior(onSurface, canLedgeSit);
                return true;
            }
        }

        _frameAccumulator += dtSeconds * CurrentAnimation.Fps;
        if (_frameAccumulator < 1.0)
            return false;

        int steps = (int)_frameAccumulator;
        _frameAccumulator -= steps;

        int loopEnd = Math.Clamp(CurrentAnimation.LoopEndFrame, 0, CurrentAnimation.FrameCount - 1);
        int loopStart = Math.Clamp(CurrentAnimation.LoopStartFrame, 0, loopEnd);

        for (int s = 0; s < steps; s++)
        {
            if (CurrentAnimation.IsLooping || Activity == CompanionActivity.Resting)
            {
                CurrentFrame++;
                if (CurrentFrame > loopEnd)
                {
                    if (Activity == CompanionActivity.Resting || _loopRemaining > 0)
                    {
                        if (_loopRemaining > 0) _loopRemaining--;
                        CurrentFrame = loopStart;
                    }
                    else
                    {
                        OnSequenceCompleted(onSurface, canLedgeSit);
                        return true;
                    }
                }
            }
            else
            {
                if (CurrentFrame + 1 < CurrentAnimation.FrameCount)
                {
                    CurrentFrame++;
                }
                else
                {
                    OnSequenceCompleted(onSurface, canLedgeSit);
                    return true;
                }
            }
        }

        return false;
    }

    private void OnSequenceCompleted(bool onSurface, bool canLedgeSit)
    {
        if (_flipAfterCurrentAnimation)
        {
            FacingRight = !FacingRight;
            _flipAfterCurrentAnimation = false;
        }

        if (_queuedAnimations.Count > 0)
        {
            var nextId = _queuedAnimations.Dequeue();
            if (_manifest.AnimationMap.TryGetValue(nextId, out var nextAnim))
            {
                var nextAct = InferActivity(nextAnim);
                int loops = nextAnim.IsLooping ? _rng.Next(2, 5) : 0;
                if (nextAct == CompanionActivity.Sleeping) loops = _rng.Next(8, 16);
                PlayExact(nextId, nextAct, loops);
                if (nextId.Contains("walk_turn_180"))
                    _flipAfterCurrentAnimation = true;
                return;
            }
        }

        // Insert a longer natural calm rest period after finishing a standalone emote/walk/sit
        if (Activity != CompanionActivity.Resting && _rng.Next(100) < 85)
        {
            EnterRestPeriod(onSurface, canLedgeSit);
            return;
        }

        PickNextAutonomousBehavior(onSurface, canLedgeSit);
    }

    private void EnterRestPeriod(bool onSurface, bool canLedgeSit)
    {
        if (!onSurface)
        {
            BeginFall();
            return;
        }

        // Stay idling calmly in one spot for 6–14 seconds before picking the next routine
        _restRemainingSec = 6.0 + _rng.NextDouble() * 8.0;
        _turnsDuringCurrentWalk = 0;
        if (!TryPlay("idle_breathe_blink", CompanionActivity.Resting, loops: 99))
        {
            PickNextAutonomousBehavior(onSurface, canLedgeSit);
        }
    }

    public void PickNextAutonomousBehavior(bool onSurface, bool canLedgeSit)
    {
        if (!onSurface)
        {
            BeginFall();
            return;
        }

        // If currently in a temporary rare outfit swap, count down and return to user's outfit cleanly
        if (_tempReturnOutfit is not null)
        {
            if (_tempSwapRoutinesLeft <= 0)
            {
                string backTo = _tempReturnOutfit;
                var returnSwaps = GetSwapClips(CurrentOutfit.ToLowerInvariant(), backTo.ToLowerInvariant());
                _tempReturnOutfit = null;
                CurrentOutfit = backTo;
                if (returnSwaps.Count > 0)
                {
                    PlayExact(PickNoRepeat(returnSwaps), CompanionActivity.OutfitSwapping);
                    return;
                }
            }
            else
            {
                _tempSwapRoutinesLeft--;
            }
        }

        int roll = _rng.Next(100);

        // 3% Rare temporary outfit swap (when in user's selected outfit and swap clips exist) -> 1-2 routines -> return
        if (_tempReturnOutfit is null && roll >= 97)
        {
            string cur = CurrentOutfit.ToLowerInvariant();
            var altCandidates = GetAvailableOutfits()
                .Where(o => o != cur && GetSwapClips(cur, o).Count > 0)
                .ToList();
            if (altCandidates.Count > 0)
            {
                string alt = altCandidates[_rng.Next(altCandidates.Count)];
                var swapClips = GetSwapClips(cur, alt);
                _tempReturnOutfit = CurrentOutfit;
                _tempSwapRoutinesLeft = _rng.Next(1, 3);
                CurrentOutfit = alt;
                PlayExact(PickNoRepeat(swapClips), CompanionActivity.OutfitSwapping);
                return;
            }
        }

        // 12% Walk / Run locomotion graph (8% walk, 4% run)
        if (AutoRoamEnabled && roll < 12)
        {
            _turnsDuringCurrentWalk = 0;
            if (_rng.Next(100) < 35)
                FacingRight = !FacingRight;

            // Use ONLY trans_stand_to_walk_v2 (0.99 IoU seamless match with breathe_blink!)
            var walkStart = HasAnim("trans_stand_to_walk_v2") ? BuildId("trans_stand_to_walk_v2")
                          : HasAnim("trans_stand_to_walk") ? BuildId("trans_stand_to_walk")
                          : null;

            if (roll < 8 && HasAnim("move_walk"))
            {
                if (walkStart is not null)
                {
                    PlayExact(walkStart, CompanionActivity.Walking);
                    _queuedAnimations.Enqueue(BuildId("move_walk"));
                }
                else
                {
                    TryPlay("move_walk", CompanionActivity.Walking, loops: _rng.Next(2, 4));
                }
                if (HasAnim("trans_walk_to_hip") && HasAnim("trans_hip_to_crossed") && HasAnim("trans_crossed_to_stand") && _rng.Next(100) < 40)
                {
                    _queuedAnimations.Enqueue(BuildId("trans_walk_to_hip"));
                    _queuedAnimations.Enqueue(BuildId("trans_hip_to_crossed"));
                    _queuedAnimations.Enqueue(BuildId("trans_crossed_to_stand"));
                }
                else if (HasAnim("trans_walk_to_stand"))
                {
                    _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
                }
                return;
            }
            if (HasAnim("move_run"))
            {
                if (walkStart is not null && HasAnim("trans_walk_to_run"))
                {
                    PlayExact(walkStart, CompanionActivity.Walking);
                    _queuedAnimations.Enqueue(BuildId("move_walk"));
                    _queuedAnimations.Enqueue(BuildId("trans_walk_to_run"));
                    _queuedAnimations.Enqueue(BuildId("move_run"));
                    if (HasAnim("trans_run_to_walk"))
                        _queuedAnimations.Enqueue(BuildId("trans_run_to_walk"));
                }
                else
                {
                    TryPlay("move_run", CompanionActivity.Running, loops: _rng.Next(1, 3));
                }
                if (HasAnim("trans_walk_to_stand"))
                    _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
                return;
            }
        }

        // 16% Ledge sit routine (100% sealed with trans_ledge_to_stand exit!)
        if (canLedgeSit && roll is >= 12 and < 28 && HasAnim("sit_ledge_dangle"))
        {
            EnqueueLedgeRoutineAndExit(playFirstImmediately: true);
            return;
        }

        // 20% Floor Sit -> (randomized Sit Idle / Hair Flip) -> (optional Sleep) -> Standup chain
        if (roll is >= 28 and < 48 && HasAnim("sit_floor_down") && HasAnim("sit_floor_idle"))
        {
            if (HasAnim("trans_stand_to_hip"))
            {
                PlayExact(BuildId("trans_stand_to_hip"), CompanionActivity.SittingFloor);
                _queuedAnimations.Enqueue(BuildId("sit_floor_down"));
            }
            else
            {
                PlayExact(BuildId("sit_floor_down"), CompanionActivity.SittingFloor);
            }

            EnqueueFloorSitMoves();
            EnqueueExtendedFloorChain();

            if (_rng.Next(100) < 35 && HasAnim("state_lie_down") && HasAnim("state_sleep") && HasAnim("state_wake_up"))
            {
                _queuedAnimations.Enqueue(BuildId("state_lie_down"));
                _queuedAnimations.Enqueue(BuildId("state_sleep"));
                _queuedAnimations.Enqueue(BuildId("state_wake_up"));
            }
            EnqueueFloorStandup();
            return;
        }

        // 18% Full multi-pose chain: Stand -> Hip -> (1-2 random Hip moves) -> Crossed -> (random Crossed moves) -> Stand
        if (roll is >= 48 and < 66 && HasAnim("trans_stand_to_hip") && HasAnim("trans_hip_to_crossed") && HasAnim("trans_crossed_to_stand"))
        {
            PlayExact(BuildId("trans_stand_to_hip"), CompanionActivity.Idle);
            var hipMoves = new[]
            {
                "idle_hair_flip", "emote_dance", "emote_turn_tease_360",
                "emote_playful_twerk_wink", "emote_adjust_shorts_hip",
                "emote_adjust_garter_hip", "emote_squat_hip_sway",
                "idle_hip_sway", "emote_hip_turn_tease_360",
                "emote_hip_adjust_belt", "emote_playful_hip_tap", "idle_hip_adjust_veil"
            }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();

            if (hipMoves.Count > 0)
            {
                _queuedAnimations.Enqueue(PickNoRepeat(hipMoves));
                if (hipMoves.Count > 1 && _rng.Next(100) < 35)
                    _queuedAnimations.Enqueue(PickNoRepeat(hipMoves));
            }

            _queuedAnimations.Enqueue(BuildId("trans_hip_to_crossed"));

            var crossedMoves = new[]
            {
                "idle_shy_cover_mouth", "idle_crossed_play_necklace",
                "idle_crossed_adjust_top", "idle_crossed_leg_bounce", "idle_crossed_look_back",
                "idle_crossed_arms_shift", "idle_crossed_play_rosary"
            }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
            if (crossedMoves.Count > 0 && _rng.Next(100) < 85)
            {
                _queuedAnimations.Enqueue(PickNoRepeat(crossedMoves));
                if (crossedMoves.Count > 1 && _rng.Next(100) < 40)
                    _queuedAnimations.Enqueue(PickNoRepeat(crossedMoves));
            }
            if (HasAnim("trans_crossed_to_adjust_strap") && HasAnim("trans_adjust_strap_to_crossed") && _rng.Next(100) < 40)
            {
                _queuedAnimations.Enqueue(BuildId("trans_crossed_to_adjust_strap"));
                _queuedAnimations.Enqueue(BuildId("trans_adjust_strap_to_crossed"));
            }

            _queuedAnimations.Enqueue(BuildId("trans_crossed_to_stand"));
            return;
        }

        // 6% Side Wall Lean, Hang Ledge, Lift Skirt Tease, or Standing Squat Yoga chain (sealed entry + exit)
        if (roll is >= 66 and < 72)
        {
            var twoStepStandChains = new (string Enter, string Exit, CompanionActivity Act)[]
            {
                ("trans_stand_to_lift_skirt", "trans_lift_skirt_to_stand", CompanionActivity.Emote),
                ("trans_stand_to_look_back", "trans_look_back_to_stand", CompanionActivity.Emote),
                ("trans_stand_to_adjust_stocking", "trans_adjust_stocking_to_stand", CompanionActivity.Emote),
                ("trans_stand_to_lollipop", "trans_lollipop_to_stand", CompanionActivity.Emote),
                ("trans_stand_to_read_book", "trans_read_book_to_stand", CompanionActivity.Idle),
                ("trans_stand_to_happy_arms", "trans_happy_arms_to_stand", CompanionActivity.Emote),
            };
            var availChains = twoStepStandChains
                .Where(c => HasAnim(c.Enter) && HasAnim(c.Exit))
                .ToList();
            if (availChains.Count > 0 && _rng.Next(100) < 60)
            {
                var picked = availChains[_rng.Next(availChains.Count)];
                PlayExact(BuildId(picked.Enter), picked.Act);
                _queuedAnimations.Enqueue(BuildId(picked.Exit));
                return;
            }
            if (HasAnim("trans_stand_to_squat") && HasAnim("trans_squat_to_stand"))
            {
                if (HasAnim("trans_squat_to_wide") && HasAnim("trans_wide_to_squat") && _rng.Next(100) < 30)
                {
                    PlayExact(BuildId("trans_stand_to_squat"), CompanionActivity.Idle);
                    _queuedAnimations.Enqueue(BuildId("trans_squat_to_wide"));
                    _queuedAnimations.Enqueue(BuildId("trans_wide_to_squat"));
                    _queuedAnimations.Enqueue(BuildId("trans_squat_to_stand"));
                    return;
                }
                var squatYoga = new[] { "yoga_squat_side_reach", "yoga_squat_pulse_breath" }
                    .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
                if (squatYoga.Count > 0 && _rng.Next(100) < 40)
                {
                    PlayExact(BuildId("trans_stand_to_squat"), CompanionActivity.Idle);
                    _queuedAnimations.Enqueue(PickNoRepeat(squatYoga));
                    _queuedAnimations.Enqueue(BuildId("trans_squat_to_stand"));
                    return;
                }
            }
            if (HasAnim("trans_stand_to_lean_wall") && HasAnim("trans_lean_wall_to_stand")
                && (!HasAnim("trans_stand_to_hang_ledge") || _rng.Next(100) < 60))
            {
                PlayExact(BuildId("trans_stand_to_lean_wall"), CompanionActivity.Idle);
                if (HasAnim("idle_lean_wall_breathe"))
                    _queuedAnimations.Enqueue(BuildId("idle_lean_wall_breathe"));
                _queuedAnimations.Enqueue(BuildId("trans_lean_wall_to_stand"));
                return;
            }
            if (HasAnim("trans_stand_to_hang_ledge") && HasAnim("idle_hang_ledge") && HasAnim("trans_hang_ledge_to_stand"))
            {
                PlayExact(BuildId("trans_stand_to_hang_ledge"), CompanionActivity.Idle);
                _queuedAnimations.Enqueue(BuildId("idle_hang_ledge"));
                _queuedAnimations.Enqueue(BuildId("trans_hang_ledge_to_stand"));
                return;
            }
        }

        // 8% Full Bend Tease or Bend Wink chain: Stand -> Bend -> (Loop) -> Stand
        if (roll is >= 72 and < 80)
        {
            bool hasTease = HasAnim("trans_stand_to_bend_tease") && HasAnim("emote_bend_tease_loop") && HasAnim("trans_bend_tease_to_stand");
            bool hasWink = HasAnim("trans_stand_to_bend_wink") && HasAnim("trans_bend_wink_to_stand");
            if (hasWink && (!hasTease || _rng.Next(100) < 50))
            {
                PlayExact(BuildId("trans_stand_to_bend_wink"), CompanionActivity.Emote);
                _queuedAnimations.Enqueue(BuildId("trans_bend_wink_to_stand"));
                return;
            }
            if (hasTease)
            {
                PlayExact(BuildId("trans_stand_to_bend_tease"), CompanionActivity.Emote);
                _queuedAnimations.Enqueue(BuildId("emote_bend_tease_loop"));
                _queuedAnimations.Enqueue(BuildId("trans_bend_tease_to_stand"));
                return;
            }
            if (HasAnim("trans_stand_to_bend_tease") && HasAnim("trans_bend_tease_to_stand"))
            {
                PlayExact(BuildId("trans_stand_to_bend_tease"), CompanionActivity.Emote);
                _queuedAnimations.Enqueue(BuildId("trans_bend_tease_to_stand"));
                return;
            }
        }

        // 8% Full Smartphone chain: Stand -> Pull Phone -> (Scroll / Selfie) -> Put Phone Away -> Stand
        if (roll is >= 80 and < 88 && HasAnim("trans_stand_to_phone") && HasAnim("trans_phone_to_stand"))
        {
            var phoneMoves = new[] { "idle_phone_scroll", "emote_phone_selfie" }
                .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
            if (phoneMoves.Count > 0)
            {
                PlayExact(BuildId("trans_stand_to_phone"), CompanionActivity.Idle);
                _queuedAnimations.Enqueue(PickNoRepeat(phoneMoves));
                if (phoneMoves.Count > 1 && _rng.Next(100) < 40)
                    _queuedAnimations.Enqueue(PickNoRepeat(phoneMoves));
                _queuedAnimations.Enqueue(BuildId("trans_phone_to_stand"));
                return;
            }
        }

        // Otherwise weighted Neutral Stand Idle / Emote (ONLY anchored WanGP videos, never pose-specific or transition clips!)
        var allOutfit = _manifest.Animations
            .Where(a => string.Equals(a.Outfit, CurrentOutfit, StringComparison.OrdinalIgnoreCase)
                     && a.Category is AnimationCategory.Idle or AnimationCategory.Emote or AnimationCategory.Pose or AnimationCategory.React
                     && !a.Id.Contains("_trans_")
                     && !a.Id.Contains("squat_to_")
                     && !a.Id.Contains("bend_tease_loop")
                     && !a.Id.Contains("stand_to_bend_tease")
                     && !a.Id.Contains("bend_tease_to_stand")
                     && !a.Id.Contains("adjust_stocking")
                     && !a.Id.Contains("lollipop")
                     && !a.Id.Contains("read_book")
                     && !a.Id.Contains("happy_arms")
                     && !a.Id.Contains("wide_to_squat")
                     && !a.Id.Contains("crossed_play_rosary")
                     && !a.Id.Contains("hip_adjust_veil")
                     && !a.Id.Contains("pray_kneel")
                     && !a.Id.Contains("cross_legged")
                     && !a.Id.Contains("phone_scroll")
                     && !a.Id.Contains("phone_selfie")
                     && !a.Id.Contains("sit_ledge")
                     && !a.Id.Contains("sit_floor")
                     && !a.Id.Contains("adjust_shorts_hip")
                     && !a.Id.Contains("adjust_garter_hip")
                     && !a.Id.Contains("crossed_")
                     && !a.Id.Contains("shy_cover_mouth")
                     && !a.Id.Contains("hair_flip")
                     && !a.Id.Contains("dance")
                     && !a.Id.Contains("turn_tease_360")
                     && !a.Id.Contains("playful_twerk_wink")
                     && !a.Id.Contains("squat_hip_sway")
                     && !a.Id.Contains("bend_wink")
                     && !a.Id.Contains("lean_wall")
                     && !a.Id.Contains("hang_ledge")
                     && !a.Id.Contains("adjust_strap")
                     && !a.Id.Contains("kneel")
                     && !a.Id.Contains("all_fours")
                     && !a.Id.Contains("recline_side")
                     && !a.Id.Contains("sit_to_lean")
                     && !a.Id.Contains("sit_floor_lean")
                     && !a.Id.Contains("yoga_")
                     && !a.Id.Contains("hip_sway")
                     && !a.Id.Contains("hip_turn_tease")
                     && !a.Id.Contains("hip_adjust_belt")
                     && !a.Id.Contains("playful_hip_tap")
                     && !a.Id.Contains("lift_skirt")
                     && !a.Id.Contains("stand_to_look_back")
                     && !a.Id.Contains("look_back_to_stand"))
            .ToList();

        var anchored = allOutfit.Where(IsAnchored).ToList();
        var candidates = anchored.Count > 0 ? anchored : allOutfit;

        if (candidates.Count == 0)
            candidates = _manifest.Animations.Where(a => a.Category == AnimationCategory.Idle).ToList();

        var chosen = PickWeighted(candidates);
        if (chosen is not null)
        {
            _lastRandomId = chosen.Id;
            PlayExact(chosen.Id, chosen.Category == AnimationCategory.Emote ? CompanionActivity.Emote : CompanionActivity.Idle);
        }
    }

    private void EnqueueLedgeRoutineAndExit(bool playFirstImmediately = false)
    {
        var ledgeMoves = new[]
        {
            "sit_ledge_dangle", "sit_ledge_legs_spread",
            "sit_ledge_adjust_top", "sit_ledge_hair_flip", "sit_ledge_cross_legs",
            "sit_ledge_swing_feet", "sit_ledge_lean_back_wave", "sit_ledge_look_cross"
        }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();

        if (ledgeMoves.Count == 0) return;

        var first = PickNoRepeat(ledgeMoves);
        if (playFirstImmediately)
            PlayExact(first, CompanionActivity.SittingLedge, loops: _manifest.AnimationMap[first].IsLooping ? _rng.Next(2, 5) : 0);
        else
            _queuedAnimations.Enqueue(first);

        if (ledgeMoves.Count > 1 && _rng.Next(100) < 60)
            _queuedAnimations.Enqueue(PickNoRepeat(ledgeMoves));

        if (HasAnim("trans_ledge_to_stand"))
            _queuedAnimations.Enqueue(BuildId("trans_ledge_to_stand"));
    }

    private void EnqueueFloorStandup()
    {
        var standups = new[] { "sit_floor_standup", "sit_floor_standup_v2" }
            .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
        if (standups.Count > 0)
            _queuedAnimations.Enqueue(PickNoRepeat(standups));
    }

    private void EnqueueFloorSitMoves()
    {
        var sitMoves = new[]
        {
            "sit_floor_idle", "sit_floor_hair_flip",
            "sit_floor_look_around", "sit_floor_lean_head_tilt",
            "yoga_sit_side_stretch", "yoga_sit_shoulder_twist"
        }.Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
        if (sitMoves.Count == 0) return;

        _queuedAnimations.Enqueue(PickNoRepeat(sitMoves));
        if (sitMoves.Count > 1 && _rng.Next(100) < 60)
            _queuedAnimations.Enqueue(PickNoRepeat(sitMoves));
    }

    private void EnqueueExtendedFloorChain()
    {
        if (_rng.Next(100) >= 45) return;

        var branches = new List<Action>();
        if (HasAnim("trans_sit_to_lean") && HasAnim("idle_sit_floor_lean") && HasAnim("trans_sit_lean_to_sit"))
        {
            branches.Add(() =>
            {
                _queuedAnimations.Enqueue(BuildId("trans_sit_to_lean"));
                _queuedAnimations.Enqueue(BuildId("idle_sit_floor_lean"));
                _queuedAnimations.Enqueue(BuildId("trans_sit_lean_to_sit"));
            });
        }
        if (HasAnim("trans_sit_to_kneel") && HasAnim("trans_kneel_to_sit"))
        {
            branches.Add(() =>
            {
                _queuedAnimations.Enqueue(BuildId("trans_sit_to_kneel"));
                if (HasAnim("idle_kneel_hair_play"))
                    _queuedAnimations.Enqueue(BuildId("idle_kneel_hair_play"));
                if (HasAnim("trans_kneel_to_all_fours") && HasAnim("trans_all_fours_to_kneel") && _rng.Next(100) < 70)
                {
                    _queuedAnimations.Enqueue(BuildId("trans_kneel_to_all_fours"));
                    var allFoursMoves = new[] { "idle_all_fours_sway", "yoga_cat_cow", "yoga_all_fours_leg_lift" }
                        .Select(BuildId).Where(_manifest.AnimationMap.ContainsKey).ToList();
                    if (allFoursMoves.Count > 0)
                        _queuedAnimations.Enqueue(PickNoRepeat(allFoursMoves));
                    _queuedAnimations.Enqueue(BuildId("trans_all_fours_to_kneel"));
                }
                _queuedAnimations.Enqueue(BuildId("trans_kneel_to_sit"));
            });
        }
        if (HasAnim("trans_sit_to_recline_side") && HasAnim("trans_recline_side_to_sit"))
        {
            branches.Add(() =>
            {
                _queuedAnimations.Enqueue(BuildId("trans_sit_to_recline_side"));
                _queuedAnimations.Enqueue(BuildId("trans_recline_side_to_sit"));
            });
        }
        if (HasAnim("trans_sit_to_pray_kneel") && HasAnim("idle_pray_kneel") && HasAnim("trans_pray_kneel_to_sit"))
        {
            branches.Add(() =>
            {
                _queuedAnimations.Enqueue(BuildId("trans_sit_to_pray_kneel"));
                _queuedAnimations.Enqueue(BuildId("idle_pray_kneel"));
                _queuedAnimations.Enqueue(BuildId("trans_pray_kneel_to_sit"));
            });
        }
        if (HasAnim("trans_sit_to_cross_legged") && HasAnim("trans_cross_legged_to_sit"))
        {
            branches.Add(() =>
            {
                _queuedAnimations.Enqueue(BuildId("trans_sit_to_cross_legged"));
                _queuedAnimations.Enqueue(BuildId("trans_cross_legged_to_sit"));
            });
        }

        if (branches.Count > 0)
            branches[_rng.Next(branches.Count)]();
    }

    private void PrependExitIfNeeded()
    {
        var curId = CurrentAnimation.Id;

        if (Activity == CompanionActivity.Sleeping && HasAnim("state_wake_up"))
        {
            _queuedAnimations.Enqueue(BuildId("state_wake_up"));
            EnqueueFloorStandup();
        }
        else if ((curId.Contains("all_fours") || curId.Contains("yoga_cat_cow") || curId.Contains("yoga_all_fours"))
              && HasAnim("trans_all_fours_to_kneel") && HasAnim("trans_kneel_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_all_fours_to_kneel"));
            _queuedAnimations.Enqueue(BuildId("trans_kneel_to_sit"));
            EnqueueFloorStandup();
        }
        else if (curId.Contains("kneel") && !curId.Contains("kneel_to_sit") && HasAnim("trans_kneel_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_kneel_to_sit"));
            EnqueueFloorStandup();
        }
        else if (curId.Contains("recline_side") && !curId.Contains("recline_side_to_sit") && HasAnim("trans_recline_side_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_recline_side_to_sit"));
            EnqueueFloorStandup();
        }
        else if ((curId.Contains("sit_floor_lean") || curId.Contains("sit_to_lean")) && HasAnim("trans_sit_lean_to_sit"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_sit_lean_to_sit"));
            EnqueueFloorStandup();
        }
        else if (Activity == CompanionActivity.SittingFloor && !curId.Contains("standup"))
        {
            EnqueueFloorStandup();
        }
        else if (Activity == CompanionActivity.SittingLedge && !curId.Contains("ledge_to_stand") && HasAnim("trans_ledge_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_ledge_to_stand"));
        }
        else if (Activity == CompanionActivity.Running && HasAnim("trans_run_to_walk") && HasAnim("trans_walk_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_run_to_walk"));
            _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
        }
        else if (Activity is CompanionActivity.Walking or CompanionActivity.Running && !curId.Contains("walk_to_stand") && HasAnim("trans_walk_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_walk_to_stand"));
        }
        else if (curId.Contains("lean_wall") && !curId.Contains("lean_wall_to_stand") && HasAnim("trans_lean_wall_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_lean_wall_to_stand"));
        }
        else if (curId.Contains("hang_ledge") && !curId.Contains("hang_ledge_to_stand") && HasAnim("trans_hang_ledge_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_hang_ledge_to_stand"));
        }
        else if (curId.Contains("bend_tease") && !curId.Contains("bend_tease_to_stand") && HasAnim("trans_bend_tease_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_bend_tease_to_stand"));
        }
        else if (curId.Contains("happy_arms") && !curId.Contains("happy_arms_to_stand") && HasAnim("trans_happy_arms_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_happy_arms_to_stand"));
        }
        else if (curId.Contains("bend_wink") && !curId.Contains("bend_wink_to_stand") && HasAnim("trans_bend_wink_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_bend_wink_to_stand"));
        }
        else if (curId.Contains("lift_skirt") && !curId.Contains("lift_skirt_to_stand") && HasAnim("trans_lift_skirt_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_lift_skirt_to_stand"));
        }
        else if (curId.Contains("look_back") && !curId.Contains("look_back_to_stand") && HasAnim("trans_look_back_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_look_back_to_stand"));
        }
        else if (curId.Contains("adjust_stocking") && !curId.Contains("adjust_stocking_to_stand") && HasAnim("trans_adjust_stocking_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_adjust_stocking_to_stand"));
        }
        else if (curId.Contains("lollipop") && !curId.Contains("lollipop_to_stand") && HasAnim("trans_lollipop_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_lollipop_to_stand"));
        }
        else if (curId.Contains("read_book") && !curId.Contains("read_book_to_stand") && HasAnim("trans_read_book_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_read_book_to_stand"));
        }
        else if (curId.Contains("phone") && !curId.Contains("phone_to_stand") && HasAnim("trans_phone_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_phone_to_stand"));
        }
        else if (curId.Contains("squat") && !curId.Contains("squat_to_stand") && !curId.Contains("squat_hip_sway") && HasAnim("trans_squat_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_squat_to_stand"));
        }
        else if (curId.Contains("adjust_strap") && HasAnim("trans_adjust_strap_to_crossed") && HasAnim("trans_crossed_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_adjust_strap_to_crossed"));
            _queuedAnimations.Enqueue(BuildId("trans_crossed_to_stand"));
        }
        else if (curId.Contains("crossed") && !curId.Contains("crossed_to_stand") && HasAnim("trans_crossed_to_stand"))
        {
            _queuedAnimations.Enqueue(BuildId("trans_crossed_to_stand"));
        }
        else if ((curId.Contains("stand_to_hip") || curId.Contains("hip_sway") || curId.Contains("hip_turn_tease")
               || curId.Contains("hip_adjust_belt") || curId.Contains("playful_hip_tap")))
        {
            if (HasAnim("trans_hip_to_stand"))
                _queuedAnimations.Enqueue(BuildId("trans_hip_to_stand"));
            else if (HasAnim("trans_hip_to_crossed") && HasAnim("trans_crossed_to_stand"))
            {
                _queuedAnimations.Enqueue(BuildId("trans_hip_to_crossed"));
                _queuedAnimations.Enqueue(BuildId("trans_crossed_to_stand"));
            }
        }
    }

    private void EnqueueOrPlay(string id, CompanionActivity activity, int loops = 0)
    {
        if (_queuedAnimations.Count > 0)
        {
            var first = _queuedAnimations.Dequeue();
            _queuedAnimations.Enqueue(id);
            PlayExact(first, InferActivity(_manifest.AnimationMap[first]));
            return;
        }
        PlayExact(id, activity, loops);
    }

    private static bool IsAnchored(AnimationDefinition a)
        => a.MetricsByHeight.Values.Any(m => m.AnchorOffsetX.HasValue);

    private string PickNoRepeat(List<string> ids)
    {
        if (ids.Count <= 1) return ids[0];
        var filtered = ids.Where(id => id != _lastRandomId).ToList();
        var pool = filtered.Count > 0 ? filtered : ids;
        var picked = pool[_rng.Next(pool.Count)];
        _lastRandomId = picked;
        return picked;
    }

    private AnimationDefinition? PickWeighted(List<AnimationDefinition> list)
    {
        if (list.Count == 0) return null;
        var pool = list.Count > 1 ? list.Where(x => x.Id != _lastRandomId).ToList() : list;
        if (pool.Count == 0) pool = list;
        int total = pool.Sum(x => Math.Max(1, x.Weight));
        int r = _rng.Next(total);
        int acc = 0;
        foreach (var item in pool)
        {
            acc += Math.Max(1, item.Weight);
            if (r < acc) return item;
        }
        return pool[0];
    }

    private bool TryPlay(string suffix, CompanionActivity activity, int loops = 0, bool instantCut = false)
    {
        var id = BuildId(suffix);
        if (!_manifest.AnimationMap.ContainsKey(id))
            return false;
        PlayExact(id, activity, loops, instantCut);
        return true;
    }

    private void PlayExact(string id, CompanionActivity activity, int loops = 0, bool instantCut = false)
    {
        var prevAnim = CurrentAnimation;
        int prevFrame = CurrentFrame;
        bool prevFlip = prevAnim.AllowMirror && !FacingRight;

        CurrentAnimation = _manifest.AnimationMap[id];
        Activity = activity;
        CurrentFrame = Math.Clamp(CurrentAnimation.LoopStartFrame, 0, CurrentAnimation.FrameCount - 1);
        _frameAccumulator = 0;
        _loopRemaining = loops;

        if (prevAnim.Id != CurrentAnimation.Id)
            AnimationChanged?.Invoke(prevAnim, prevFrame, prevFlip, instantCut);
    }

    private bool HasAnim(string suffix) => _manifest.AnimationMap.ContainsKey(BuildId(suffix));
    private string BuildId(string suffix) => $"{CurrentOutfit}_{suffix}";
    private AnimationDefinition? ResolveFallback(string id) => _manifest.AnimationMap.GetValueOrDefault(id);

    private static CompanionActivity InferActivity(AnimationDefinition anim) => anim.Id switch
    {
        var s when s.Contains("sleep") => CompanionActivity.Sleeping,
        var s when s.Contains("sit_ledge") => CompanionActivity.SittingLedge,
        var s when s.Contains("sit_floor") => CompanionActivity.SittingFloor,
        var s when s.Contains("walk") => CompanionActivity.Walking,
        var s when s.Contains("run") => CompanionActivity.Running,
        var s when s.Contains("freefall") => CompanionActivity.Falling,
        _ => CompanionActivity.Idle
    };
}
