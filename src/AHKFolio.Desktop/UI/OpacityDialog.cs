using System.Globalization;
using AHKFolio.Core;

namespace AHKFolio.Desktop.UI;

internal sealed class OpacityDialog : Form
{
    readonly TrackBar slider = new() { Minimum = OverlayOptions.MinAlpha, Maximum = OverlayOptions.MaxAlpha, SmallChange = 1, LargeChange = 5, TickStyle = TickStyle.None, Dock = DockStyle.Fill, AccessibleName = "不透明度滑杆" };
    readonly TextBox number = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, TextAlign = HorizontalAlignment.Right, AccessibleName = "不透明度百分比" };
    readonly Label hint = Theme.Label("", 9);
    readonly Button ok;
    bool syncing;

    public OpacityDialog(Manager model, CheatSheet sheet)
    {
        Theme.Init(this, "悬浮窗不透明度", new(388, 147));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Padding = new(14);
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3 };
        panel.ColumnStyles.Add(new(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new(SizeType.Absolute, 52));
        panel.ColumnStyles.Add(new(SizeType.Absolute, 23));
        panel.RowStyles.Add(new(SizeType.Absolute, 37));
        panel.RowStyles.Add(new(SizeType.Percent, 100));
        panel.RowStyles.Add(new(SizeType.Absolute, 40));
        Controls.Add(panel);

        slider.Value = OverlayOptions.ClampAlpha(model.Data.Overlay.Alpha);
        number.Text = slider.Value.ToString(CultureInfo.InvariantCulture);
        panel.Controls.Add(slider, 0, 0);
        panel.Controls.Add(number, 1, 0);
        panel.Controls.Add(Theme.Label("%"), 2, 0);
        panel.Controls.Add(hint, 0, 1);
        panel.SetColumnSpan(hint, 3);
        var actions = Theme.Flow(true);
        panel.Controls.Add(actions, 0, 2);
        panel.SetColumnSpan(actions, 3);
        ok = Theme.Button("确定", () =>
        {
            if (model.Data.Overlay.Alpha != slider.Value)
            {
                try { model.Overlay(model.Data.Overlay with { Alpha = slider.Value }); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "无法保存不透明度"); return; }
            }
            DialogResult = DialogResult.OK;
        }, primary: true);
        var cancel = Theme.Button("取消", () => DialogResult = DialogResult.Cancel);
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        void SetValidity(bool valid)
        {
            ok.Enabled = valid;
            hint.ForeColor = valid ? Theme.Muted : Color.Firebrick;
            hint.Text = valid ? $"{slider.Minimum}% 较透明，{slider.Maximum}% 完全不透明" : $"请输入 {slider.Minimum} 至 {slider.Maximum} 之间的整数。";
        }
        SetValidity(true);
        slider.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            syncing = true;
            number.Text = slider.Value.ToString(CultureInfo.InvariantCulture);
            syncing = false;
            SetValidity(true);
            sheet.PreviewAlpha(slider.Value);
        };
        number.TextChanged += (_, _) =>
        {
            if (syncing) return;
            bool valid = int.TryParse(number.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                && n >= slider.Minimum && n <= slider.Maximum;
            SetValidity(valid);
            if (!valid) return;
            syncing = true;
            slider.Value = n;
            syncing = false;
            sheet.PreviewAlpha(n);
        };
        number.Enter += (_, _) => number.SelectAll();
        FormClosed += (_, _) => sheet.PreviewAlpha(null);
    }
}
