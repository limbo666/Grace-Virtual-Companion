using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Companion.Platform.Win32;

public sealed record SurfaceHit(int SurfaceY, bool IsWindowEdge, int LeftBound, int RightBound);

public sealed class DesktopEnvironment
{
    public bool WindowLandingEnabled { get; set; } = true;
    public bool CrossMonitorRoamEnabled { get; set; } = true;

    public Rectangle GetVirtualBounds() => SystemInformation.VirtualScreen;

    public Rectangle GetWorkAreaForPoint(int x, int y)
    {
        var screen = Screen.FromPoint(new Point(x, y));
        return screen.WorkingArea;
    }

    public SurfaceHit FindLandingSurface(int centerX, int currentFootY, IntPtr selfHwnd)
    {
        var workArea = GetWorkAreaForPoint(centerX, currentFootY);
        int bestY = workArea.Bottom;
        bool isWindowEdge = false;

        int spanLeft = workArea.Left;
        int spanRight = workArea.Right;
        if (CrossMonitorRoamEnabled)
            ExpandHorizontalMonitorSpan(workArea, ref spanLeft, ref spanRight);

        int leftBound = spanLeft;
        int rightBound = spanRight;

        if (WindowLandingEnabled)
        {
            var windows = GetTopLevelWindowRects(selfHwnd);
            foreach (var rect in windows)
            {
                if (centerX >= rect.Left + 24 && centerX <= rect.Right - 24)
                {
                    if (rect.Top >= currentFootY - 12 && rect.Top < bestY && rect.Top > workArea.Top + 40)
                    {
                        bestY = rect.Top;
                        isWindowEdge = true;
                        leftBound = Math.Max(spanLeft, rect.Left);
                        rightBound = Math.Min(spanRight, rect.Right);
                    }
                }
            }
        }

        // Taskbar top edge also counts as a ledge if workArea.Bottom < screen.Bounds.Bottom
        var screen = Screen.FromPoint(new Point(centerX, currentFootY));
        bool isTaskbar = !isWindowEdge && workArea.Bottom < screen.Bounds.Bottom;

        return new SurfaceHit(bestY, isWindowEdge || isTaskbar, leftBound, rightBound);
    }

    private static void ExpandHorizontalMonitorSpan(Rectangle seed, ref int left, ref int right)
    {
        var all = Screen.AllScreens;
        bool changed;
        do
        {
            changed = false;
            foreach (var s in all)
            {
                var wa = s.WorkingArea;
                // Must overlap vertically with the seed monitor so vertically stacked monitors don't falsely merge
                if (wa.Bottom <= seed.Top + 40 || wa.Top >= seed.Bottom - 40)
                    continue;

                if (wa.Left <= left && wa.Right >= left - 8 && wa.Left < left)
                {
                    left = wa.Left;
                    changed = true;
                }
                if (wa.Right >= right && wa.Left <= right + 8 && wa.Right > right)
                {
                    right = wa.Right;
                    changed = true;
                }
            }
        } while (changed);
    }

    private static List<Rectangle> GetTopLevelWindowRects(IntPtr selfHwnd)
    {
        var rects = new List<Rectangle>();

        Win32Native.EnumWindows((hWnd, _) =>
        {
            if (hWnd == selfHwnd)
                return true;
            if (!Win32Native.IsWindowVisible(hWnd) || Win32Native.IsIconic(hWnd))
                return true;

            int exStyle = Win32Native.GetWindowLong(hWnd, Win32Native.GWL_EXSTYLE);
            if ((exStyle & Win32Native.WS_EX_TOOLWINDOW) != 0)
                return true;

            if (Win32Native.DwmGetWindowAttribute(hWnd, Win32Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            Rectangle r;
            if (Win32Native.DwmGetWindowAttribute(hWnd, Win32Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Win32Native.RECT dwmRect, Marshal.SizeOf<Win32Native.RECT>()) == 0)
            {
                r = Rectangle.FromLTRB(dwmRect.Left, dwmRect.Top, dwmRect.Right, dwmRect.Bottom);
            }
            else if (Win32Native.GetWindowRect(hWnd, out Win32Native.RECT winRect))
            {
                r = Rectangle.FromLTRB(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom);
            }
            else
            {
                return true;
            }

            if (r.Width >= 160 && r.Height >= 80)
                rects.Add(r);

            return true;
        }, IntPtr.Zero);

        return rects;
    }
}
