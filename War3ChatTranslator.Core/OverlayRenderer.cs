using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace War3ChatTranslator;

public sealed record OverlayChatLine(string DisplayText, string ColorHex);

public static class OverlayRenderer
{
    public static Bitmap RenderBitmap(
        IReadOnlyList<OverlayChatLine> lines,
        int width,
        int height,
        OverlayDisplayMode mode,
        bool isEnglish = false)
    {
        var w = Math.Max(160, width);
        var h = Math.Max(80, height);
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);

        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        var padX = mode == OverlayDisplayMode.FrameAndText ? 12f : 4f;
        var topY = mode == OverlayDisplayMode.FrameAndText ? 10f : 4f;

        if (mode == OverlayDisplayMode.FrameAndText)
        {
            var rect = new RectangleF(1f, 1f, w - 2.5f, h - 2.5f);
            using var path = CreateRoundedRect(rect, 10f);
            using var bgBrush = new SolidBrush(Color.FromArgb(212, 12, 15, 22));
            using var borderPen = new Pen(Color.FromArgb(215, 168, 130, 52), 1.4f);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            using var headerFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
            using var headerBrush = new SolidBrush(Color.FromArgb(235, 200, 155, 60));
            var headerText = isEnglish ? "WAR3 CHAT • CLICK-THROUGH" : "WAR3 CHAT • CLICK XUYÊN QUA";
            g.DrawString(headerText, headerFont, headerBrush, padX, topY);
            topY += 20f;
        }

        using var textFont = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        using var format = new StringFormat(StringFormatFlags.LineLimit)
        {
            Trimming = StringTrimming.EllipsisCharacter
        };

        var maxTextWidth = Math.Max(40f, w - padX * 2f);
        if (lines.Count == 0)
        {
            if (mode == OverlayDisplayMode.FrameAndText)
            {
                using var hintBrush = new SolidBrush(Color.FromArgb(180, 155, 163, 176));
                var hintText = isEnglish ? "Listening for in-game chat…" : "Đang lắng nghe chat trong trận…";
                g.DrawString(hintText, textFont, hintBrush, new RectangleF(padX, topY + 2f, maxTextWidth, h - topY - 8f), format);
            }
            return bitmap;
        }

        // Đo chiều cao các dòng để hiển thị gọn trong khung, tin mới nhất nằm dưới.
        var measured = new List<(OverlayChatLine Line, float Height)>(lines.Count);
        var availableHeight = Math.Max(24f, h - topY - 8f);
        float usedHeight = 0f;

        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            var size = g.MeasureString(line.DisplayText, textFont, (int)maxTextWidth, format);
            var lineHeight = Math.Max(18f, size.Height + 3f);
            if (usedHeight + lineHeight > availableHeight && measured.Count > 0)
            {
                break;
            }
            measured.Add((line, lineHeight));
            usedHeight += lineHeight;
        }

        measured.Reverse();
        var cursorY = topY;
        using var shadowBrush = new SolidBrush(Color.FromArgb(mode == OverlayDisplayMode.TextOnly ? 235 : 190, 6, 8, 12));

        foreach (var (line, lineHeight) in measured)
        {
            var box = new RectangleF(padX, cursorY, maxTextWidth, lineHeight);
            var shadowOffsets = mode == OverlayDisplayMode.TextOnly
                ? new (float Dx, float Dy)[] { (-1f, 0f), (1f, 0f), (0f, -1f), (0f, 1f), (1f, 1.2f) }
                : new (float Dx, float Dy)[] { (1f, 1f) };

            foreach (var (dx, dy) in shadowOffsets)
            {
                var shadowBox = new RectangleF(box.X + dx, box.Y + dy, box.Width, box.Height);
                g.DrawString(line.DisplayText, textFont, shadowBrush, shadowBox, format);
            }

            using var fgBrush = new SolidBrush(ParseColor(line.ColorHex));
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
