using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace War3ChatTranslator;

public sealed record OverlayChatLine(string DisplayText, string ColorHex, DateTime CreatedAtUtc)
{
    public OverlayChatLine(string displayText, string colorHex)
        : this(displayText, colorHex, DateTime.UtcNow)
    {
    }
}

public static class OverlayRenderer
{
    public const double HoldVisibleSeconds = 15.0;
    public const double FadeDurationSeconds = 2.5;
    public const double TotalLifetimeSeconds = HoldVisibleSeconds + FadeDurationSeconds;

    public static float ComputeOpacity(DateTime createdAtUtc, DateTime nowUtc)
    {
        var age = (nowUtc - createdAtUtc).TotalSeconds;
        if (age <= HoldVisibleSeconds) return 1f;
        if (age >= TotalLifetimeSeconds) return 0f;
        return (float)(1.0 - (age - HoldVisibleSeconds) / FadeDurationSeconds);
    }

    public static Bitmap RenderBitmap(
        IReadOnlyList<OverlayChatLine> lines,
        int width,
        int height,
        OverlayDisplayMode mode,
        bool isEnglish = false,
        DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var w = Math.Max(160, width);
        var h = Math.Max(80, height);
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);

        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        var visibleEntries = new List<(OverlayChatLine Line, float Opacity)>(lines.Count);
        float maxOpacity = 0f;
        foreach (var line in lines)
        {
            var opacity = ComputeOpacity(line.CreatedAtUtc, now);
            if (opacity > 0.01f)
            {
                visibleEntries.Add((line, opacity));
                if (opacity > maxOpacity) maxOpacity = opacity;
            }
        }

        if (visibleEntries.Count == 0)
        {
            return bitmap;
        }

        var padX = mode == OverlayDisplayMode.FrameAndText ? 14f : 4f;
        var topY = mode == OverlayDisplayMode.FrameAndText ? 10f : 4f;

        if (mode == OverlayDisplayMode.FrameAndText)
        {
            var rect = new RectangleF(1f, 1f, w - 2.5f, h - 2.5f);
            using var path = CreateRoundedRect(rect, 10f);
            using var bgBrush = new SolidBrush(Color.FromArgb((int)(214 * maxOpacity), 12, 15, 22));
            using var borderPen = new Pen(Color.FromArgb((int)(215 * maxOpacity), 168, 130, 52), 1.5f);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            using var headerFont = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            using var headerBrush = new SolidBrush(Color.FromArgb((int)(235 * maxOpacity), 200, 155, 60));
            var headerText = isEnglish ? "WAR3 CHAT • CLICK-THROUGH" : "WAR3 CHAT • CLICK XUYÊN QUA";
            g.DrawString(headerText, headerFont, headerBrush, padX, topY);
            topY += 24f;
        }

        using var textFont = new Font("Segoe UI", 14.5f, FontStyle.Bold, GraphicsUnit.Point);
        using var format = new StringFormat(StringFormatFlags.LineLimit)
        {
            Trimming = StringTrimming.EllipsisCharacter
        };

        var maxTextWidth = Math.Max(40f, w - padX * 2f);
        var measured = new List<(OverlayChatLine Line, float Opacity, float Height)>(visibleEntries.Count);
        var availableHeight = Math.Max(28f, h - topY - 8f);
        float usedHeight = 0f;

        for (var i = visibleEntries.Count - 1; i >= 0; i--)
        {
            var (line, opacity) = visibleEntries[i];
            var size = g.MeasureString(line.DisplayText, textFont, (int)maxTextWidth, format);
            var lineHeight = Math.Max(24f, size.Height + 4f);
            if (usedHeight + lineHeight > availableHeight && measured.Count > 0)
            {
                break;
            }
            measured.Add((line, opacity, lineHeight));
            usedHeight += lineHeight;
        }

        measured.Reverse();
        var cursorY = topY;

        foreach (var (line, opacity, lineHeight) in measured)
        {
            var box = new RectangleF(padX, cursorY, maxTextWidth, lineHeight);
            var shadowAlpha = (int)((mode == OverlayDisplayMode.TextOnly ? 242 : 200) * opacity);
            using var shadowBrush = new SolidBrush(Color.FromArgb(shadowAlpha, 4, 6, 10));

            var shadowOffsets = mode == OverlayDisplayMode.TextOnly
                ? new (float Dx, float Dy)[] { (-1.5f, 0f), (1.5f, 0f), (0f, -1.5f), (0f, 1.5f), (1.5f, 1.8f) }
                : new (float Dx, float Dy)[] { (1.2f, 1.2f) };

            foreach (var (dx, dy) in shadowOffsets)
            {
                var shadowBox = new RectangleF(box.X + dx, box.Y + dy, box.Width, box.Height);
                g.DrawString(line.DisplayText, textFont, shadowBrush, shadowBox, format);
            }

            var fgColor = ParseColor(line.ColorHex);
            using var fgBrush = new SolidBrush(Color.FromArgb((int)(255 * opacity), fgColor.R, fgColor.G, fgColor.B));
            g.DrawString(line.DisplayText, textFont, fgBrush, box, format);
            cursorY += lineHeight;
        }

        return bitmap;
    }

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color ParseColor(string? hex)
    {
        try
        {
            var clean = (hex ?? "").Trim().TrimStart('#');
            if (clean.Length == 6)
            {
                return Color.FromArgb(
                    255,
                    Convert.ToByte(clean[..2], 16),
                    Convert.ToByte(clean.Substring(2, 2), 16),
                    Convert.ToByte(clean.Substring(4, 2), 16));
            }
        }
        catch
        {
        }
        return Color.FromArgb(255, 240, 230, 210);
    }
}
