using System.Text.Json;
using Companion.Core.Engine;
using Companion.Core.Models;
using SkiaSharp;

var workspaceRoot = FindWorkspaceRoot(AppContext.BaseDirectory)
    ?? Directory.GetCurrentDirectory();

var assetsDir = Path.Combine(workspaceRoot, "Assets");
var outputRoot = Path.Combine(workspaceRoot, "Companions", "Grace");
var spritesRoot = Path.Combine(outputRoot, "sprites");

if (!Directory.Exists(assetsDir))
{
    Console.Error.WriteLine($"Assets directory not found: {assetsDir}");
    return 1;
}

int[] targetHeights = [200, 280, 380];
foreach (var h in targetHeights)
    Directory.CreateDirectory(Path.Combine(spritesRoot, h.ToString()));

var files = Directory.GetFiles(assetsDir, "*.png")
    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
    .ToArray();

Console.WriteLine($"Processing {files.Length} sprite strips with union-bounds & scale normalization...");

var manifest = new CompanionManifest
{
    Id = "grace",
    DisplayName = "Grace",
    Version = "1.0.0",
    Author = "User",
    DefaultOutfit = "black",
    DefaultHeightPx = 280,
    ScalePresets = new Dictionary<string, int>
    {
        ["Small"] = 200,
        ["Medium"] = 280,
        ["Large"] = 380
    }
};

foreach (var file in files)
{
    var fileName = Path.GetFileName(file);
    var id = Path.GetFileNameWithoutExtension(file);

    using var stream = File.OpenRead(file);
    using var rawBitmap = SKBitmap.Decode(stream);
    if (rawBitmap is null)
    {
        Console.WriteLine($"[WARN] Could not decode {fileName}");
        continue;
    }

    const int frameCount = 16;
    int srcFrameW = rawBitmap.Width / frameCount;
    int srcFrameH = rawBitmap.Height;

    using var premulBitmap = new SKBitmap(rawBitmap.Width, rawBitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
    using (var canvas = new SKCanvas(premulBitmap))
    {
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(rawBitmap, 0, 0);
    }

    // Use union bounding box across all 16 frames so arms/hair/hearts never shift the planted body!
    var (minX, minY, maxX, maxY) = MeasureUnionBounds(premulBitmap, frameCount, srcFrameW, srcFrameH);
    int pad = 2;
    minX = Math.Max(0, minX - pad);
    minY = Math.Max(0, minY - pad);
    maxX = Math.Min(srcFrameW - 1, maxX + pad);
    maxY = Math.Min(srcFrameH - 1, maxY + pad);

    int cropW = Math.Max(1, maxX - minX + 1);
    int cropH = Math.Max(1, maxY - minY + 1);
    int baselineOffsetFromBottom = (srcFrameH - 1) - maxY;

    double scaleAdjust = GetScaleNormalization(id);
    var animDef = CreateAnimationDefinition(id, fileName, frameCount);

    foreach (var targetPresetH in targetHeights)
    {
        double scale = (targetPresetH / (double)srcFrameH) * scaleAdjust;
        int dstFrameW = Math.Max(1, (int)Math.Round(cropW * scale));
        int dstFrameH = Math.Max(1, (int)Math.Round(cropH * scale));
        int dstBaselineOffset = (int)Math.Round(baselineOffsetFromBottom * scale);

        using var outStrip = new SKBitmap(dstFrameW * frameCount, dstFrameH, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var outCanvas = new SKCanvas(outStrip))
        {
            outCanvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint
            {
                IsAntialias = true,
                FilterQuality = SKFilterQuality.High
            };

            for (int f = 0; f < frameCount; f++)
            {
                var srcRect = new SKRect(f * srcFrameW + minX, minY, f * srcFrameW + minX + cropW, minY + cropH);
                var dstRect = new SKRect(f * dstFrameW, 0, (f + 1) * dstFrameW, dstFrameH);
                outCanvas.DrawBitmap(premulBitmap, srcRect, dstRect, paint);
            }
        }

        var outPath = Path.Combine(spritesRoot, targetPresetH.ToString(), fileName);
        using var outImage = SKImage.FromBitmap(outStrip);
        using var data = outImage.Encode(SKEncodedImageFormat.Png, 100);
        using var outFs = File.OpenWrite(outPath);
        data.SaveTo(outFs);

        animDef.MetricsByHeight[targetPresetH] = new ProcessedStripMetrics
        {
            FrameWidth = dstFrameW,
            FrameHeight = dstFrameH,
            FrameCount = frameCount,
            BaselineOffsetFromBottom = dstBaselineOffset
        };
    }

    manifest.Animations.Add(animDef);
}

var manifestJson = JsonSerializer.Serialize(manifest, CompanionLoader.SerializerOptions);
File.WriteAllText(Path.Combine(outputRoot, "companion.json"), manifestJson);
Console.WriteLine($"Done! Wrote union-aligned companion.json with {manifest.Animations.Count} animations.");
return 0;

static double GetScaleNormalization(string id) => id switch
{
    "black_sit_floor_idle" => 0.58,
    "red_sit_floor_idle" => 0.65,
    "black_state_lie_down" => 0.65,
    "black_state_sleep" => 0.80,
    _ => 1.0
};

static (int minX, int minY, int maxX, int maxY) MeasureUnionBounds(SKBitmap bmp, int frameCount, int frameW, int frameH)
{
    int minX = frameW - 1, minY = frameH - 1, maxX = 0, maxY = 0;
    var pixels = bmp.GetPixelSpan();
    int stride = bmp.RowBytes;

    for (int f = 0; f < frameCount; f++)
    {
        int xOffset = f * frameW;
        for (int y = 0; y < frameH; y++)
        {
            int rowStart = y * stride;
            for (int x = 0; x < frameW; x++)
            {
                byte alpha = pixels[rowStart + (xOffset + x) * 4 + 3];
                if (alpha > 8)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }
    }

    if (maxX < minX || maxY < minY)
        return (0, 0, frameW - 1, frameH - 1);

    return (minX, minY, maxX, maxY);
}

static AnimationDefinition CreateAnimationDefinition(string id, string fileName, int frameCount)
{
    var parts = id.Split('_', 2);
    string outfit = parts[0];
    string rest = parts.Length > 1 ? parts[1] : id;

    var category = rest switch
    {
        var s when s.StartsWith("move_") => AnimationCategory.Move,
        var s when s.StartsWith("physics_") => AnimationCategory.Physics,
        var s when s.StartsWith("sit_") => AnimationCategory.Sit,
        var s when s.StartsWith("state_") => AnimationCategory.State,
        var s when s.StartsWith("react_") => AnimationCategory.React,
        var s when s.StartsWith("emote_") => AnimationCategory.Emote,
        var s when s.StartsWith("pose_") => AnimationCategory.Pose,
        _ when outfit == "swap" => AnimationCategory.Swap,
        _ => AnimationCategory.Idle
    };

    bool isLoop = id.Contains("walk") || id.Contains("run") || id.Contains("freefall") ||
                  id.Contains("held_dangle") || id.Contains("sit_ledge") ||
                  id.Contains("sit_floor_idle") || id.Contains("state_sleep");

    int loopStart = 0;
    int loopEnd = frameCount - 1;
    if (id.Contains("freefall"))
        loopEnd = 8;

    double fps = id switch
    {
        var s when s.Contains("move_walk") => 10.0,
        var s when s.Contains("move_run") => 13.0,
        var s when s.Contains("emote_dance") => 7.5,
        var s when s.Contains("state_sleep") => 5.0,
        var s when s.Contains("sit_floor_idle") || s.Contains("sit_ledge") => 7.0,
        var s when s.Contains("breathe_blink") => 7.5,
        var s when s.Contains("blow_kiss") || s.Contains("wave_greet") || s.Contains("happy_hearts") => 9.5,
        _ when category == AnimationCategory.Idle => 8.5,
        _ when category == AnimationCategory.Emote => 9.0,
        _ => 10.0
    };

    double moveSpeedX = id switch
    {
        var s when s.Contains("move_walk") => 62.0,
        var s when s.Contains("move_run") => 145.0,
        _ => 0.0
    };

    bool allowMirror = id.Contains("walk") || id.Contains("run") || id.Contains("freefall");

    var anchor = id.Contains("sit_ledge") ? AnchorMode.LedgeTop
               : id.Contains("freefall") || id.Contains("held_dangle") ? AnchorMode.Center
               : AnchorMode.BottomCenter;

    int weight = id switch
    {
        var s when s.Contains("breathe_blink") => 28,
        var s when s.Contains("hip_shift") || s.Contains("hands_hips") => 15,
        var s when s.Contains("phone_scroll") => 16,
        var s when s.Contains("bend_tease") || s.Contains("adjust_") => 6,
        _ => 10
    };

    return new AnimationDefinition
    {
        Id = id,
        DisplayName = ToTitle(rest),
        Outfit = outfit,
        Category = category,
        FileName = fileName,
        FrameCount = frameCount,
        LoopStartFrame = loopStart,
        LoopEndFrame = loopEnd,
        Fps = fps,
        IsLooping = isLoop,
        AllowMirror = allowMirror,
        MoveSpeedX = moveSpeedX,
        Anchor = anchor,
        Weight = weight
    };
}

static string ToTitle(string raw)
{
    var words = raw.Split('_', StringSplitOptions.RemoveEmptyEntries);
    return string.Join(' ', words.Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
}

static string? FindWorkspaceRoot(string startDir)
{
    var dir = new DirectoryInfo(startDir);
    while (dir is not null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) &&
            Directory.Exists(Path.Combine(dir.FullName, "src")))
            return dir.FullName;
        dir = dir.Parent;
    }
    return null;
}
