using Belot.AI;
using Belot.Core;

namespace Belot.WinForms;

internal sealed class MainForm : Form
{
    private const int BotDelayMs = 450;
    private const int TrickPauseMs = 1000;

    private readonly TableControl _table = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel _bidBar = new()
    {
        Dock = DockStyle.Bottom, Height = 46, Visible = false,
        BackColor = Color.FromArgb(10, 60, 34), Padding = new Padding(8, 6, 8, 6), WrapContents = false
    };
    private readonly List<(Bid Bid, Button Button)> _bidButtons = new();

    private readonly Label _lblScore = new() { AutoSize = true, Font = new Font("Segoe UI", 13f, FontStyle.Bold), Margin = new Padding(3, 6, 3, 2) };
    private readonly Label _lblContract = new() { AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
    private readonly Label _lblSeed = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly ListBox _lstBids = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly ListBox _lstDeclarations = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly LastTrickControl _lastTrick = new() { Dock = DockStyle.Fill };
    private readonly ListView _lstHistory = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    private readonly List<ToolStripMenuItem> _difficultyItems = new();

    private Difficulty _difficulty = Difficulty.Medium;
    private Game _game = new(1);
    private Deal? _deal;
    private readonly IBot?[] _bots = new IBot?[4];
    private Difficulty? _botsDifficulty;

    private CancellationTokenSource? _cts;
    private Task _loop = Task.CompletedTask;
    private TaskCompletionSource<Bid>? _bidWait;
    private TaskCompletionSource<Card>? _cardWait;
    private TaskCompletionSource<bool>? _clickWait;
    private CompletedTrick? _shownTrick;
    private string? _message;
    private readonly Button _btnHint = new() { Text = "Hint", AutoSize = true, Enabled = false };
    private readonly Label _lblHint = new() { AutoSize = true, MaximumSize = new Size(280, 0), Margin = new Padding(3, 0, 3, 4), ForeColor = Color.FromArgb(20, 90, 50) };
    private readonly MonteCarloBot _hintBot = new("Hint", MonteCarloSettings.Hard);
    private IReadOnlyDictionary<int, double>? _hintValues;
    private int _hintBest = -1;
    private bool _hintRunning;

    public MainForm()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Belot";
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(900, 620);
        StartPosition = FormStartPosition.CenterScreen;

        var tableArea = new Panel { Dock = DockStyle.Fill };
        tableArea.Controls.Add(_table);
        tableArea.Controls.Add(_bidBar);
        BuildBidBar();

        Controls.Add(tableArea);
        Controls.Add(BuildSidePanel());
        Controls.Add(BuildMenu());

        _table.CardClicked += (_, card) => _cardWait?.TrySetResult(card);
        _btnHint.Click += async (_, _) => await ShowHintAsync();
        _table.MouseClick += (_, _) => _clickWait?.TrySetResult(true);

        Shown += async (_, _) => await StartGameAsync(NewSeed());
        FormClosing += (_, _) => _cts?.Cancel();
        ResumeLayout(false);
        PerformLayout();
    }

    private static int NewSeed() => Random.Shared.Next(1, 1_000_000);

    // ---------- layout ----------

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var game = new ToolStripMenuItem("&Game");
        game.DropDownItems.Add("&New game", null, async (_, _) => await StartGameAsync(NewSeed()));
        game.DropDownItems.Add("New game with &seed...", null, async (_, _) =>
        {
            int? seed = SeedDialog.Ask(this, _game.Seed);
            if (seed != null) await StartGameAsync(seed.Value);
        });
        game.DropDownItems.Add("&Restart deal", null, async (_, _) => await RestartDealAsync());
        game.DropDownItems.Add("&Bot vs bot...", null, (_, _) => new ArenaForm().Show(this));
        game.DropDownItems.Add(new ToolStripSeparator());
        game.DropDownItems.Add("E&xit", null, (_, _) => Close());
        menu.Items.Add(game);

        var bots = new ToolStripMenuItem("&Bots");
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            var item = new ToolStripMenuItem(level.ToString()) { Checked = level == _difficulty, Tag = level };
            item.Click += (_, _) =>
            {
                _difficulty = level;
                foreach (var i in _difficultyItems) i.Checked = (Difficulty)i.Tag! == level;
            };
            _difficultyItems.Add(item);
            bots.DropDownItems.Add(item);
        }
        menu.Items.Add(bots);
        return menu;
    }

    private Control BuildSidePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Right, Width = 310, ColumnCount = 1, Padding = new Padding(8, 4, 8, 8),
            BackColor = Color.FromArgb(245, 245, 240)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(_lblScore);
        panel.Controls.Add(_lblContract);
        panel.Controls.Add(_lblSeed);
        panel.Controls.Add(_btnHint);
        panel.Controls.Add(_lblHint);
        panel.Controls.Add(Group("Bidding", _lstBids));
        panel.Controls.Add(Group("Declarations", _lstDeclarations));
        panel.Controls.Add(Group("Last trick", _lastTrick));
        panel.Controls.Add(Group("Score history", _lstHistory));

        // column widths are not scaled automatically
        _lstHistory.Columns.Add("#", LogicalToDeviceUnits(26));
        _lstHistory.Columns.Add("Contract", LogicalToDeviceUnits(84));
        _lstHistory.Columns.Add("Result", LogicalToDeviceUnits(78));
        _lstHistory.Columns.Add("Us", LogicalToDeviceUnits(32), HorizontalAlignment.Right);
        _lstHistory.Columns.Add("Them", LogicalToDeviceUnits(42), HorizontalAlignment.Right);
        return panel;
    }

    private static GroupBox Group(string title, Control content)
    {
        var box = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 6) };
        box.Controls.Add(content);
        return box;
    }

    private void BuildBidBar()
    {
        var bids = new List<(Bid, string)>
        {
            (Bid.Of(ContractType.Clubs), "♣ Clubs"),
            (Bid.Of(ContractType.Diamonds), "♦ Diamonds"),
            (Bid.Of(ContractType.Hearts), "♥ Hearts"),
            (Bid.Of(ContractType.Spades), "♠ Spades"),
            (Bid.Of(ContractType.NoTrumps), "No trumps"),
            (Bid.Of(ContractType.AllTrumps), "All trumps"),
            (Bid.Double, "Double"),
            (Bid.Redouble, "Redouble"),
            (Bid.Pass, "Pass")
        };
        foreach (var (bid, text) in bids)
        {
            var b = new Button { Text = text, AutoSize = true, Height = 32, BackColor = Color.WhiteSmoke, Margin = new Padding(3, 0, 3, 0) };
            if (bid.Kind == BidKind.Contract && bid.Contract is ContractType.Diamonds or ContractType.Hearts)
                b.ForeColor = Color.FromArgb(190, 20, 30);
            b.Click += (_, _) => _bidWait?.TrySetResult(bid);
            _bidButtons.Add((bid, b));
            _bidBar.Controls.Add(b);
        }
    }

    // ---------- game loop ----------

    private async Task StartGameAsync(int seed, int? firstDealSeed = null, Game? continueGame = null)
    {
        await StopLoopAsync();
        if (continueGame == null)
        {
            _game = new Game(seed);
            _lstHistory.Items.Clear();
        }
        _cts = new CancellationTokenSource();
        _loop = RunAsync(firstDealSeed, _cts.Token);
    }

    private async Task RestartDealAsync()
    {
        if (_deal == null || _deal.Phase is DealPhase.Finished or DealPhase.AllPassed) return;
        await StartGameAsync(_game.Seed, _deal.Seed, _game);
    }

    private async Task StopLoopAsync()
    {
        if (_cts == null) return;
        _cts.Cancel();
        try { await _loop; }
        catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _bidBar.Visible = false;
    }

    private void EnsureBots()
    {
        if (_botsDifficulty == _difficulty) return;
        for (int seat = 1; seat < 4; seat++) _bots[seat] = BotFactory.Create(_difficulty);
        _botsDifficulty = _difficulty;
    }

    private async Task RunAsync(int? firstDealSeed, CancellationToken token)
    {
        try
        {
            int? seed = firstDealSeed;
            while (!_game.IsOver)
            {
                EnsureBots();
                var deal = _game.StartDeal(seed);
                seed = null;
                _deal = deal;
                _shownTrick = null;
                _message = null;
                for (int s = 1; s < 4; s++) _bots[s]!.Reset(unchecked(deal.Seed * 31 + s));
                _hintBot.Reset(deal.Seed);
                UpdateView();

                await BiddingAsync(deal, token);
                if (deal.Phase == DealPhase.AllPassed)
                {
                    _message = "Everybody passed.\nNext dealer deals again.";
                    UpdateView();
                    await Task.Delay(1600, token);
                    _game.SkipDeal();
                    continue;
                }

                await PlayAsync(deal, token);

                var result = _game.FinishDeal(deal);
                AddHistoryRow(result);
                _message = Summary(result);
                UpdateView();
                await WaitForClickAsync(token);
            }

            bool won = _game.Winner == 0;
            _message = $"{(won ? "You win" : "They win")}  {_game.Scores[0]} : {_game.Scores[1]}\nGame > New game to play again";
            UpdateView();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task BiddingAsync(Deal deal, CancellationToken token)
    {
        while (deal.Phase == DealPhase.Bidding)
        {
            int p = deal.CurrentPlayer;
            Bid bid;
            if (p == Seats.South)
            {
                bid = await HumanBidAsync(deal, token);
            }
            else
            {
                var view = deal.ViewFor(p);
                var bot = _bots[p]!;
                var delay = Task.Delay(BotDelayMs, token);
                bid = await Task.Run(() => bot.ChooseBid(view, token), token);
                await delay;
            }
            deal.MakeBid(bid);
            UpdateView();
        }
    }

    private async Task PlayAsync(Deal deal, CancellationToken token)
    {
        while (deal.Phase == DealPhase.Playing)
        {
            int p = deal.CurrentPlayer;
            Card card;
            if (p == Seats.South)
            {
                card = await HumanCardAsync(token);
            }
            else
            {
                var view = deal.ViewFor(p);
                var bot = _bots[p]!;
                var delay = Task.Delay(BotDelayMs, token);
                card = await Task.Run(() => bot.ChooseCard(view, token), token);
                await delay;
            }

            bool trickDone = deal.PlayCard(card);
            if (trickDone)
            {
                _shownTrick = deal.Tricks[^1];
                UpdateView();
                await Task.Delay(TrickPauseMs, token);
                _shownTrick = null;
            }
            UpdateView();
        }
    }

    private async Task<Bid> HumanBidAsync(Deal deal, CancellationToken token)
    {
        var legal = deal.Bidding.LegalBids();
        foreach (var (bid, button) in _bidButtons)
        {
            button.Enabled = legal.Contains(bid);
            button.Visible = bid.Kind is BidKind.Pass or BidKind.Contract || legal.Contains(bid);
        }
        _bidBar.Visible = true;
        _bidWait = new TaskCompletionSource<Bid>();
        BeginHumanTurn();
        UpdateView();
        try
        {
            using var reg = token.Register(() => _bidWait.TrySetCanceled());
            return await _bidWait.Task;
        }
        finally
        {
            _bidWait = null;
            _bidBar.Visible = false;
            EndHumanTurn();
        }
    }

    private async Task<Card> HumanCardAsync(CancellationToken token)
    {
        _cardWait = new TaskCompletionSource<Card>();
        BeginHumanTurn();
        UpdateView();
        try
        {
            using var reg = token.Register(() => _cardWait.TrySetCanceled());
            return await _cardWait.Task;
        }
        finally
        {
            _cardWait = null;
            EndHumanTurn();
        }
    }

    private async Task WaitForClickAsync(CancellationToken token)
    {
        _clickWait = new TaskCompletionSource<bool>();
        try
        {
            using var reg = token.Register(() => _clickWait.TrySetCanceled());
            await _clickWait.Task;
        }
        finally
        {
            _clickWait = null;
        }
    }

    // ---------- hint ----------

    private void BeginHumanTurn()
    {
        ClearHint();
        _btnHint.Enabled = !_hintRunning;
    }

    private void EndHumanTurn()
    {
        _btnHint.Enabled = false;
        ClearHint();
    }

    private void ClearHint()
    {
        _hintValues = null;
        _hintBest = -1;
        _lblHint.Text = "";
    }

    /// <summary>Runs the Hard bot for the human's seat (with only the human's information).</summary>
    private async Task ShowHintAsync()
    {
        var deal = _deal;
        if (deal == null || _hintRunning || (_bidWait == null && _cardWait == null)) return;

        _hintRunning = true;
        _btnHint.Enabled = false;
        _lblHint.Text = "Thinking...";
        var view = deal.ViewFor(Seats.South);
        var token = _cts?.Token ?? CancellationToken.None;
        var cardWait = _cardWait;
        var bidWait = _bidWait;
        try
        {
            if (cardWait != null)
            {
                var a = await Task.Run(() => _hintBot.Analyze(view, token));
                if (cardWait != _cardWait) return;
                _hintValues = a.Values.ToDictionary(kv => kv.Key.Index, kv => kv.Value);
                _hintBest = a.Best.Index;
                _lblHint.Text = $"Play {a.Best}  ({a.Samples} deals)";
            }
            else
            {
                var b = await Task.Run(() => _hintBot.AnalyzeBid(view, token));
                if (bidWait != _bidWait) return;
                var ordered = b.Values.OrderByDescending(v => v.Value).ToList();
                var options = ordered.Take(4).Select(v => $"{v.Bid} {v.Value:+0.0;-0.0;0.0}");
                string note = ordered.Count > 0 && ordered[0].Bid != b.Best ? $"\n{ordered[0].Bid} is a bit higher but too risky" : "";
                _lblHint.Text = $"Bid {b.Best}   (expected game points)\n" + string.Join("   ", options) + note;
            }
            UpdateView();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _hintRunning = false;
            _btnHint.Enabled = _cardWait != null || _bidWait != null;
        }
    }

    // ---------- view ----------

    private void UpdateView()
    {
        var deal = _deal;
        string hanging = _game.Hanging > 0 ? $"   (hanging {_game.Hanging})" : "";
        _lblScore.Text = $"Us {_game.Scores[0]} : {_game.Scores[1]} Them{hanging}";
        if (deal == null) return;

        _lblContract.Text = deal.Contract != null ? "Contract: " + deal.Contract
            : deal.Phase == DealPhase.Bidding ? "Bidding..." : "No contract";
        _lblSeed.Text = $"Game seed {_game.Seed}, deal seed {deal.Seed}, deal {_game.DealNumber + 1}";

        if (_lstBids.Items.Count != deal.Bidding.History.Count)
        {
            _lstBids.Items.Clear();
            foreach (var r in deal.Bidding.History) _lstBids.Items.Add($"{Seats.Name(r.Player)}: {r.Bid}");
            if (_lstBids.Items.Count > 0) _lstBids.TopIndex = _lstBids.Items.Count - 1;
        }

        int declCount = deal.Declarations.Count + deal.Belots.Count;
        if (_lstDeclarations.Items.Count != declCount)
        {
            _lstDeclarations.Items.Clear();
            foreach (var d in deal.Declarations.Concat(deal.Belots))
                _lstDeclarations.Items.Add($"{Seats.Name(d.Player)}: {d.Name} ({d.Points})  {CardSet.ToString(d.Cards)}");
        }

        _lastTrick.Trick = deal.Tricks.Count > 0 ? deal.Tricks[^1] : null;
        _table.State = BuildTableState(deal);
    }

    private TableState BuildTableState(Deal deal)
    {
        var trick = new List<(int, Card)>();
        int winner = -1;
        if (_shownTrick != null)
        {
            for (int i = 0; i < 4; i++)
                trick.Add(((_shownTrick.Leader + i) & 3, _shownTrick.Cards[i]));
            winner = _shownTrick.Winner;
        }
        else if (deal.Phase == DealPhase.Playing)
        {
            foreach (var p in deal.Plays.Where(p => p.TrickIndex == deal.Tricks.Count))
                trick.Add((p.Player, p.Card));
        }

        var bubbles = new string?[4];
        if (deal.Phase == DealPhase.Bidding)
        {
            foreach (var r in deal.Bidding.History) bubbles[r.Player] = r.Bid.ToString();
        }
        else if (deal.Phase == DealPhase.Playing || _shownTrick != null)
        {
            int trickIndex = _shownTrick != null ? deal.Tricks.Count - 1 : deal.Tricks.Count;
            for (int seat = 0; seat < 4; seat++)
            {
                var parts = new List<string>();
                if (trickIndex == 0)
                    parts.AddRange(deal.Declarations.Where(d => d.Player == seat).Select(d => d.Name));
                if (deal.Plays.Any(p => p.Player == seat && p.TrickIndex == trickIndex && p.Belot))
                    parts.Add("Belot");
                if (parts.Count > 0) bubbles[seat] = string.Join(", ", parts);
            }
        }

        bool active = deal.Phase is DealPhase.Bidding or DealPhase.Playing && _shownTrick == null;
        return new TableState
        {
            HumanHand = deal.Hand(Seats.South),
            SortBy = deal.Contract?.Type,
            HandSizes = Enumerable.Range(0, 4).Select(s => CardSet.Count(deal.Hand(s))).ToArray(),
            Clickable = _cardWait != null ? deal.LegalCards() : 0,
            Trick = trick,
            TrickWinner = winner,
            Dealer = deal.Dealer,
            CurrentPlayer = active ? deal.CurrentPlayer : -1,
            Bubbles = bubbles,
            Message = _message,
            HintValues = _hintValues,
            HintBest = _hintBest
        };
    }

    private void AddHistoryRow(DealResult r)
    {
        var c = r.Contract;
        string contract = $"{Contract.Name(c.Type)} {Seats.Name(c.Bidder)[0]}" + (c.Multiplier > 1 ? $" x{c.Multiplier}" : "");
        var item = new ListViewItem(new[]
        {
            r.Number.ToString(), contract, r.Score.Outcome,
            r.Score.GamePoints[0].ToString(), r.Score.GamePoints[1].ToString()
        });
        _lstHistory.Items.Add(item);
        item.EnsureVisible();
    }

    private static string Summary(DealResult r)
    {
        var s = r.Score;
        string hang = s.HangingOut > 0 ? $"\n{s.HangingOut} points hang" : "";
        return $"{r.Contract}\n{s.Outcome}\nUs {s.Raw[0]} \u2192 {s.GamePoints[0]}     Them {s.Raw[1]} \u2192 {s.GamePoints[1]}{hang}\n\nClick to continue";
    }
}
