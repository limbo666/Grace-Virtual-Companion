using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Companion.Core.Engine;
using Companion.Core.Models;
using Companion.Platform.Win32;

namespace Companion.App;

public sealed class CompanionController : IDisposable
{
    private const double CrossFadeDurationSec = 0.0; // Pure atomic swap between pixel-locked WanGP anchors (zero flash)

    private readonly CompanionPackage _package;
    private readonly BehaviorEngine _engine;
    private readonly SpriteCache _sprites;
    private readonly DesktopEnvironment _desktop;
    private readonly LayeredPetWindow _window;
    private readonly VfxParticleSystem _vfx = new();
    private readonly System.Windows.Forms.Timer _tickTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private double _lastTickSec;
    private double _sleepZTimer;
    private double _footX;
    private double _footY;
    private double _velX;
    private double _velY;
    private bool _isDragging;
    private bool _isFalling;
    private bool _isPaused;
    private bool _onLedgeSurface;

    private AnimationDefinition? _prevAnim;
    private int _prevFrame;
    private bool _prevFlip;
    private double _crossFadeElapsed = CrossFadeDurationSec;

    public event Action<Point>? ContextMenuRequested;
    public event Action<string>? OutfitChanged;

    public CompanionPackage Package => _package;
    public int CurrentHeightPreset => _sprites.HeightPreset;
    public string CurrentOutfit => _engine.CurrentOutfit;
    public bool AutoRoamEnabled { get => _engine.AutoRoamEnabled; set => _engine.AutoRoamEnabled = value; }
    public bool CrossMonitorRoamEnabled { get => _desktop.CrossMonitorRoamEnabled; set => _desktop.CrossMonitorRoamEnabled = value; }
    public bool WindowLandingEnabled { get => _desktop.WindowLandingEnabled; set => _desktop.WindowLandingEnabled = value; }
    public bool AlwaysOnTop { get => _window.TopMost; set => _window.TopMost = value; }
    public bool IsPaused { get => _isPaused; set => _isPaused = value; }

    public CompanionController(CompanionPackage package, int initialHeightPreset = 280, string? initialOutfit = null)
    {
        _package = package;
        _engine = new BehaviorEngine(package.Manifest, initialOutfit);
        _sprites = new SpriteCache(package, initialHeightPreset);
        _desktop = new DesktopEnvironment();
        _window = new LayeredPetWindow();

        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
        _footX = workArea.Right - 180;
        _footY = workArea.Bottom;

        _engine.OutfitChanged += outfit => OutfitChanged?.Invoke(outfit);
        _engine.AnimationChanged += (prevAnim, prevFrame, prevFlip, instantCut) =>
        {
            if (instantCut)
            {
                _prevAnim = null;
                _crossFadeElapsed = CrossFadeDurationSec;
            }
            else
            {
                _prevAnim = prevAnim;
                _prevFrame = prevFrame;
                _prevFlip = prevFlip;
                _crossFadeElapsed = 0;
            }

            EmitVfxForAnimation(_engine.CurrentAnimation);
        };

        _window.SingleClicked += () =>
        {
            if (!_isDragging && !_isFalling)
            {
                _vfx.EmitHeartBurst(0, -_sprites.HeightPreset * 0.75f, 3);
                _engine.OnSingleClick();
            }
        };
        _window.DoubleClicked += () =>
        {
            if (!_isDragging && !_isFalling)
                _engine.OnDoubleClick();
        };
        _window.CtrlClicked += () =>
        {
            if (!_isDragging && !_isFalling)
            {
                _vfx.EmitHeartBurst(0, -_sprites.HeightPreset * 0.75f, 5);
                _engine.CtrlClickOutfitSwitch();
            }
        };
        _window.DragStarted += OnDragStarted;
        _window.DragMoved += OnDragMoved;
        _window.DragEnded += OnDragEnded;
        _window.RightClicked += pt => ContextMenuRequested?.Invoke(pt);

        _window.Show();
        _engine.TriggerGreeting();

        _lastTickSec = _clock.Elapsed.TotalSeconds;
        _tickTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _tickTimer.Tick += OnTick;
        _tickTimer.Start();

        RenderCurrentFrame();
    }

    public void SetHeightPreset(int heightPreset)
    {
        if (_sprites.HeightPreset == heightPreset)
            return;

        _tickTimer.Stop();
        try
        {
            _prevAnim = null;
            _crossFadeElapsed = CrossFadeDurationSec;
            _sprites.SetHeightPreset(heightPreset);
            RenderCurrentFrame();
        }
        finally
        {
            _tickTimer.Start();
        }
    }

    public void SetOutfit(string outfit) => _engine.RequestOutfitSwap(outfit);
    public void TriggerAction(string animationId) => _engine.ForceAction(animationId);
    public void PlayAuditIsolated(string animationId) => _engine.PlayAuditIsolated(animationId);
    public void PlayAuditSequence(IReadOnlyList<string> animationIds) => _engine.PlayAuditSequence(animationIds);

    private void OnDragStarted()
    {
        _isDragging = true;
        _isFalling = false;
        _velX = 0;
        _velY = 0;
        _engine.BeginDrag();
    }

    private void OnDragMoved(int dx, int dy)
    {
        _footX += dx;
        _footY += dy;
        RenderCurrentFrame();
    }

    private void OnDragEnded(double vx, double vy)
    {
        _isDragging = false;
        _velX = Math.Clamp(vx, -1400, 1400);
        _velY = Math.Clamp(vy, -1400, 1000);

        var hit = _desktop.FindLandingSurface((int)_footX, (int)_footY, _window.Handle);
        if (_footY < hit.SurfaceY - 4 || Math.Abs(_velY) > 120 || Math.Abs(_velX) > 160)
        {
            _isFalling = true;
            _engine.BeginFall();
        }
        else
        {
            _footY = hit.SurfaceY;
            _onLedgeSurface = hit.IsWindowEdge;
            _engine.LandOnSurface(hit.IsWindowEdge);
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(0.05, Math.Max(0.001, now - _lastTickSec));
        _lastTickSec = now;

        if (_isPaused)
            return;

        if (_crossFadeElapsed < CrossFadeDurationSec)
            _crossFadeElapsed = Math.Min(CrossFadeDurationSec, _crossFadeElapsed + dt);

        _vfx.Update(dt);

        if (_engine.Activity == CompanionActivity.Sleeping)
        {
            _sleepZTimer += dt;
            if (_sleepZTimer >= 0.9)
            {
                _sleepZTimer = 0;
                _vfx.EmitSleepZ(18, -_sprites.HeightPreset * 0.34f);
            }
        }
        else
        {
            _sleepZTimer = 0;
        }

        if (_isDragging)
        {
            _engine.Update(dt, onSurface: false, canLedgeSit: false);
            RenderCurrentFrame();
            return;
        }

        if (_isFalling)
        {
            AdvanceFallPhysics(dt);
            _engine.Update(dt, onSurface: false, canLedgeSit: false);
            RenderCurrentFrame();
            return;
        }

        var hit = _desktop.FindLandingSurface((int)_footX, (int)_footY, _window.Handle);
        _onLedgeSurface = hit.IsWindowEdge;

        if (_footY < hit.SurfaceY - 6)
        {
            _isFalling = true;
            _velX = _engine.Activity is CompanionActivity.Walking or CompanionActivity.Running
                ? (_engine.FacingRight ? 70 : -70)
                : 0;
            _velY = 0;
            _engine.BeginFall();
            RenderCurrentFrame();
            return;
        }

        _footY = hit.SurfaceY;

        if (_engine.Activity is CompanionActivity.Walking or CompanionActivity.Running)
        {
            double scale = _sprites.HeightPreset / 280.0;
            double speed = _engine.CurrentAnimation.MoveSpeedX * scale;
            double dir = _engine.FacingRight ? 1.0 : -1.0;
            _footX += dir * speed * dt;

            int margin = 45;
            if (_footX <= hit.LeftBound + margin && !_engine.FacingRight)
            {
                _footX = hit.LeftBound + margin;
                _engine.TurnAround();
            }
            else if (_footX >= hit.RightBound - margin && _engine.FacingRight)
            {
                _footX = hit.RightBound - margin;
                _engine.TurnAround();
            }
        }

        _engine.Update(dt, onSurface: true, canLedgeSit: _onLedgeSurface);
        RenderCurrentFrame();
    }

    private void AdvanceFallPhysics(double dt)
    {
        const double gravity = 1950.0;
        _velY += gravity * dt;

        var bounds = _desktop.GetVirtualBounds();
        _footX += _velX * dt;
        if (_footX < bounds.Left + 40)
        {
            _footX = bounds.Left + 40;
            _velX = Math.Abs(_velX) * 0.5;
        }
        else if (_footX > bounds.Right - 40)
        {
            _footX = bounds.Right - 40;
            _velX = -Math.Abs(_velX) * 0.5;
        }

        double nextFootY = _footY + _velY * dt;
        var hit = _desktop.FindLandingSurface((int)_footX, (int)_footY, _window.Handle);

        if (_velY >= 0 && nextFootY >= hit.SurfaceY)
        {
            _footY = hit.SurfaceY;
            _velX = 0;
            _velY = 0;
            _isFalling = false;
            _onLedgeSurface = hit.IsWindowEdge;
            _engine.LandOnSurface(hit.IsWindowEdge);
        }
        else
        {
            _footY = nextFootY;
        }
    }

    private void RenderCurrentFrame()
    {
        var anim = _engine.CurrentAnimation;
        var strip = _sprites.GetStrip(anim);
        if (strip is null || !anim.MetricsByHeight.TryGetValue(_sprites.HeightPreset, out var metrics))
            return;

        int safeFrame = Math.Clamp(_engine.CurrentFrame, 0, metrics.FrameCount - 1);
        int curLedgeY = ComputeLedgeOffsetY(anim, safeFrame, _sprites.HeightPreset);
        int curOffsetX = metrics.AnchorOffsetX ?? (-metrics.FrameWidth / 2);
        int curOffsetY = metrics.AnchorOffsetY ?? (anim.Anchor == AnchorMode.LedgeTop ? 0 : Math.Clamp(metrics.BaselineOffsetFromBottom, 0, 12));
        float curScale = ComputeSleepScaleCompensation(anim, safeFrame);

        var currentDraw = new FrameDrawInfo(
            strip,
            safeFrame,
            metrics.FrameWidth,
            metrics.FrameHeight,
            anim.AllowMirror && !_engine.FacingRight,
            curOffsetX,
            curOffsetY,
            curScale);

        int footScreenX = (int)Math.Round(_footX);
        int footScreenY = (int)Math.Round(_footY) + curLedgeY;

        FrameDrawInfo? prevDraw = null;
        float blendT = 1.0f;
        if (_prevAnim is not null && _crossFadeElapsed < CrossFadeDurationSec)
        {
            var prevStrip = _sprites.GetStrip(_prevAnim);
            if (prevStrip is not null && _prevAnim.MetricsByHeight.TryGetValue(_sprites.HeightPreset, out var prevMetrics))
            {
                int safePrevFrame = Math.Clamp(_prevFrame, 0, prevMetrics.FrameCount - 1);
                int prevLedgeY = ComputeLedgeOffsetY(_prevAnim, safePrevFrame, _sprites.HeightPreset);
                int prevOffsetX = prevMetrics.AnchorOffsetX ?? (-prevMetrics.FrameWidth / 2);
                int prevOffsetY = (prevMetrics.AnchorOffsetY ?? (_prevAnim.Anchor == AnchorMode.LedgeTop ? 0 : Math.Clamp(prevMetrics.BaselineOffsetFromBottom, 0, 12)))
                    + (prevLedgeY - curLedgeY);
                prevDraw = new FrameDrawInfo(
                    prevStrip,
                    safePrevFrame,
                    prevMetrics.FrameWidth,
                    prevMetrics.FrameHeight,
                    _prevFlip,
                    prevOffsetX,
                    prevOffsetY);
                blendT = (float)(_crossFadeElapsed / CrossFadeDurationSec);
            }
        }

        int fixedCanvasW = (int)Math.Round(_sprites.HeightPreset * 1.85);
        int fixedCanvasH = (int)Math.Round(_sprites.HeightPreset * 1.85);

        _window.RenderFrame(currentDraw, footScreenX, footScreenY, fixedCanvasW, fixedCanvasH, prevDraw, blendT, _vfx);
    }

    private static float ComputeSleepScaleCompensation(AnimationDefinition anim, int frameIndex)
    {
        const float sleepTargetScale = 1.25f;
        int denom = Math.Max(1, anim.FrameCount - 1);
        float t = Math.Clamp(frameIndex / (float)denom, 0f, 1f);

        return anim.Id switch
        {
            "black_state_lie_down" => 1.0f + (sleepTargetScale - 1.0f) * t,
            "black_state_sleep" => sleepTargetScale,
            "black_state_wake_up" => sleepTargetScale - (sleepTargetScale - 1.0f) * t,
            _ => 1.0f
        };
    }

    private static int ComputeLedgeOffsetY(AnimationDefinition anim, int frameIndex, int heightPreset)
    {
        double ledgeDrop = heightPreset * 0.346;
        if (anim.Anchor == AnchorMode.LedgeTop)
            return (int)Math.Round(ledgeDrop);

        int denom = Math.Max(1, anim.FrameCount - 1);
        double t = Math.Clamp(frameIndex / (double)denom, 0.0, 1.0);
        double smooth = t * t * (3.0 - 2.0 * t);

        if (anim.Id.Contains("squat_to_ledge"))
            return (int)Math.Round(ledgeDrop * smooth);
        if (anim.Id.Contains("ledge_to_stand") || anim.Id.Contains("ledge_to_freefall"))
            return (int)Math.Round(ledgeDrop * (1.0 - smooth));

        return 0;
    }

    private void EmitVfxForAnimation(AnimationDefinition anim)
    {
        float h = _sprites.HeightPreset;
        if (anim.Id.Contains("blow_kiss"))
            _vfx.EmitHeartBurst(18, -h * 0.74f, 6);
        else if (anim.Id.Contains("happy_hearts") || anim.Id.Contains("happy_claps") || anim.Id.Contains("happy_hops"))
            _vfx.EmitHeartBurst(0, -h * 0.80f, 7);
        else if (anim.Id.StartsWith("swap_"))
            _vfx.EmitSparkleBurst(0, -h * 0.50f, 16);
        else if (anim.Id.Contains("dance") || anim.Id.Contains("turn_tease_360"))
            _vfx.EmitSparkleBurst(0, -h * 0.65f, 10);
    }

    public void Dispose()
    {
        _tickTimer.Stop();
        _tickTimer.Dispose();
        _window.Dispose();
        _sprites.Dispose();
    }
}
