using AHKFolio.Core;
using System.Runtime.InteropServices;

namespace AHKFolio.Desktop.UI;

internal sealed class CheatSheet : Control
{
    readonly Manager model;
    bool adjusting, dragging; Point dragStart; int page;
    Entry[] items = [];
    int? previewAlpha;
    int appliedAlpha = -1;
    [DllImport("user32", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);
    [DllImport("user32")] private static extern bool EnableWindow(nint window, bool enable);
    internal void PreviewAlpha(int? alpha)
    {
        previewAlpha = alpha;
        ApplyAlpha();
    }
    void ApplyAlpha()
    {
        int value = OverlayOptions.ClampAlpha(previewAlpha ?? model.Data.Overlay.Alpha);
        if (!IsHandleCreated || value == appliedAlpha) return;
        if (!SetLayeredWindowAttributes(Handle, 0, (byte)Math.Round(value * 255d / 100), 2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        appliedAlpha = value;
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        appliedAlpha = -1;
        ApplyAlpha();
    }
    public bool Adjusting => adjusting;
    [DllImport("user32")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32", EntryPoint="GetWindowLongW")] private static extern int GetLong(nint window,int index);
    [DllImport("user32", EntryPoint="SetWindowLongW")] private static extern int SetLong(nint window,int index,int value);
    public bool Displayed => IsHandleCreated && IsWindowVisible(Handle);
    void Present(bool reveal)
    {
        if(!reveal && !Displayed)return;
        // Keep WinForms' Form.Show/activation pipeline out of a passive tool window.
        uint flags=0x10 | 0x2 | 0x1 | (reveal ? 0x40u : 0x80u);
        if(!SetWindowPos(Handle,new nint(-1),0,0,0,0,flags))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    void ApplyInputMode()
    {
        var styles=GetLong(Handle,-20);
        SetLong(Handle,-20,adjusting ? styles & ~0x20 : styles | 0x20);
        EnableWindow(Handle, adjusting);
    }
    // WinForms may reposition a newly shown TopMost window more than once. Keep every
    // positioning request nonactivating, not only the first ShowWindow request.
    [StructLayout(LayoutKind.Sequential)]
    struct WindowPos
    {
        public nint Window, After; public int X, Y, Width, Height; public uint Flags;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = 3;
            return;
        }
        if (m.Msg == 0x46 && m.LParam != 0)
        {
            var p = Marshal.PtrToStructure<WindowPos>(m.LParam);
            p.Flags |= 0x10;
            Marshal.StructureToPtr(p, m.LParam, false);
        }
        base.WndProc(ref m);
        if (m.Msg == 0x02E0 && IsHandleCreated) BeginInvoke(RefreshSheet); // WM_DPICHANGED
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.Parent = 0;
            p.Style = unchecked((int)0x80000000); // WS_POPUP; first show is always via Present.
            p.ExStyle |= 0x08000000 | 0x00000080 | 0x00080000; // NOACTIVATE, TOOLWINDOW, LAYERED
            if (!adjusting)
            {
                p.ExStyle |= 0x20;
                p.Style |= 0x08000000; // WS_DISABLED: a passive overlay must never receive keyboard focus.
            }
            return p;
        }
    }
    public CheatSheet(Manager manager)
    {
        model = manager;
        Text = "键册 · 快捷键速查表";
        Font = new("Microsoft YaHei UI", 9);
        SetTopLevel(true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        BackColor = Color.FromArgb(32, 43, 37);
        DoubleBuffered = true;
    }
    int S(int v) => (int)Math.Round(v * DeviceDpi / 96d);
    Screen Display => Screen.AllScreens.FirstOrDefault(s => s.DeviceName == model.Data.Overlay.Monitor) ?? Screen.PrimaryScreen ?? Screen.AllScreens[0];
    int Rows => Math.Clamp((Screen.FromControl(this).WorkingArea.Height - S(65)) / Math.Max(1, S(30)), 1, 12);
    int Pages => Math.Max(1, (items.Length + Rows - 1) / Rows);
    public void Sync()
    {
        var prefs = model.Data.Overlay;
        if (!prefs.Visible)
        {
            Present(false);
            if (adjusting)
            {
                adjusting = false;
                if (IsHandleCreated)
                    ApplyInputMode();
            }
            return;
        }
        if (!Displayed)
        {
            var area = Display.WorkingArea;
            Location = area.Location;
            RefreshSheet();
            Location = Clamp(new(area.Left + S(prefs.X), area.Top + S(prefs.Y)), area);
            Present(true);
        }
        RefreshSheet();
    }
    Point Clamp(Point p, Rectangle area) => new(Math.Clamp(p.X, area.Left, Math.Max(area.Left, area.Right - Width)), Math.Clamp(p.Y, area.Top, Math.Max(area.Top, area.Bottom - Height)));
    public void RefreshSheet()
    {
        items = model.Available().ToArray();
        page = Math.Clamp(page, 0, Pages - 1);
        Size = new(S(334), S(46 + 30 * Math.Max(1, Math.Min(Rows, items.Length - page * Rows))));
        ApplyAlpha();
        Location = Clamp(Location, Screen.FromControl(this).WorkingArea);
        Invalidate();
    }
    public void Advance()
    {
        page = (page + 1) % Pages;
        RefreshSheet();
    }
    public void Adjust()
    {
        if (!model.Data.Overlay.Visible)
            model.Overlay(model.Data.Overlay with
            {
                Visible = true
            });
        if (adjusting)
            Remember();
        adjusting = !adjusting;
        ApplyInputMode();
        Cursor = adjusting ? Cursors.SizeAll : Cursors.Default;
        RefreshSheet();
    }
    public void Reset()
    {
        var o = model.Data.Overlay;
        model.Overlay(o with
        {
            Monitor = "",
            X = 20,
            Y = 20
        });
        var a = Display.WorkingArea;
        Location = Clamp(new(a.X + S(20), a.Y + S(20)), a);
    }
    private void Remember()
    {
        var s = Screen.FromControl(this);
        var r = s.WorkingArea;
        model.Overlay(model.Data.Overlay with
        {
            Monitor = s.DeviceName,
            X = (int)Math.Round((Left - r.Left) * 96d / DeviceDpi),
            Y = (int)Math.Round((Top - r.Top) * 96d / DeviceDpi)
        });
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        using var gold = new SolidBrush(Theme.Amber);
        g.FillRectangle(gold, 0, 0, S(4), Height);
        var fg = Color.WhiteSmoke;
        var muted = Color.FromArgb(178, 198, 182);
        void Draw(string value, int x, int y, int w, int h, Color c) => TextRenderer.DrawText(g, value, Font, new Rectangle(S(x), S(y), S(w), S(h)), c, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        Draw(adjusting ? "快捷键速查 · 调整位置" : "快捷键速查", 12, 4, 215, 30, Theme.Amber);
        Draw($"{page + 1} / {Pages}", 268, 4, 60, 30, muted);
        using var pen = new Pen(Color.FromArgb(79, 96, 84));
        g.DrawLine(pen, S(12), S(35), Width - S(12), S(35));
        int i = 0;
        foreach (var item in items.Skip(page * Rows).Take(Rows))
        {
            int y = 40 + i++ * 30;
            Draw(item.Key.ToString()!, 12, y, 155, 26, muted);
            Draw(item.Name, 171, y, 153, 26, fg);
        }
        if (i == 0)
            Draw("暂无可用快捷键", 12, 40, 280, 26, muted);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (adjusting && e.Button == MouseButtons.Left)
        {
            dragStart = e.Location;
            dragging = true;
            Capture = true;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging && adjusting)
        {
            var p = Cursor.Position;
            Location = new(p.X - dragStart.X, p.Y - dragStart.Y);
        }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragging)
        {
            dragging = false;
            Capture = false;
            Location = Clamp(Location, Screen.FromControl(this).WorkingArea);
            try
            {
                Remember();
            }
            catch (Exception ex) { model.Log("位置保存失败：" + ex.Message); }
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (adjusting)
            Advance();
        base.OnMouseWheel(e);
    }
}
