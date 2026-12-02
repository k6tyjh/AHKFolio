using System.Reflection;
namespace AHKFolio.Desktop.UI;

internal static class Theme
{
    public static readonly Color Paper = Color.FromArgb(246, 248, 245), Ink = Color.FromArgb(36, 44, 40), Muted = Color.FromArgb(91, 105, 96), Line = Color.FromArgb(218, 225, 218), Amber = Color.FromArgb(245, 196, 84), Green = Color.FromArgb(47, 108, 74);
    private static readonly Dictionary<string, Bitmap> images = [];
    public static Image Image(string name)
    {
        if (!images.TryGetValue(name, out var bmp))
        {
            var asm = typeof(Theme).Assembly;
            using var s = asm.GetManifestResourceStream(asm.GetManifestResourceNames().Single(n => n.EndsWith("." + name + ".png")))!;
            using var src = new Bitmap(s);
            images[name] = bmp = new(src, new Size(17, 17));
        }
        return bmp;
    }
    public static Button Button(string text, Action click, string? image = null, bool primary = false)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 33, MinimumSize = new(32, 32), Padding = new(6, 0, 6, 0), FlatStyle = FlatStyle.Flat, BackColor = primary ? Amber : Color.White, ForeColor = Ink, TextImageRelation = TextImageRelation.ImageBeforeText, Margin = new(3) };
        b.FlatAppearance.BorderColor = Line;
        if (image != null)
            b.Image = Image(image);
        b.Click += (_, _) => click();
        return b;
    }
    public static FlowLayoutPanel Flow(bool right = false) => new() { Dock = DockStyle.Fill, AutoSize = false, WrapContents = false, FlowDirection = right ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Margin = Padding.Empty };
    public static Label Label(string text, float size = 10, bool bold = false) => new() { Text = text, AutoSize = true, Font = new("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = Ink, Anchor = AnchorStyles.Left };
    public static void Init(Form f, string name, Size size)
    {
        f.Text = name;
        f.Font = new("Microsoft YaHei UI", 9f);
        f.BackColor = Paper;
        f.ForeColor = Ink;
        f.StartPosition = FormStartPosition.CenterParent;
        f.ClientSize = size;
        f.AutoScaleMode = AutoScaleMode.Dpi;
        f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }
}
