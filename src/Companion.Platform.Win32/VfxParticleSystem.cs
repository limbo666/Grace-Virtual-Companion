using SkiaSharp;

namespace Companion.Platform.Win32;

public enum VfxKind
{
    Heart,
    Sparkle,
    SleepZ
}

public sealed class VfxParticleSystem
{
    private sealed class Particle
    {
        public VfxKind Kind;
        public float X;          // Relative to Grace's foot-center X
        public float Y;          // Relative to Grace's foot-bottom Y (negative = up)
        public float Vx;
        public float Vy;
        public float Size;
        public float Age;
        public float MaxAge;
        public float SwayPhase;
        public float Rotation;
        public SKColor Color;
    }

    private readonly List<Particle> _particles = new();
    private readonly Random _rng = new();

    public bool HasActiveParticles => _particles.Count > 0;

    public void EmitHeartBurst(float originX, float originY, int count = 5)
    {
        for (int i = 0; i < count; i++)
        {
            _particles.Add(new Particle
            {
                Kind = VfxKind.Heart,
                X = originX + (float)(_rng.NextDouble() * 28 - 14),
                Y = originY + (float)(_rng.NextDouble() * 18 - 9),
                Vx = (float)(_rng.NextDouble() * 34 - 17),
                Vy = -(float)(48 + _rng.NextDouble() * 40),
                Size = (float)(10 + _rng.NextDouble() * 10),
                MaxAge = (float)(1.3 + _rng.NextDouble() * 0.9),
                SwayPhase = (float)(_rng.NextDouble() * Math.PI * 2),
                Color = _rng.Next(2) == 0 ? new SKColor(255, 78, 128) : new SKColor(255, 118, 165)
            });
        }
    }

    public void EmitSparkleBurst(float originX, float originY, int count = 12)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.PI * 2;
            float speed = (float)(28 + _rng.NextDouble() * 85);
            _particles.Add(new Particle
            {
                Kind = VfxKind.Sparkle,
                X = originX + (float)(Math.Cos(angle) * 14),
                Y = originY + (float)(Math.Sin(angle) * 28),
                Vx = (float)(Math.Cos(angle) * speed),
                Vy = (float)(Math.Sin(angle) * speed * 0.7 - 20),
                Size = (float)(7 + _rng.NextDouble() * 9),
                MaxAge = (float)(0.65 + _rng.NextDouble() * 0.65),
                Rotation = (float)(_rng.NextDouble() * 180),
                Color = _rng.Next(2) == 0 ? new SKColor(255, 224, 102) : new SKColor(255, 250, 210)
            });
        }
    }

    public void EmitSleepZ(float originX, float originY)
    {
        _particles.Add(new Particle
        {
            Kind = VfxKind.SleepZ,
            X = originX + (float)(_rng.NextDouble() * 10 - 5),
            Y = originY,
            Vx = 16f,
            Vy = -30f,
            Size = (float)(13 + _rng.NextDouble() * 6),
            MaxAge = 2.1f,
            SwayPhase = (float)(_rng.NextDouble() * Math.PI * 2),
            Color = new SKColor(215, 200, 255)
        });
    }

    public void Update(double dtSeconds)
    {
        float dt = (float)dtSeconds;
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            if (p.Age >= p.MaxAge)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            if (p.Kind == VfxKind.Heart)
            {
                p.X += MathF.Sin(p.Age * 4.5f + p.SwayPhase) * 22f * dt;
            }
            else if (p.Kind == VfxKind.Sparkle)
            {
                p.Vx *= 0.94f;
                p.Vy *= 0.94f;
                p.Rotation += 90f * dt;
            }
            else if (p.Kind == VfxKind.SleepZ)
            {
                p.X += MathF.Sin(p.Age * 2.5f + p.SwayPhase) * 10f * dt;
            }
        }
    }

    /// <summary>
    /// Renders all active particles anchored relative to (footCenterX, footBottomY) on the SKCanvas.
    /// </summary>
    public void Draw(SKCanvas canvas, float footCenterX, float footBottomY)
    {
        foreach (var p in _particles)
        {
            float t = p.Age / p.MaxAge;
            float alpha = t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f;
            byte aByte = (byte)Math.Clamp((int)(alpha * 255), 0, 255);
            if (aByte < 4)
                continue;

            float cx = footCenterX + p.X;
            float cy = footBottomY + p.Y;

            switch (p.Kind)
            {
                case VfxKind.Heart:
                    DrawHeart(canvas, cx, cy, p.Size * (0.85f + 0.35f * t), new SKColor(p.Color.Red, p.Color.Green, p.Color.Blue, aByte));
                    break;
                case VfxKind.Sparkle:
                    DrawSparkle(canvas, cx, cy, p.Size * (1f - 0.45f * t), p.Rotation, new SKColor(p.Color.Red, p.Color.Green, p.Color.Blue, aByte));
                    break;
                case VfxKind.SleepZ:
                    DrawSleepZ(canvas, cx, cy, p.Size * (0.8f + 0.5f * t), new SKColor(p.Color.Red, p.Color.Green, p.Color.Blue, aByte));
                    break;
            }
        }
    }

    private static void DrawHeart(SKCanvas canvas, float cx, float cy, float size, SKColor color)
    {
        using var path = new SKPath();
        float s = size * 0.5f;
        path.MoveTo(cx, cy + s * 0.85f);
        path.CubicTo(cx - s * 1.45f, cy - s * 0.1f, cx - s * 0.85f, cy - s * 1.25f, cx, cy - s * 0.35f);
        path.CubicTo(cx + s * 0.85f, cy - s * 1.25f, cx + s * 1.45f, cy - s * 0.1f, cx, cy + s * 0.85f);
        path.Close();

        using var paint = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Fill };
        canvas.DrawPath(path, paint);

        using var stroke = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(255, 255, 255, (byte)(color.Alpha * 0.65f)),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f
        };
        canvas.DrawPath(path, stroke);
    }

    private static void DrawSparkle(SKCanvas canvas, float cx, float cy, float size, float rotationDeg, SKColor color)
    {
        canvas.Save();
        canvas.Translate(cx, cy);
        canvas.RotateDegrees(rotationDeg);

        using var path = new SKPath();
        float outer = size;
        float inner = size * 0.25f;
        for (int i = 0; i < 8; i++)
        {
            float r = (i % 2 == 0) ? outer : inner;
            float angle = i * MathF.PI / 4f;
            float x = MathF.Cos(angle) * r;
            float y = MathF.Sin(angle) * r;
            if (i == 0) path.MoveTo(x, y);
            else path.LineTo(x, y);
        }
        path.Close();

        using var paint = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Fill };
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }

    private static void DrawSleepZ(SKCanvas canvas, float cx, float cy, float size, SKColor color)
    {
        using var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        using var outline = new SKPaint
        {
            IsAntialias = true,
            Typeface = typeface,
            TextSize = size,
            TextAlign = SKTextAlign.Center,
            Color = new SKColor(40, 28, 70, (byte)(color.Alpha * 0.85f)),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.6f
        };
        using var fill = new SKPaint
        {
            IsAntialias = true,
            Typeface = typeface,
            TextSize = size,
            TextAlign = SKTextAlign.Center,
            Color = color,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawText("Z", cx, cy, outline);
        canvas.DrawText("Z", cx, cy, fill);
    }
}
