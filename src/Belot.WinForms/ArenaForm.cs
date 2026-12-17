using Belot.AI;

namespace Belot.WinForms;

/// <summary>Plays many bot-only games to compare two difficulty levels.</summary>
internal sealed class ArenaForm : Form
{
    private readonly ComboBox _teamA = LevelBox(Difficulty.Hard);
    private readonly ComboBox _teamB = LevelBox(Difficulty.Medium);
    private readonly NumericUpDown _games = new() { Minimum = 2, Maximum = 100_000, Increment = 100, Value = 1000, Width = 90 };
    private readonly NumericUpDown _seed = new() { Minimum = 0, Maximum = int.MaxValue, Value = 1, Width = 90 };
    private readonly Button _start = new() { Text = "Start", Width = 90 };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 22 };
    private readonly Label _result = new() { AutoSize = true, Font = new Font("Segoe UI", 10f) };
    private CancellationTokenSource? _cts;

    public ArenaForm()
    {
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Bot vs bot";
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(460, 320);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12), AutoSize = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(grid, "Team A (South/North)", _teamA);
        AddRow(grid, "Team B (East/West)", _teamB);
        AddRow(grid, "Games", _games);
        AddRow(grid, "Seed", _seed);
        AddRow(grid, "", _start);
        grid.Controls.Add(_progress);
        grid.SetColumnSpan(_progress, 2);
        grid.Controls.Add(_result);
        grid.SetColumnSpan(_result, 2);
        Controls.Add(grid);

        _result.Text = "Teams swap seats every other game with the same cards.\nBots use a fixed number of samples here, no time limit.";
        _start.Click += async (_, _) => await StartStopAsync();
        FormClosing += (_, _) => _cts?.Cancel();
    }

    private static ComboBox LevelBox(Difficulty selected)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        foreach (var d in Enum.GetValues<Difficulty>()) box.Items.Add(d);
        box.SelectedItem = selected;
        return box;
    }

    private static void AddRow(TableLayoutPanel grid, string label, Control control)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
        grid.Controls.Add(control);
    }

    private async Task StartStopAsync()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            return;
        }

        var a = (Difficulty)_teamA.SelectedItem!;
        var b = (Difficulty)_teamB.SelectedItem!;
        int games = (int)_games.Value;
        int seed = (int)_seed.Value;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _start.Text = "Stop";
        _progress.Maximum = games;
        _progress.Value = 0;
        var started = DateTime.Now;

        var progress = new Progress<ArenaResult>(r =>
        {
            _progress.Value = Math.Min(r.Games, _progress.Maximum);
            _result.Text = Describe(a, b, r, DateTime.Now - started);
        });

        try
        {
            var result = await Task.Run(() => Arena.Run(games, () => BotFactory.CreateForArena(a),
                () => BotFactory.CreateForArena(b), seed, progress, token), token);
            _result.Text = Describe(a, b, result, DateTime.Now - started) + (token.IsCancellationRequested ? "\nStopped." : "\nDone.");
        }
        catch (OperationCanceledException)
        {
            _result.Text += "\nStopped.";
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            _start.Text = "Start";
        }
    }

    private static string Describe(Difficulty a, Difficulty b, ArenaResult r, TimeSpan elapsed)
    {
        double rateB = r.Games == 0 ? 0 : (double)r.WinsB / r.Games;
        return $"{r.Games} games in {elapsed:mm\\:ss}\n" +
               $"{a} (A): {r.WinsA} wins ({r.WinRateA:P1}), {r.PointsA} points\n" +
               $"{b} (B): {r.WinsB} wins ({rateB:P1}), {r.PointsB} points";
    }
}
