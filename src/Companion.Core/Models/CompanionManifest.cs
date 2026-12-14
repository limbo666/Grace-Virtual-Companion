using System.Text.Json.Serialization;

namespace Companion.Core.Models;

public enum AnimationCategory
{
    Idle,
    Move,
    Physics,
    Sit,
    State,
    React,
    Emote,
    Pose,
    Swap
}

public enum AnchorMode
{
    BottomCenter,
    Center,
    LedgeTop
}

public sealed class ProcessedStripMetrics
{
    public int FrameWidth { get; set; }
    public int FrameHeight { get; set; }
    public int FrameCount { get; set; }
    public int BaselineOffsetFromBottom { get; set; }
    /// <summary>
    /// Exact X offset (pixels) of the cropped frame's LEFT edge relative to the universal world X origin.
    /// Null falls back to centering at -FrameWidth / 2.
    /// </summary>
    public int? AnchorOffsetX { get; set; }
    /// <summary>
    /// Exact Y offset (pixels) of the cropped frame's BOTTOM edge relative to the universal ground Y origin.
    /// Null falls back to BaselineOffsetFromBottom.
    /// </summary>
    public int? AnchorOffsetY { get; set; }
}

public sealed class AnimationDefinition
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Outfit { get; set; } = "black";
    public AnimationCategory Category { get; set; } = AnimationCategory.Idle;
    public string FileName { get; set; } = string.Empty;
    public int FrameCount { get; set; } = 16;
    public int LoopStartFrame { get; set; } = 0;
    public int LoopEndFrame { get; set; } = 15;
    public double Fps { get; set; } = 12.0;
    public bool IsLooping { get; set; } = false;
    public bool AllowMirror { get; set; } = false;
    public double MoveSpeedX { get; set; } = 0.0;
    public AnchorMode Anchor { get; set; } = AnchorMode.BottomCenter;
    public int Weight { get; set; } = 10;
    public Dictionary<int, ProcessedStripMetrics> MetricsByHeight { get; set; } = new();
}

public sealed class CompanionManifest
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "User";
    public string DefaultOutfit { get; set; } = "black";
    public int DefaultHeightPx { get; set; } = 280;
    public Dictionary<string, int> ScalePresets { get; set; } = new()
    {
        ["Small"] = 200,
        ["Medium"] = 280,
        ["Large"] = 380
    };
    public List<AnimationDefinition> Animations { get; set; } = new();

    [JsonIgnore]
    public Dictionary<string, AnimationDefinition> AnimationMap { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public void BuildIndex()
    {
        AnimationMap = Animations.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
    }
}
