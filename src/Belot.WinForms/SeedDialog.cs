namespace Belot.WinForms;

internal static class SeedDialog
{
    public static int? Ask(IWin32Window owner, int current)
    {
        using var form = new Form
        {
            Text = "New game with seed",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96f, 96f),
            ClientSize = new Size(260, 100),
            Font = new Font("Segoe UI", 9f)
        };
        var label = new Label { Text = "Seed", Left = 12, Top = 18, AutoSize = true };
        var num = new NumericUpDown { Left = 60, Top = 14, Width = 180, Minimum = 0, Maximum = int.MaxValue, Value = current };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 84, Top = 58, Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 165, Top = 58, Width = 75 };
        form.Controls.AddRange(new Control[] { label, num, ok, cancel });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog(owner) == DialogResult.OK ? (int)num.Value : null;
    }
}
