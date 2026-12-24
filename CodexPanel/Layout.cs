namespace VpnZapretSwitch;
internal sealed partial class CodexAccountsPage
{
    private void Arrange()
    {
        if (arranging) return; arranging = true;
        try
        {
            int D(int value) => (int)Math.Round(value * DeviceDpi / 96d);
            int width = Math.Max(D(220), canvas.ClientSize.Width);
            state.SetBounds(D(1), D(45), width - D(2), D(36));
            actions.SetBounds(0, D(86), width, D(46));
            actions.Height = actions.GetPreferredSize(new Size(width, 0)).Height;
            int height = Math.Max(D(30), TextRenderer.MeasureText(message.Text, message.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height + D(14));
            message.SetBounds(0, actions.Bottom + D(8), width, height);
            int y = 0;
            foreach (var row in rows)
            {
                row.Name.SetBounds(D(16), D(13), width - D(32), D(26));
                row.Detail.SetBounds(D(16), D(44), width - D(32), D(24));
                row.Meter.SetBounds(D(16), D(76), width - D(32), D(28));
                row.Meter.Height = row.Meter.NeededHeight;
                row.Buttons.SetBounds(D(16), row.Meter.Bottom + D(8), width - D(32), D(46));
                row.Buttons.Height = row.Buttons.GetPreferredSize(new Size(width - D(32), 0)).Height;
                int rowHeight = row.Buttons.Bottom + D(6);
                row.Panel.SetBounds(0, y, width, rowHeight); y += rowHeight + D(12);
            }
            empty.SetBounds(D(1), D(8), width - D(2), D(34));
            profiles.SetBounds(0, message.Bottom + D(12), width, Math.Max(D(55), y));
            canvas.MinimumSize = new Size(0, profiles.Bottom + D(16));
        }
        finally { arranging = false; }
    }
}
