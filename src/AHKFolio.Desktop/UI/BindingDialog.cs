using AHKFolio.Core;
namespace AHKFolio.Desktop.UI;

internal sealed class BindingDialog : Form
{
    readonly ComboBox key = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 78 };
    readonly CheckBox[] mods = [new() { Text = "Ctrl" }, new() { Text = "Alt" }, new() { Text = "Shift" }, new() { Text = "Win" }];
    public Chord? Result
    {
        get; private set;
    }
    public BindingDialog(Entry entry)
    {
        Theme.Init(this, "设置快捷键 · " + entry.Name, new(430, 145));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Padding = new(12);
        var box = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        Controls.Add(box);
        box.Controls.Add(Theme.Label("触发快捷键", 12, true));
        var row = Theme.Flow();
        row.Dock = DockStyle.None;
        row.Size = new(400, 40);
        int i = 0;
        foreach (var c in mods)
        {
            c.AutoSize = true;
            c.Margin = new(4, 7, 4, 0);
            c.Checked = (entry.Key.GetValueOrDefault().Mods & new[] { 2, 1, 4, 8 }[i++]) != 0;
            row.Controls.Add(c);
        }
        var codes = Enumerable.Range(65, 26).Concat(Enumerable.Range(48, 10)).Concat(Enumerable.Range(112, 24)).ToArray();
        foreach (int code in codes)
            key.Items.Add(code >= 112 ? "F" + (code - 111) : ((char)code).ToString());
        key.SelectedIndex = entry.Key is { } k ? Array.IndexOf(codes, k.Key) : 0;
        row.Controls.Add(key);
        box.Controls.Add(row);
        var actions = Theme.Flow();
        actions.Dock = DockStyle.None;
        actions.Size = new(400, 40);
        actions.Controls.Add(Theme.Button("应用", () => { var chord = new Chord((mods[0].Checked ? 2 : 0) | (mods[1].Checked ? 1 : 0) | (mods[2].Checked ? 4 : 0) | (mods[3].Checked ? 8 : 0), codes[key.SelectedIndex]); if (!chord.Valid) { MessageBox.Show(this, "字母或数字需要至少一个修饰键。"); return; } Result = chord; DialogResult = DialogResult.OK; }, "Keyboard", true));
        actions.Controls.Add(Theme.Button("清除绑定", () => { Result = null; DialogResult = DialogResult.OK; }));
        var cancel = Theme.Button("取消", () => DialogResult = DialogResult.Cancel);
        actions.Controls.Add(cancel);
        CancelButton = cancel;
        box.Controls.Add(actions);
        KeyPreview = true;
        KeyDown += (_, e) => { if (!(e.Control || e.Alt || e.Shift) && e.KeyCode is not (>= Keys.F1 and <= Keys.F24)) return; int ix = Array.IndexOf(codes, (int)e.KeyCode); if (ix < 0) return; key.SelectedIndex = ix; mods[0].Checked = e.Control; mods[1].Checked = e.Alt; mods[2].Checked = e.Shift; mods[3].Checked = false; e.SuppressKeyPress = true; };
    }
}
