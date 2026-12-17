using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Belot.Core;

namespace Belot.WinForms;

internal static class CardRenderer
{
    private static readonly Color Red = Color.FromArgb(200, 30, 35);
    private static readonly Color Black = Color.FromArgb(25, 25, 25);
    private static readonly Dictionary<(string, int, FontStyle), Font> Fonts = new();

    private static Font GetFont(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var key = (family, (int)Math.Round(size * 2), style);
        if (!Fonts.TryGetValue(key, out var font))
        {
            font = new Font(family, Math.Max(4, key.Item2 / 2f), style, GraphicsUnit.Pixel);
            Fonts[key] = font;
        }
        return font;
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void DrawFace(Graphics g, RectangleF r, Card card, bool dim = false, bool highlight = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using var path = RoundedRect(r, r.Width * 0.08f);
        using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
        {
            g.TranslateTransform(2, 2);
            g.FillPath(shadow, path);
            g.TranslateTransform(-2, -2);
        }
        g.FillPath(Brushes.White, path);
        using (var border = new Pen(highlight ? Color.Gold : Color.FromArgb(120, 120, 120), highlight ? 3 : 1))
            g.DrawPath(border, path);

        var color = card.IsRed ? Red : Black;
        using var brush = new SolidBrush(color);
        string rank = card.RankName;
        string suit = card.SuitSymbol.ToString();

        bool wide = rank.Length > 1;
        var rankFont = GetFont("Segoe UI", r.Height * (wide ? 0.145f : 0.17f), FontStyle.Bold);
        var smallSuit = GetFont("Segoe UI Symbol", r.Height * 0.14f);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        void Corner()
        {
            var cr = new RectangleF(r.X + r.Width * 0.01f, r.Y + r.Height * 0.02f, r.Width * (wide ? 0.38f : 0.3f), r.Height * 0.2f);
            g.DrawString(rank, rankFont, brush, cr, center);
            var sr = new RectangleF(cr.X, cr.Bottom - r.Height * 0.04f, cr.Width, r.Height * 0.16f);
            g.DrawString(suit, smallSuit, brush, sr, center);
        }

        Corner();
        var state = g.Save();
        g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
        g.RotateTransform(180);
        g.TranslateTransform(-(r.X + r.Width / 2), -(r.Y + r.Height / 2));
        Corner();
        g.Restore(state);

        var mid = new RectangleF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.22f, r.Width * 0.6f, r.Height * 0.56f);
        if (card.Rank is Rank.Jack or Rank.Queen or Rank.King)
        {
            using (var frame = new Pen(Color.FromArgb(90, color), 1.5f))
                g.DrawRectangle(frame, mid.X, mid.Y, mid.Width, mid.Height);
            g.DrawString(rank, GetFont("Georgia", r.Height * 0.3f, FontStyle.Bold), brush,
                new RectangleF(mid.X, mid.Y, mid.Width, mid.Height * 0.65f), center);
            g.DrawString(suit, GetFont("Segoe UI Symbol", r.Height * 0.16f), brush,
                new RectangleF(mid.X, mid.Y + mid.Height * 0.55f, mid.Width, mid.Height * 0.45f), center);
        }
        else
        {
            g.DrawString(suit, GetFont("Segoe UI Symbol", r.Height * 0.36f), brush, mid, center);
        }

        if (dim)
        {
            using var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
            g.FillPath(shade, path);
        }
    }

    public static void DrawBack(Graphics g, RectangleF r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(r, Math.Min(r.Width, r.Height) * 0.08f);
        using (var fill = new LinearGradientBrush(r, Color.FromArgb(40, 60, 140), Color.FromArgb(20, 30, 90), 45f))
            g.FillPath(fill, path);

        var inner = RectangleF.Inflate(r, -Math.Min(r.Width, r.Height) * 0.1f, -Math.Min(r.Width, r.Height) * 0.1f);
        var state = g.Save();
        g.SetClip(inner);
        using (var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(70, 255, 255, 255), Color.Transparent))
            g.FillRectangle(hatch, inner);
        g.Restore(state);

        using (var pen = new Pen(Color.FromArgb(180, 255, 255, 255), 1.5f))
            g.DrawRectangle(pen, inner.X, inner.Y, inner.Width, inner.Height);
        g.DrawPath(Pens.White, path);
    }
}
