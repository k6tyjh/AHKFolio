using System.Text;
using AHKFolio.Core;
using AHKFolio.Desktop.Storage;
using Microsoft.Win32;

namespace AHKFolio.Desktop.UI;

internal sealed class MainWindow : Form
{
    readonly Manager model; readonly CheatSheet sheet; readonly NotifyIcon tray = new(); readonly ToolTip tips = new();
    readonly DataGridView grid = new(); readonly TextBox query = new() { PlaceholderText = "搜索名称、文件或快捷键", Width = 226 };
    readonly FlowLayoutPanel filters = Theme.Flow(); int filterIndex; readonly Label status = Theme.Label("", 9); readonly Label empty = Theme.Label("", 11);
    readonly Button overlayButton; readonly ListBox logs = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Visible = false, IntegralHeight = false }; readonly TableLayoutPanel body = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new(24, 12, 24, 10) };
    readonly ContextMenuStrip menu = new(), trayMenu = new(), options = new(); bool quitting; int scroll;
    internal CheatSheet OverlayWindow => sheet;
    public MainWindow(Manager manager)
    {
        model = manager;
        sheet = new(model);
        Theme.Init(this, "键册 · AHK 脚本管理器", new(1010, 620));
        MinimumSize = new(760, 460);
        StartPosition = FormStartPosition.CenterScreen;
        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        frame.ColumnStyles.Add(new(SizeType.Percent, 100));
        foreach (var style in new[] { new RowStyle(SizeType.Absolute, 56), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 30) })
            frame.RowStyles.Add(style);
        Controls.Add(frame);
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new(22, 8, 22, 5), Margin = Padding.Empty, ColumnCount = 2 };
        top.ColumnStyles.Add(new(SizeType.Percent, 100));
        top.ColumnStyles.Add(new(SizeType.AutoSize));
        var brand = Theme.Flow();
        brand.Controls.Add(new PictureBox { Image = Icon!.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new(31, 31) });
        brand.Controls.Add(Theme.Label("键册   AHKFolio", 13, true));
        top.Controls.Add(brand, 0, 0);
        var topActions = Theme.Flow(true);
        topActions.AutoSize = true;
        var settings = Theme.Button("设置", () => Settings(), "Settings2");
        topActions.Controls.Add(settings);
        overlayButton = Theme.Button("快捷键速查", () => OverlayMenu(), "PanelsTopLeft");
        topActions.Controls.Add(overlayButton);
        top.Controls.Add(topActions, 1, 0);
        frame.Controls.Add(top, 0, 0);
        body.ColumnStyles.Add(new(SizeType.Percent, 100));
        foreach (var style in new[] { new RowStyle(SizeType.Absolute, 53), new RowStyle(SizeType.Absolute, 42), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 38), new RowStyle(SizeType.Absolute, 0) })
            body.RowStyles.Add(style);
        frame.Controls.Add(body, 0, 1);
        var heading = Band(Theme.Label("脚本管理", 18, true), out var commands);
        commands.Controls.Add(Theme.Button("新建脚本", () => Guard(NewScript), "Plus", true));
        commands.Controls.Add(Theme.Button("导入", () => Guard(Import), "Import"));
        body.Controls.Add(heading, 0, 0);
        foreach (var (name, i) in new[] { "全部脚本", "已启用", "已停用", "注册失败" }.Select((name, i) => (name, i)))
        {
            var tab = Theme.Button(name, () => { filterIndex = i; RefreshList(); });
            tab.Tag = name;
            tab.AccessibleRole = AccessibleRole.PageTab;
            filters.Controls.Add(tab);
        }
        var tools = Band(filters, out var search);
        search.Controls.Add(query);
        body.Controls.Add(tools, 0, 1);
        ConfigureGrid();
        var area = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        area.Controls.Add(grid);
        empty.AutoSize = false;
        empty.Dock = DockStyle.Fill;
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.ForeColor = Theme.Muted;
        empty.BackColor = Color.White;
        var emptyPanel = new Panel { Dock = DockStyle.Fill, Padding = new(0, 35, 0, 0), BackColor = Color.White };
        emptyPanel.Controls.Add(empty);
        area.Controls.Add(emptyPanel);
        emptyPanel.BringToFront();
        body.Controls.Add(area, 0, 2);
        var logBar = Theme.Flow();
        logBar.Controls.Add(Theme.Button("操作记录", () => { logs.Visible = !logs.Visible; body.RowStyles[4].Height = logs.Visible ? 92 : 0; }, "ListTree"));
        body.Controls.Add(logBar, 0, 3);
        body.Controls.Add(logs, 0, 4);
        status.AutoSize = false;
        status.Dock = DockStyle.Fill;
        status.Padding = new(22, 2, 0, 0);
        status.BackColor = Color.White;
        status.AutoEllipsis = true;
        frame.Controls.Add(status, 0, 2);
        query.TextChanged += (_, _) => RefreshList();
        Activated += (_, _) => RefreshAll();
        model.Changed += RefreshAll;
        tray.Icon = Icon;
        tray.Text = "键册 · AHK 脚本管理器";
        tray.ContextMenuStrip = trayMenu;
        tray.DoubleClick += (_, _) => RestoreWindow();
        trayMenu.Opening += (_, _) => { trayMenu.Items.Clear(); Add(trayMenu, "打开管理页", RestoreWindow); OverlayItems(trayMenu); trayMenu.Items.Add(new ToolStripSeparator()); Add(trayMenu, "退出键册", () => { quitting = true; Close(); }); };
        tray.Visible = true;
        Shown += (_, _) => RefreshAll();
        SystemEvents.DisplaySettingsChanged += DisplaysChanged;
        FormClosing += ClosingWindow;
        tips.SetToolTip(overlayButton, "显示、隐藏或调整透明速查表");
    }
    static TableLayoutPanel Band(Control left, out FlowLayoutPanel right)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        t.ColumnStyles.Add(new(SizeType.Percent, 100));
        t.ColumnStyles.Add(new(SizeType.AutoSize));
        t.Controls.Add(left, 0, 0);
        right = Theme.Flow(true);
        right.AutoSize = true;
        t.Controls.Add(right, 1, 0);
        return t;
    }
    void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Theme.Line;
        grid.AutoGenerateColumns = false;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(235, 241, 235);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        grid.ColumnHeadersHeight = 32;
        grid.RowTemplate.Height = 54;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 244, 211);
        grid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
        grid.DefaultCellStyle.Padding = new Padding(7, 0, 3, 0);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        foreach (var (title, weight) in new[] { ("脚本名称", 33), ("触发快捷键", 24), ("热键状态", 23), ("运行", 8), ("更多", 8) })
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.CellClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0) Guard(() => Cell(e.RowIndex, e.ColumnIndex)); };
        grid.CellMouseDown += (_, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0) { grid.CurrentCell = grid.Rows[e.RowIndex].Cells[0]; RowMenu((Entry)grid.Rows[e.RowIndex].Tag!, Cursor.Position); } };
        grid.KeyDown += (_, e) => { if (grid.CurrentCell is { } c && (e.KeyCode == System.Windows.Forms.Keys.Apps || e.KeyCode == System.Windows.Forms.Keys.Enter)) { e.Handled = true; e.SuppressKeyPress = true; Guard(() => Cell(c.RowIndex, e.KeyCode == System.Windows.Forms.Keys.Apps || c.ColumnIndex == 0 ? 4 : c.ColumnIndex)); } };
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Muted;
        grid.CellPainting += PaintAction;
        grid.CellMouseEnter += (_, e) => grid.Cursor = e.RowIndex >= 0 && e.ColumnIndex >= 1 ? Cursors.Hand : Cursors.Default;
    }
    void PaintAction(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 2)
            return;
        var g = e.Graphics!;
        var r = e.CellBounds;
        int S(int n) => LogicalToDeviceUnits(n);
        if (e.ColumnIndex == 2)
        {
            if (grid.Rows[e.RowIndex].Tag is not Entry s || model.Keys.Error(s.Id) != null)
                return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            bool on = model.Keys.Active(s.Id) != null;
            int x = r.X + S(9), h = S(15), w = S(29), y = r.Y + (r.Height - h) / 2;
            var sm = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(on ? Theme.Green : Color.FromArgb(151, 161, 154));
            g.FillEllipse(brush, x, y, h, h);
            g.FillEllipse(brush, x + w - h, y, h, h);
            g.FillRectangle(brush, x + h / 2, y, w - h, h);
            int knob = h - S(4);
            g.FillEllipse(Brushes.White, on ? x + w - knob - S(2) : x + S(2), y + S(2), knob, knob);
            g.SmoothingMode = sm;
            string text = e.FormattedValue?.ToString()?.TrimStart('●', '○', ' ') ?? "";
            TextRenderer.DrawText(g, text, grid.Font, new Rectangle(x + w + S(5), r.Y, Math.Max(0, r.Width - w - S(18)), r.Height), e.CellStyle!.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.Handled = true;
            return;
        }
        e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        var img = Theme.Image(e.ColumnIndex == 3 ? "Play" : "Ellipsis");
        int size = S(17);
        g.DrawImage(img, r.Left + (r.Width - size) / 2, r.Top + (r.Height - size) / 2, size, size);
        e.Handled = true;
    }
    void Cell(int row, int col)
    {
        var s = (Entry)grid.Rows[row].Tag!;
        switch (col)
        {
            case 1:
                Bind(s);
                break;
            case 2:
                if (model.Keys.Error(s.Id) != null)
                    model.Bind(s, s.Key, true);
                else if (s.Key == null)
                    Bind(s);
                else
                    model.Bind(s, s.Key, !s.Wanted);
                break;
            case 3:
                model.Run(s);
                break;
            case 4:
                var r = grid.GetCellDisplayRectangle(col, row, true);
                RowMenu(s, grid.PointToScreen(new(r.Left, r.Bottom)));
                break;
        }
    }
    void RefreshAll()
    {
        if (IsDisposed)
            return;
        RefreshList();
        sheet.Sync();
        logs.BeginUpdate();
        logs.Items.Clear();
        logs.Items.AddRange(model.History.ToArray());
        logs.EndUpdate();
        status.Text = model.History.FirstOrDefault();
    }
    void RefreshList()
    {
        if (grid.Columns.Count == 0)
            return;
        Guid? id = (grid.CurrentRow?.Tag as Entry)?.Id;
        int top = grid.FirstDisplayedScrollingRowIndex;
        if (top >= 0)
            scroll = top;
        grid.Rows.Clear();
        var q = query.Text.Trim().Replace(" ", "");
        var counts = new int[4];
        foreach (var s in model.Data.Scripts)
        {
            bool live = model.Keys.Active(s.Id) != null;
            string? error = model.Keys.Error(s.Id);
            counts[0]++;
            counts[error != null ? 3 : live ? 1 : 2]++;
            if (filterIndex == 1 && !live || filterIndex == 2 && (live || error != null) || filterIndex == 3 && error == null)
                continue;
            if (!(s.Path + " " + s.Key).Replace(" ", "").Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            string? blocker = model.Blocker(s);
            string state = (error != null ? "注册失败 · 重试" : live ? "● 已启用" : "○ 已停用") + (blocker == null ? "" : "\n" + blocker);
            var row = grid.Rows[grid.Rows.Add(s.Name + (model.Drafts.ContainsKey(s.Id) ? "  [草稿]" : "") + (model.Running(s.Id) > 0 ? "  [运行中]" : "") + "\n" + Path.GetFileName(s.Path), s.Key?.ToString() ?? "设置快捷键", state, "运行", "更多操作")];
            row.Tag = s;
            row.Cells[0].ToolTipText = s.Path;
            row.Cells[1].ToolTipText = "设置快捷键";
            row.Cells[2].ToolTipText = error ?? "切换快捷键启停";
            row.Cells[2].Style.ForeColor = error != null || blocker != null ? Color.Sienna : live ? Theme.Green : Theme.Muted;
            row.Cells[3].ToolTipText = "运行已保存的脚本";
            row.Cells[4].ToolTipText = "更多操作";
            if (s.Id == id)
                grid.CurrentCell = row.Cells[0];
        }
        if (grid.Rows.Count > 0)
            grid.FirstDisplayedScrollingRowIndex = Math.Min(scroll, grid.Rows.Count - 1);
        empty.Text = model.Data.Scripts.Count == 0 ? "脚本库为空" : "没有匹配的脚本";
        if (empty.Parent != null)
            empty.Parent.Visible = grid.Rows.Count == 0;
        for (int i = 0; i < filters.Controls.Count; i++)
        {
            var b = (Button)filters.Controls[i];
            b.Text = $"{b.Tag}  {counts[i]}";
            b.BackColor = i == filterIndex ? Color.FromArgb(255, 242, 205) : Theme.Paper;
            b.FlatAppearance.BorderColor = i == filterIndex ? Theme.Amber : Theme.Paper;
            b.Visible = i != 3 || counts[3] != 0 || filterIndex == 3;
        }
    }
    void RowMenu(Entry s, Point at)
    {
        menu.Items.Clear();
        Add(menu, "编辑脚本", () => { using var d = new Editor(model, s); d.ShowDialog(this); RefreshList(); }, "Pencil");
        Add(menu, "设置快捷键", () => Bind(s), "Keyboard");
        if (s.Wanted)
            Add(menu, "停用快捷键", () => model.Bind(s, s.Key, false));
        if (model.Keys.Error(s.Id) != null)
            Add(menu, "重试注册", () => model.Bind(s, s.Key, true));
        Add(menu, "导出副本", () => Export(s), "Download");
        if (Manager.ScriptPathProblem(s.Path) != null)
            Add(menu, "重新定位文件", () => Relocate(s));
        menu.Items.Add(new ToolStripSeparator());
        Add(menu, "从列表移除", () => { if (Confirm("仅移除列表项和本次草稿，保留原文件？")) model.Remove(s); }, "Trash2");
        menu.Show(at);
    }
    void Add(ContextMenuStrip m, string name, Action action, string? img = null) => m.Items.Add(name, img == null ? null : Theme.Image(img), (_, _) => Guard(action));
    void Bind(Entry s)
    {
        using var d = new BindingDialog(s);
        if (d.ShowDialog(this) == DialogResult.OK)
            model.Bind(s, d.Result, d.Result != null);
    }
    void NewScript()
    {
        var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AHKFolio", "Scripts");
        Directory.CreateDirectory(docs);
        using var d = new SaveFileDialog { InitialDirectory = docs, Filter = "AHK v2 脚本|*.ahk", FileName = "新脚本.ahk" };
        if (d.ShowDialog(this) != DialogResult.OK)
            return;
        ScriptFile.Create(d.FileName);
        query.Clear();
        filterIndex = 0;
        model.Import(d.FileName);
    }
    static OpenFileDialog ScriptDialog() => new() { Filter = "AutoHotkey 脚本|*.ahk", CheckFileExists = true };
    void Import()
    {
        using var d = ScriptDialog();
        d.Multiselect = true;
        if (d.ShowDialog(this) != DialogResult.OK)
            return;
        query.Clear();
        filterIndex = 0;
        var errors = new List<string>();
        foreach (string f in d.FileNames)
        {
            try
            {
                model.Import(f);
            }
            catch (Exception ex) { errors.Add(Path.GetFileName(f) + "：" + ex.Message); }
        }
        if (errors.Count > 0)
            throw new IOException(string.Join("\n", errors));
    }
    void Relocate(Entry s)
    {
        using var d = ScriptDialog();
        if (d.ShowDialog(this) == DialogResult.OK && (!model.Drafts.ContainsKey(s.Id) || Confirm("重新定位将放弃该脚本的草稿，继续？")))
            model.Relocate(s, d.FileName);
    }
    void Export(Entry s)
    {
        using var d = new SaveFileDialog { Filter = "AHK 脚本|*.ahk", FileName = s.Name + "-副本.ahk" };
        if (d.ShowDialog(this) != DialogResult.OK)
            return;
        if (d.FileName.Equals(s.Path, StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择不同的副本路径。");
        if (model.Drafts.TryGetValue(s.Id, out var draft))
            File.WriteAllText(d.FileName, draft.Draft, new UTF8Encoding(true));
        else
            File.Copy(s.Path, d.FileName, true);
        model.Log("已导出：" + s.Name);
    }
    void Settings()
    {
        options.Items.Clear();
        Add(options, "选择 AHK v2 解释器…", () => { using var d = new OpenFileDialog { Filter = "AHK v2 解释器|*.exe", FileName = model.Interpreter }; if (d.ShowDialog(this) == DialogResult.OK) model.Configure(d.FileName); });
        var label = options.Items.Add(model.Interpreter.Length == 0 ? "未找到解释器" : model.Interpreter);
        label.Enabled = false;
        options.Items.Add(new ToolStripSeparator());
        options.Items.Add(CreateCloseActionMenu());
        Add(options, "退出键册", () => { quitting = true; Close(); });
        options.Show(Cursor.Position);
    }
    internal ToolStripMenuItem CreateCloseActionMenu()
    {
        var menuItem = new ToolStripMenuItem("点击主窗口 × 时");
        var current = Enum.IsDefined(model.Data.CloseAction) ? model.Data.CloseAction : MainCloseAction.HideToTray;
        foreach (var (action, text) in new[] {
            (MainCloseAction.HideToTray, "收起到系统托盘"),
            (MainCloseAction.MinimizeToTaskbar, "最小化到任务栏"),
            (MainCloseAction.Exit, "退出程序") })
        {
            var item = new ToolStripMenuItem(text) { Checked = action == current };
            item.Click += (_, _) => Guard(() => model.SetCloseAction(action));
            menuItem.DropDownItems.Add(item);
        }
        return menuItem;
    }
    void OverlayMenu()
    {
        options.Items.Clear();
        OverlayItems(options);
        options.Show(overlayButton, new Point(0, overlayButton.Height));
    }
    void OverlayItems(ContextMenuStrip m)
    {
        var o = model.Data.Overlay;
        Add(m, o.Visible ? "隐藏快捷键速查表" : "显示快捷键速查表", () => model.Overlay(o with { Visible = !o.Visible }), "PanelsTopLeft");
        Add(m, sheet.Adjusting ? "完成调整，锁定速查表" : "调整速查表位置", sheet.Adjust);
        Add(m, "速查表下一页", sheet.Advance);
        Add(m, "重置速查表位置", sheet.Reset);
        Add(m, $"悬浮窗不透明度（{OverlayOptions.ClampAlpha(o.Alpha)}%）…", () =>
        {
            using var dialog = new OpacityDialog(model, sheet);
            if (Visible) dialog.ShowDialog(this);
            else { dialog.StartPosition = FormStartPosition.CenterScreen; dialog.ShowDialog(); }
        });
    }
    public void RestoreWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
    }
    void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) { model.Log(ex.Message); MessageBox.Show(this, ex.Message, "键册", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    bool Confirm(string text) => MessageBox.Show(this, text, "键册", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    void ClosingWindow(object? sender, FormClosingEventArgs e)
    {
        if (!quitting && e.CloseReason == CloseReason.UserClosing)
        {
            switch (model.Data.CloseAction)
            {
                case MainCloseAction.Exit:
                    break;
                case MainCloseAction.MinimizeToTaskbar:
                    e.Cancel = true;
                    WindowState = FormWindowState.Minimized;
                    return;
                default:
                    e.Cancel = true;
                    Hide();
                    return;
            }
        }
        if ((model.Drafts.Count > 0 || model.RunningCount > 0) && !Confirm($"退出后 {model.Drafts.Count} 份未保存草稿将放弃，{model.RunningCount} 个脚本进程将继续独立运行。确认退出？"))
        {
            e.Cancel = true;
            quitting = false;
            return;
        }
    }
    void DisplaysChanged(object? sender, EventArgs args)
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(() => { if (sheet.Displayed) sheet.RefreshSheet(); });
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            model.Changed -= RefreshAll;
            tray.Visible = false;
            tray.Dispose();
            sheet.Dispose();
            menu.Dispose();
            trayMenu.Dispose();
            options.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }
}
