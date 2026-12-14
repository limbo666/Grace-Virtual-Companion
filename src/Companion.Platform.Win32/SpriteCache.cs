using Companion.Core.Engine;
using Companion.Core.Models;
using SkiaSharp;

namespace Companion.Platform.Win32;

public sealed class SpriteCache : IDisposable
{
    private readonly CompanionPackage _package;
    private readonly Dictionary<string, SKBitmap> _strips = new(StringComparer.OrdinalIgnoreCase);
    private int _heightPreset;

    public int HeightPreset => _heightPreset;

    public SpriteCache(CompanionPackage package, int heightPreset)
    {
        _package = package;
        _heightPreset = heightPreset;
    }

    public void SetHeightPreset(int heightPreset)
    {
        if (_heightPreset == heightPreset)
            return;

        Clear();
        _heightPreset = heightPreset;
    }

    public SKBitmap? GetStrip(AnimationDefinition anim)
    {
        string key = $"{_heightPreset}:{anim.FileName}";
        if (_strips.TryGetValue(key, out var existing))
            return existing;

        string path = _package.GetSpritePath(_heightPreset, anim.FileName);
        if (!File.Exists(path))
            return null;

        using var stream = File.OpenRead(path);
        var decoded = SKBitmap.Decode(stream);
        if (decoded is null)
            return null;

        // Ensure premultiplied BGRA8888 for direct Win32 UpdateLayeredWindow blitting
        if (decoded.ColorType == SKColorType.Bgra8888 && decoded.AlphaType == SKAlphaType.Premul)
        {
            _strips[key] = decoded;
            return decoded;
        }

        var premul = new SKBitmap(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(premul))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(decoded, 0, 0);
        }
        decoded.Dispose();

        _strips[key] = premul;
        return premul;
    }

    public void Clear()
    {
        foreach (var bmp in _strips.Values)
            bmp.Dispose();
        _strips.Clear();
    }

    public void Dispose() => Clear();
}
