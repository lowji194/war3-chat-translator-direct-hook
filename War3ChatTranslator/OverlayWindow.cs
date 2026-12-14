using System.Drawing;
using System.Runtime.InteropServices;

namespace War3ChatTranslator;

public sealed class OverlayWindow : IDisposable
{
    private const int MaxOverlayLines = 6;
    private const string WindowClassName = "War3ChatTranslatorOverlayClass";
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_TRANSPARENT = 0x00000020;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_LAYERED = 0x00080000;
    private const uint WS_EX_NOACTIVATE = 0x08000000;
    private const uint ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;

    private delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT_WIN32 { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE_WIN32 { public int cx; public int cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    private static readonly WndProc StaticWndProc = DefWindowProc;
    private static bool _classRegistered;

    private readonly List<OverlayChatLine> _lines = [];
    private nint _hwnd;
    private int _x;
    private int _y;
    private int _width = 360;
    private int _height = 180;
    private bool _visible;
    private bool _dirty = true;
    private bool _isEnglish;
    private OverlayDisplayMode _mode = OverlayDisplayMode.FrameAndText;

    public OverlayWindow(OverlayDisplayMode initialMode, bool isEnglish = false)
    {
        _mode = initialMode;
        _isEnglish = isEnglish;
        EnsureWindowCreated();
    }

    public void SetUiLanguage(bool isEnglish)
    {
        if (_isEnglish == isEnglish) return;
        _isEnglish = isEnglish;
        _dirty = true;
        if (_visible) RedrawLayeredBitmap();
    }

    public void SetDisplayMode(OverlayDisplayMode mode)
    {
        if (_mode == mode) return;
        _mode = mode;
        _dirty = true;
        if (_visible)
        {
            RedrawLayeredBitmap();
        }
    }

    public void AddMessage(OverlayChatLine line)
    {
        _lines.Add(line);
        while (_lines.Count > MaxOverlayLines)
        {
            _lines.RemoveAt(0);
        }
        _dirty = true;
        if (_visible)
        {
            RedrawLayeredBitmap();
        }
    }

    public void UpdatePlacement(int x, int y, int width, int height, bool visible)
    {
        if (_hwnd == nint.Zero) return;

        if (!visible)
        {
            Hide();
            return;
        }

        var now = DateTime.UtcNow;
        var removed = _lines.RemoveAll(l => OverlayRenderer.ComputeOpacity(l.CreatedAtUtc, now) <= 0.01f) > 0;
        if (_lines.Count == 0)
        {
            Hide();
            return;
        }

        var isFading = _lines.Any(l => OverlayRenderer.ComputeOpacity(l.CreatedAtUtc, now) < 0.999f);
        var boundsChanged = !_visible || _x != x || _y != y || _width != width || _height != height;
        _x = x;
        _y = y;
        _width = width;
        _height = height;

        if (boundsChanged || _dirty || removed || isFading)
        {
            RedrawLayeredBitmap(now);
        }

        if (!_visible)
        {
            _visible = true;
            ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
            NativeMethods.PositionTopMostOverlay(_hwnd, _x, _y, _width, _height, visible: true);
        }
        else if (boundsChanged)
        {
            NativeMethods.PositionTopMostOverlay(_hwnd, _x, _y, _width, _height, visible: true);
        }
    }

    public void Hide()
    {
        if (!_visible || _hwnd == nint.Zero) return;
        _visible = false;
        ShowWindow(_hwnd, SW_HIDE);
    }

    private void EnsureWindowCreated()
    {
        var hInstance = NativeMethods.GetModuleHandle(null);
        if (!_classRegistered)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = StaticWndProc,
                hInstance = hInstance,
                lpszClassName = WindowClassName
            };
            if (RegisterClassEx(ref wc) != 0)
            {
                _classRegistered = true;
            }
        }

        _hwnd = CreateWindowEx(
            WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
            WindowClassName,
            "War3ChatOverlay",
            WS_POPUP,
            0, 0, _width, _height,
            nint.Zero, nint.Zero, hInstance, nint.Zero);
    }

    private void RedrawLayeredBitmap(DateTime? nowUtc = null)
    {
        if (_hwnd == nint.Zero) return;
        _dirty = false;

        using var bitmap = OverlayRenderer.RenderBitmap(_lines, _width, _height, _mode, _isEnglish, nowUtc);
        var screenDc = GetDC(nint.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        var oldBitmap = SelectObject(memDc, hBitmap);

        try
        {
            var dstPt = new POINT_WIN32 { X = _x, Y = _y };
            var size = new SIZE_WIN32 { cx = bitmap.Width, cy = bitmap.Height };
            var srcPt = new POINT_WIN32 { X = 0, Y = 0 };
            var blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AC_SRC_ALPHA
            };
            UpdateLayeredWindow(_hwnd, screenDc, ref dstPt, ref size, memDc, ref srcPt, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memDc, oldBitmap);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(nint.Zero, screenDc);
        }
    }

    public void Dispose()
    {
        if (_hwnd != nint.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = nint.Zero;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DefWindowProcW")]
    private static extern nint DefWindowProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassExW")]
    private static extern ushort RegisterClassEx(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")]
    private static extern nint CreateWindowEx(
        uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int cmdShow);
    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint hdc);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint hdc);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint hdc, nint hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint hObject);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        nint hwnd, nint hdcDst, ref POINT_WIN32 pptDst, ref SIZE_WIN32 psize,
        nint hdcSrc, ref POINT_WIN32 pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
}
