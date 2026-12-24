namespace VpnZapretSwitch;

internal sealed class CodexUsageView : Control
{
    internal CodexUsage? Data;
    internal bool Loading;
    internal CodexUsageView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.StaticText;
    }
    private int D(int n) => (int)Math.Round(n * DeviceDpi / 96d);
    private int Columns => Width >= D(510) ? 2 : 1;
    internal int NeededHeight => D(28 + 78 * (((Data?.Windows.Count ?? 0) + Columns - 1) / Columns));
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Astra.Backdrop(Parent));
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var bold = new Font("Segoe UI",10,FontStyle.Bold);
        using var small = new Font("Segoe UI",9);
        void Draw(string value, Font font, Color color, int x,int y,int width,bool right=false) =>
            TextRenderer.DrawText(g,value,font,new Rectangle(x,y,Math.Max(1,width),D(22)),color,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter | (right ? TextFormatFlags.Right : TextFormatFlags.Left));
        var now = DateTimeOffset.Now;
        var list = Data?.Windows ?? [];
        string status = Loading ? "Обновление…" : Data?.Error ?? (Data == null ? "Ожидает проверки" : $"Обновлено в {Data.Checked:HH:mm}");
        if (Data?.Error != null && list.Count > 0) status += $" · данные за {Data.Checked:HH:mm}";
        Draw(status,small,Data?.Error == null ? Astra.Muted : Astra.Amber,0,Height-D(25),Width);
        int columns = list.Count == 1 ? 1 : Columns;
        int cell = (Width + D(24))/columns;
        for(int i=0;i<list.Count;i++)
        {
            var w = list[i];
            int x = i%columns*cell, y = D(i/columns*78), width = cell-D(24);
            bool expired = w.Reset <= now;
            var color = expired || Data?.Error != null ? Astra.Muted : w.Remaining <= 10 ? Astra.Red : w.Remaining <= 30 ? Astra.Amber : Astra.Green;
            Draw(w.Title,bold,Astra.Text,x,y,width-D(66));
            Draw(expired ? "—" : $"{w.Remaining:0.#}%",bold,color,x,y,width,true);
            void Bar(int length,Color fill)
            {
                if(length < 2) return;
                using var brush = new SolidBrush(fill);
                using var path = Astra.Round(new RectangleF(x,y+D(29),length,D(6)),D(3));
                g.FillPath(brush,path);
            }
            Bar(width,Astra.Border);
            if(!expired) Bar((int)Math.Round(width*w.Remaining/100),color);
            string caption = "Срок не указан";
            if(w.Reset is {} reset)
            {
                var left = reset-now;
                string delta = left.TotalDays >= 1 ? $"{left.Days} д {left.Hours} ч" : left.TotalHours >= 1 ? $"{left.Hours} ч {left.Minutes} мин" : $"{Math.Max(1,Math.Ceiling(left.TotalMinutes))} мин";
                caption = expired ? "Срок прошёл · нужна проверка" : $"{reset.LocalDateTime:dd.MM HH:mm}  ·  через {delta}";
            }
            Draw(caption,small,Astra.Muted,x,y+D(41),width);
        }
    }
}
