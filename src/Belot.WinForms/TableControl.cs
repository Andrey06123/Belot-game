using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Belot.Core;

namespace Belot.WinForms;

/// <summary>What the table shows. Built from the human's point of view only.</summary>
internal sealed class TableState
{
    public uint HumanHand { get; init; }
    public ContractType? SortBy { get; init; }
    public int[] HandSizes { get; init; } = new int[4];
    public uint Clickable { get; init; }
    public IReadOnlyList<(int Seat, Card Card)> Trick { get; init; } = Array.Empty<(int, Card)>();
    public int TrickWinner { get; init; } = -1;
    public int Dealer { get; init; } = -1;
    public int CurrentPlayer { get; init; } = -1;
    public string?[] Bubbles { get; init; } = new string?[4];
    public string? Message { get; init; }
    public IReadOnlyDictionary<int, double>? HintValues { get; init; }
    public int HintBest { get; init; } = -1;
}

internal sealed class TableControl : Control
{
    private static readonly string[] SeatTitles = { "You", "East", "North (partner)", "West" };
    private static readonly Suit[] DisplaySuitOrder = { Suit.Spades, Suit.Hearts, Suit.Clubs, Suit.Diamonds };

    private TableState _state = new();
    private int _hover = -1;
    private readonly Font _nameFont = new("Segoe UI", 10.5f, FontStyle.Bold);
    private readonly Font _bubbleFont = new("Segoe UI", 9.5f);
    private readonly Font _messageFont = new("Segoe UI", 13f, FontStyle.Bold);
    private readonly Font _hintFont = new("Segoe UI", 8.5f, FontStyle.Bold);

    public TableControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(18, 92, 52);
    }

    public event EventHandler<Card>? CardClicked;

    public TableState State
    {
        get => _state;
        set
        {
            _state = value;
            Invalidate();
        }
    }

    private SizeF CardSize
    {
        get
        {
            float h = Math.Clamp(Height * 0.21f, 70, 150);
            return new SizeF(h * 0.7f, h);
        }
    }

    private List<Card> SortedHand()
    {
        var ct = _state.SortBy;
        return CardSet.Cards(_state.HumanHand)
            .OrderBy(c => Array.IndexOf(DisplaySuitOrder, c.Suit))
            .ThenByDescending(c => ct == null ? (int)c.Rank : Rules.Power(c.Index, ct.Value))
            .ToList();
    }

    private List<(Card Card, RectangleF Rect)> HandLayout()
    {
        var cards = SortedHand();
        var result = new List<(Card, RectangleF)>();
        if (cards.Count == 0) return result;

        var size = CardSize;
        float maxWidth = Width * 0.62f;
        float step = cards.Count > 1 ? Math.Min(size.Width * 0.72f, (maxWidth - size.Width) / (cards.Count - 1)) : 0;
        float total = size.Width + step * (cards.Count - 1);
        float x = (Width - total) / 2;
        float y = Height - size.Height - 18;

        for (int i = 0; i < cards.Count; i++)
        {
            var r = new RectangleF(x + i * step, y, size.Width, size.Height);
            bool clickable = (_state.Clickable & cards[i].Mask) != 0;
            if (clickable && i == _hover) r.Offset(0, -16);
            else if (clickable) r.Offset(0, -6);
            result.Add((cards[i], r));
        }
        return result;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (var felt = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle, Color.FromArgb(24, 110, 62), Color.FromArgb(12, 70, 40), 90f))
            g.FillRectangle(felt, ClientRectangle);

        DrawOpponents(g);
        DrawHand(g);
        DrawTrick(g);
        DrawNames(g);

        if (!string.IsNullOrEmpty(_state.Message))
            DrawMessage(g, _state.Message);
    }

    private void DrawHand(Graphics g)
    {
        bool anyClickable = _state.Clickable != 0;
        foreach (var (card, rect) in HandLayout())
        {
            bool clickable = (_state.Clickable & card.Mask) != 0;
            bool best = card.Index == _state.HintBest;
            CardRenderer.DrawFace(g, rect, card, dim: anyClickable && !clickable, highlight: best);

            if (_state.HintValues != null && _state.HintValues.TryGetValue(card.Index, out double v))
            {
                string text = v.ToString("+0.0;-0.0;0.0");
                var size = g.MeasureString(text, _hintFont);
                var box = new RectangleF(rect.X + 2, rect.Y - size.Height - 4, size.Width + 6, size.Height + 2);
                using var bg = new SolidBrush(best ? Color.Gold : Color.FromArgb(200, 255, 255, 255));
                g.FillRectangle(bg, box);
                g.DrawString(text, _hintFont, Brushes.Black, box.X + 3, box.Y + 1);
            }
        }
    }

    /// <summary>Area of a bot's face-down cards; <paramref name="count"/> 8 gives the full size.</summary>
    private RectangleF StackRect(int seat, int count, out float step)
    {
        var size = CardSize;
        float bw = size.Width * 0.72f, bh = size.Height * 0.72f;
        int n = Math.Max(1, count);
        if (seat == Seats.North)
        {
            step = Math.Min(bw * 0.45f, Width * 0.4f / n);
            float total = bw + step * (n - 1);
            return new RectangleF((Width - total) / 2, 14, total, bh);
        }

        step = Math.Min(bw * 0.45f, Height * 0.35f / n);
        float height = bw + step * (n - 1);
        float full = bw + Math.Min(bw * 0.45f, Height * 0.35f / 8) * 7;
        float y = (Height - full) / 2 - size.Height * 0.25f;
        float x = seat == Seats.West ? 14 : Width - bh - 14;
        return new RectangleF(x, y, bh, height);
    }

    private void DrawOpponents(Graphics g)
    {
        var size = CardSize;
        float bw = size.Width * 0.72f, bh = size.Height * 0.72f;
        foreach (int seat in new[] { Seats.East, Seats.North, Seats.West })
        {
            int n = _state.HandSizes[seat];
            var r = StackRect(seat, n, out float step);
            for (int i = 0; i < n; i++)
            {
                var card = seat == Seats.North
                    ? new RectangleF(r.X + i * step, r.Y, bw, bh)
                    : new RectangleF(r.X, r.Y + i * step, bh, bw);
                CardRenderer.DrawBack(g, card);
            }
        }
    }

    private PointF TrickCenter => new(Width / 2f, Height / 2f - CardSize.Height * 0.25f);

    private RectangleF TrickRect(int seat)
    {
        var size = CardSize;
        var c = TrickCenter;
        float dx = size.Width * 0.62f, dy = size.Height * 0.42f;
        var center = seat switch
        {
            Seats.South => new PointF(c.X, c.Y + dy),
            Seats.North => new PointF(c.X, c.Y - dy),
            Seats.East => new PointF(c.X + dx * 1.3f, c.Y),
            _ => new PointF(c.X - dx * 1.3f, c.Y)
        };
        return new RectangleF(center.X - size.Width / 2, center.Y - size.Height / 2, size.Width, size.Height);
    }

    private void DrawTrick(Graphics g)
    {
        foreach (var (seat, card) in _state.Trick)
            CardRenderer.DrawFace(g, TrickRect(seat), card, highlight: seat == _state.TrickWinner);
    }

    private void DrawNames(Graphics g)
    {
        var size = CardSize;
        for (int seat = 0; seat < 4; seat++)
        {
            PointF p;
            if (seat == Seats.South)
            {
                // left of the hand, so it never covers the cards or hint values
                var hand = HandLayout();
                float left = hand.Count > 0 ? hand[0].Rect.X : Width / 2f;
                p = new PointF(left - 44, Height - 18 - size.Height / 2);
            }
            else
            {
                var stack = StackRect(seat, 8, out _);
                p = new PointF(stack.X + stack.Width / 2, stack.Bottom + 16);
            }

            string name = SeatTitles[seat];
            var ns = g.MeasureString(name, _nameFont);
            var box = new RectangleF(p.X - ns.Width / 2 - 8, p.Y - ns.Height / 2 - 2, ns.Width + 16, ns.Height + 4);
            bool active = seat == _state.CurrentPlayer;
            using (var path = CardRenderer.RoundedRect(box, 8))
            using (var bg = new SolidBrush(active ? Color.FromArgb(240, 200, 60) : Color.FromArgb(120, 0, 0, 0)))
                g.FillPath(bg, path);
            g.DrawString(name, _nameFont, active ? Brushes.Black : Brushes.White, box.X + 8, box.Y + 2);

            if (seat == _state.Dealer)
            {
                var d = new RectangleF(box.Right + 4, box.Y + box.Height / 2 - 9, 18, 18);
                g.FillEllipse(Brushes.White, d);
                using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("D", f, Brushes.Black, d, sf);
            }

            string? bubble = _state.Bubbles[seat];
            if (!string.IsNullOrEmpty(bubble))
            {
                var bs = g.MeasureString(bubble, _bubbleFont);
                var bb = new RectangleF(p.X - bs.Width / 2 - 6, box.Bottom + 4, bs.Width + 12, bs.Height + 4);
                if (seat == Seats.South) bb.Y = box.Y - bb.Height - 4;
                using (var path = CardRenderer.RoundedRect(bb, 6))
                {
                    g.FillPath(Brushes.White, path);
                    g.DrawPath(Pens.Gray, path);
                }
                g.DrawString(bubble, _bubbleFont, Brushes.Black, bb.X + 6, bb.Y + 2);
            }
        }
    }

    private void DrawMessage(Graphics g, string message)
    {
        var size = g.MeasureString(message, _messageFont, (int)(Width * 0.6f));
        var c = TrickCenter;
        var box = new RectangleF(c.X - size.Width / 2 - 16, c.Y - size.Height / 2 - 12, size.Width + 32, size.Height + 24);
        using (var path = CardRenderer.RoundedRect(box, 10))
        using (var bg = new SolidBrush(Color.FromArgb(225, 20, 20, 20)))
        {
            g.FillPath(bg, path);
        }
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(message, _messageFont, Brushes.White, box, sf);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hover = HitTest(e.Location);
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover >= 0 && (_state.Clickable & SortedHand()[hover].Mask) != 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = HitTest(e.Location);
        if (i < 0) return;
        var card = SortedHand()[i];
        if ((_state.Clickable & card.Mask) != 0)
            CardClicked?.Invoke(this, card);
    }

    private int HitTest(Point p)
    {
        var layout = HandLayout();
        for (int i = layout.Count - 1; i >= 0; i--)
            if (layout[i].Rect.Contains(p)) return i;
        return -1;
    }
}
