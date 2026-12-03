using System.Text;
using AHKFolio.Core;
using AHKFolio.Desktop.Storage;

namespace AHKFolio.Desktop.UI;

internal sealed class Editor : Form
{
    private readonly TextBox source = new() { Multiline = true, MaxLength = int.MaxValue, AcceptsTab = true, AcceptsReturn = true, WordWrap = false, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, Font = new("Consolas", 12), BackColor = Color.FromArgb(33, 40, 36), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    readonly Manager manager; readonly Entry entry; ScriptFile file; readonly Label status = Theme.Label("");
    bool Dirty => source.Text != file.Text.ReplaceLineEndings("\r\n");
    public Editor(Manager manager, Entry entry)
    {
        this.manager = manager;
        this.entry = entry;
        var draft = manager.Drafts.GetValueOrDefault(entry.Id);
        file = draft.File ?? ScriptFile.Load(entry.Path);
        Theme.Init(this, "编辑脚本 · " + entry.Name, new(760, 510));
        MinimumSize = new(450, 300);
        Padding = new(16);
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        table.RowStyles.Add(new(SizeType.Absolute, 36));
        table.RowStyles.Add(new(SizeType.Percent, 100));
        table.RowStyles.Add(new(SizeType.Absolute, 42));
        Controls.Add(table);
        var path = Theme.Label(entry.Path);
        path.Dock = DockStyle.Fill;
        path.AutoEllipsis = true;
        path.AutoSize = false;
        table.Controls.Add(path, 0, 0);
        table.Controls.Add(source, 0, 1);
        source.Text = (draft.Draft ?? file.Text).ReplaceLineEndings("\r\n");
        var bar = Theme.Flow(true);
        bar.Controls.Add(Theme.Button("保存并返回", () => Save(true), "Save", true));
        bar.Controls.Add(Theme.Button("返回列表", Close));
        bar.Controls.Add(Theme.Button("另存副本", Export, "Download"));
        bar.Controls.Add(status);
        table.Controls.Add(bar, 0, 2);
        source.TextChanged += (_, _) => UpdateStatus();
        UpdateStatus();
        Shown += (_, _) => source.Focus();
        FormClosing += (_, _) => { if (Dirty) manager.Drafts[entry.Id] = (file, source.Text); else manager.Drafts.Remove(entry.Id); };
    }
    void UpdateStatus() => status.Text = Dirty ? "未保存草稿" : "已保存";
    void Export()
    {
        using var d = new SaveFileDialog { Filter = "AHK 脚本|*.ahk", FileName = entry.Name + "-副本.ahk" };
        if (d.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            if (d.FileName.Equals(entry.Path, StringComparison.OrdinalIgnoreCase))
                throw new IOException("请另选副本路径。");
            File.WriteAllText(d.FileName, source.Text, new UTF8Encoding(true));
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message); }
    }
    void Save(bool close)
    {
        try
        {
            if (Dirty)
            {
                file.Save(source.Text);
                file = ScriptFile.Load(entry.Path);
                manager.Drafts.Remove(entry.Id);
                manager.Log("已保存：" + entry.Name);
            }
            UpdateStatus();
            if (close)
                Close();
        }
        catch (EditConflict ex) { if (MessageBox.Show(this, ex.Message + "\n重新载入磁盘文件并放弃草稿？选否可保留并另存。", "外部修改", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) { try { file = ScriptFile.Load(entry.Path); source.Text = file.Text.ReplaceLineEndings("\r\n"); } catch (Exception x) { MessageBox.Show(this, x.Message); } } }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存失败"); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S))
        {
            Save(false);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
