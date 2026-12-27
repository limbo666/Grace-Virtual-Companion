using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SkiaSharp;

namespace Companion.Platform.Win32;

public readonly record struct FrameDrawInfo(
    SKBitmap Strip,
    int FrameIndex,
    int FrameWidth,
    int FrameHeight,
    bool FlipHorizontal,
    int AnchorOffsetX,
    int AnchorOffsetY,
    float Scale = 1.0f);

public sealed class LayeredPetWindow : Form
{
    private const int WM_ERASEBKGND = 0x0014;

    private IntPtr _memDc;
    private IntPtr _dibBitmap;
    private IntPtr _oldBitmap;
    private IntPtr _dibPixels;
    private int _dibWidth;
    private int _dibHeight;

    private bool _mouseDown;
    private bool _isDragging;
    private Point _mouseDownScreen;
    private Point _lastDragScreen;
    private DateTime _lastDragUtc;
    private double _velX;
    private double _velY;
    private int _topMostCounter;

    public event Action? SingleClicked;
    public event Action? DoubleClicked;
    public event Action? CtrlClicked;
    public event Action? DragStarted;
    public event Action<int, int>? DragMoved;
    public event Action<double, double>? DragEnded;
    public event Action<Point>? RightClicked;

    public LayeredPetWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = false;
        BackColor = Color.Black;
        SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Win32Native.WS_EX_LAYERED |
                          Win32Native.WS_EX_TOPMOST |
                          Win32Native.WS_EX_TOOLWINDOW |
                          Win32Native.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    // Never let WinForms paint a white/gray background behind our layered alpha DIB
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_ERASEBKGND)
        {
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    public void RenderFrame(
        FrameDrawInfo current,
        int footScreenX,
        int footScreenY,
        int fixedCanvasW,
        int fixedCanvasH,
        FrameDrawInfo? previous = null,
        float crossFadeT = 1.0f,
        VfxParticleSystem? vfx = null)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        // Always use a fixed-size DIB large enough for any animation + VFX particles
        // so Windows never reallocates, flashes white, or clips left/right during transitions/drops.
        int canvasW = Math.Max(fixedCanvasW, current.FrameWidth + 40);
        int canvasH = Math.Max(fixedCanvasH, current.FrameHeight + 40);

        EnsureDibSurface(canvasW, canvasH);

        var info = new SKImageInfo(_dibWidth, _dibHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var surface = SKSurface.Create(info, _dibPixels, _dibWidth * 4))
        {
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);

            if (previous.HasValue && crossFadeT < 0.995f)
            {
                DrawCenteredFrame(canvas, previous.Value, canvasW, canvasH, 1.0f - crossFadeT);
            }

            DrawCenteredFrame(canvas, current, canvasW, canvasH, Math.Clamp(crossFadeT, 0f, 1f));

            if (vfx is { HasActiveParticles: true })
            {
                vfx.Draw(canvas, canvasW / 2f, canvasH);
            }

            canvas.Flush();
        }

        int screenX = (int)Math.Round(footScreenX - canvasW / 2.0);
        int screenY = footScreenY - canvasH;

        IntPtr screenDc = Win32Native.GetDC(IntPtr.Zero);
        try
        {
            var dstPt = new Win32Native.POINT { x = screenX, y = screenY };
            var size = new Win32Native.SIZE { cx = canvasW, cy = canvasH };
            var srcPt = new Win32Native.POINT { x = 0, y = 0 };
            var blend = new Win32Native.BLENDFUNCTION
            {
                BlendOp = Win32Native.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = Win32Native.AC_SRC_ALPHA
            };

            Win32Native.UpdateLayeredWindow(
                Handle,
                screenDc,
                ref dstPt,
                ref size,
                _memDc,
                ref srcPt,
                0,
                ref blend,
                Win32Native.ULW_ALPHA);
        }
        finally
        {
            Win32Native.ReleaseDC(IntPtr.Zero, screenDc);
        }

        // Periodically re-assert HWND_TOPMOST so taskbar/window activations never push Grace behind them
        if (++_topMostCounter >= 30)
        {
            _topMostCounter = 0;
            Win32Native.SetWindowPos(
                Handle,
                Win32Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);
        }
    }

    private static void DrawCenteredFrame(SKCanvas canvas, FrameDrawInfo frame, int canvasW, int canvasH, float alpha)
    {
        if (alpha <= 0.01f)
            return;

        // Clamp source frame inside strip bounds to prevent edge artifacts
        int maxFrameIdx = Math.Max(0, (frame.Strip.Width / Math.Max(1, frame.FrameWidth)) - 1);
        int safeIdx = Math.Clamp(frame.FrameIndex, 0, maxFrameIdx);

        float worldCenterX = canvasW / 2f;
        float s = frame.Scale <= 0.01f ? 1.0f : frame.Scale;
        float drawW = frame.FrameWidth * s;
        float drawH = frame.FrameHeight * s;
        float x = worldCenterX + frame.AnchorOffsetX * s;
        float y = canvasH - drawH + frame.AnchorOffsetY * s;

        canvas.Save();
        if (frame.FlipHorizontal)
        {
            // Mirror symmetrically around the universal world X origin (NOT the frame box center!)
            canvas.Translate(worldCenterX, 0);
            canvas.Scale(-1, 1);
            canvas.Translate(-worldCenterX, 0);
        }

        var srcRect = new SKRect(
            safeIdx * frame.FrameWidth,
            0,
            (safeIdx + 1) * frame.FrameWidth,
            Math.Min(frame.FrameHeight, frame.Strip.Height));
        var dstRect = new SKRect(x, y, x + drawW, y + drawH);

        if (alpha < 0.995f)
        {
            byte a = (byte)Math.Clamp((int)(alpha * 255), 0, 255);
            using var paint = new SKPaint
            {
                IsAntialias = true,
                ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(255, 255, 255, a), SKBlendMode.DstIn)
            };
            canvas.DrawBitmap(frame.Strip, srcRect, dstRect, paint);
        }
        else
        {
            canvas.DrawBitmap(frame.Strip, srcRect, dstRect);
        }

        canvas.Restore();
    }

    private void EnsureDibSurface(int width, int height)
    {
        if (_memDc != IntPtr.Zero && _dibWidth == width && _dibHeight == height)
            return;

        ReleaseDibSurface();

        IntPtr screenDc = Win32Native.GetDC(IntPtr.Zero);
        try
        {
            _memDc = Win32Native.CreateCompatibleDC(screenDc);
            var bmi = new Win32Native.BITMAPINFO
            {
                bmiHeader = new Win32Native.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<Win32Native.BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0
                }
            };

            _dibBitmap = Win32Native.CreateDIBSection(_memDc, ref bmi, 0, out _dibPixels, IntPtr.Zero, 0);
            _oldBitmap = Win32Native.SelectObject(_memDc, _dibBitmap);
            _dibWidth = width;
            _dibHeight = height;
        }
        finally
        {
            Win32Native.ReleaseDC(IntPtr.Zero, screenDc);
        }

        // Periodically re-assert HWND_TOPMOST so taskbar/window activations never push Grace behind them
        if (++_topMostCounter >= 30)
        {
            _topMostCounter = 0;
            Win32Native.SetWindowPos(
                Handle,
                Win32Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);
        }
    }

    private void ReleaseDibSurface()
    {
        if (_memDc != IntPtr.Zero)
        {
            if (_oldBitmap != IntPtr.Zero)
                Win32Native.SelectObject(_memDc, _oldBitmap);
            if (_dibBitmap != IntPtr.Zero)
                Win32Native.DeleteObject(_dibBitmap);
            Win32Native.DeleteDC(_memDc);
        }
        _memDc = IntPtr.Zero;
        _dibBitmap = IntPtr.Zero;
        _oldBitmap = IntPtr.Zero;
        _dibPixels = IntPtr.Zero;
        _dibWidth = 0;
        _dibHeight = 0;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
        {
            RightClicked?.Invoke(PointToScreen(e.Location));
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            _mouseDown = true;
            _isDragging = false;
            _mouseDownScreen = PointToScreen(e.Location);
            _lastDragScreen = _mouseDownScreen;
            _lastDragUtc = DateTime.UtcNow;
            _velX = 0;
            _velY = 0;
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_mouseDown)
            return;

        var screenPt = PointToScreen(e.Location);
        if (!_isDragging)
        {
            if (Math.Abs(screenPt.X - _mouseDownScreen.X) > 5 || Math.Abs(screenPt.Y - _mouseDownScreen.Y) > 5)
            {
                _isDragging = true;
                DragStarted?.Invoke();
            }
            else
            {
                return;
            }
        }

        var now = DateTime.UtcNow;
        double dt = Math.Max(0.008, (now - _lastDragUtc).TotalSeconds);
        int dx = screenPt.X - _lastDragScreen.X;
        int dy = screenPt.Y - _lastDragScreen.Y;

        _velX = _velX * 0.5 + (dx / dt) * 0.5;
        _velY = _velY * 0.5 + (dy / dt) * 0.5;

        _lastDragScreen = screenPt;
        _lastDragUtc = now;

        DragMoved?.Invoke(dx, dy);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !_mouseDown)
            return;

        _mouseDown = false;
        Capture = false;

        if (_isDragging)
        {
            _isDragging = false;
            DragEnded?.Invoke(_velX, _velY);
        }
        else if (e.Clicks >= 2)
        {
            DoubleClicked?.Invoke();
        }
        else if (ModifierKeys.HasFlag(Keys.Control))
        {
            CtrlClicked?.Invoke();
        }
        else
        {
            SingleClicked?.Invoke();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left)
            DoubleClicked?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        ReleaseDibSurface();
        base.Dispose(disposing);
    }
}
