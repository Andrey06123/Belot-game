using Belot.Core;

namespace Belot.WinForms;

internal sealed class LastTrickControl : Control
{
    private CompletedTrick? _trick;

    public LastTrickControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(18, 92, 52);
    }

    public CompletedTrick? Trick
    {
        get => _trick;
        set
        {
            _trick = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_trick == null)
        {
            TextRenderer.DrawText(g, "No tricks yet", Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // cards in play order, leader first
        float labelH = Font.Height + 2;
        float h = Math.Min(Height - labelH - 10, (Width - 30) / 4f / 0.7f);
        float w = h * 0.7f, gap = 6;
        float x = (Width - (4 * w + 3 * gap)) / 2;
        float y = (Height - h - labelH) / 2 + labelH;

        for (int i = 0; i < 4; i++)
        {
            int seat = (_trick.Leader + i) & 3;
            bool winner = seat == _trick.Winner;
            var r = new RectangleF(x + i * (w + gap), y, w, h);
            CardRenderer.DrawFace(g, r, _trick.Cards[i], highlight: winner);

            string label = winner ? $"{Seats.Name(seat)} +{_trick.Points}" : Seats.Name(seat);
            var labelRect = new Rectangle((int)(r.X - gap), (int)(y - labelH), (int)(w + 2 * gap), (int)labelH);
            TextRenderer.DrawText(g, label, Font, labelRect, winner ? Color.Gold : Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoClipping);
        }
    }
}
