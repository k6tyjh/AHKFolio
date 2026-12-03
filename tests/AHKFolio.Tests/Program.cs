using System.Runtime.InteropServices;
using System.Text;
using AHKFolio.Core;
using AHKFolio.Desktop;
using AHKFolio.Desktop.Storage;
using AHKFolio.Desktop.Runtime;
using AHKFolio.Desktop.Windows;
using AHKFolio.Desktop.UI;

namespace AHKFolio.Tests;

internal static class Program
{
    static int passed;
    static string root = "";
    static void Check(bool b, string text)
    {
        if (!b)
            throw new Exception(text);
    }
    static void Test(string name, Action test)
    {
        test();
        Console.WriteLine("PASS " + name);
        passed++;
    }
    static void Throws<T>(Action fn) where T : Exception
    {
        try
        {
            fn();
        }
        catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(nint hwnd, out uint color, out byte alpha, out uint flags);
    [DllImport("user32")] static extern bool PostMessage(nint hwnd, uint msg, nint wp, nint lp);
    [DllImport("user32")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32")] static extern nint GetAncestor(nint hwnd, uint flag);
    [STAThread]
    static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        root = Path.Combine(Path.GetTempPath(), "AHKFolio-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Test("hotkey rollback, retry and stale token", BindingsTest);
            Test("file encoding, newlines, external edits and create-new guard", FilesTest);
            Test("configuration recovery and invalid configuration protection", ConfigTest);
            Test("first launch isolates the AHKFolio workspace", WorkspaceIsolationTest);
            Test("relocation validates the target before changing the workspace or draft", RelocationTest);
            if (args.Contains("--windows"))
            {
                Test("long script accepts typed input, saves and reopens intact", LongEditorTest);
                Test("Win32 conflict, release, WM_HOTKEY delivery", NativeTest);
                Test("real AHK v2, Chinese filename and working directory", RuntimeTest);
                Test("desktop list, secondary editor, overlay no-activate and hit testing", () => WindowTest(args));
                Test("opacity slider, typed input, validation, preview, cancel and persistence", () => OpacityTest(args));
                Test("main close menu: existing config, tray, taskbar, restore, restart and exit", CloseActionTest);
            }
            Console.WriteLine($"{passed} suites passed");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { var allowed = Path.GetFullPath(Path.GetTempPath()); var target = Path.GetFullPath(root); if (Path.GetDirectoryName(target) == allowed.TrimEnd(Path.DirectorySeparatorChar) && Path.GetFileName(target).StartsWith("AHKFolio-tests-")) Directory.Delete(target, true); }
    }
    sealed class Fake : IHotkeys
    {
        int id; public HashSet<int> Live = []; public bool Fail; public int Acquire(Chord k)
        {
            if (Fail)
                throw new Exception("occupied");
            Live.Add(++id);
            return id;
        }
        public void Release(int n) => Live.Remove(n);
    }
    static void BindingsTest()
    {
        var f = new Fake();
        var b = new Bindings(f);
        var e = new Entry(Guid.NewGuid(), "unused");
        var one = new Chord(3, 65);
        var two = new Chord(3, 66);
        e = b.Apply(e, one, true, out _);
        f.Fail = true;
        var n = b.Apply(e, two, true, out var why);
        Check(n == e && why != null && b.Active(e.Id) == one && f.Live.Count == 1, "lost previous key");
        e = b.Apply(e, one, false, out _);
        Check(b.Owner(1) == null, "stale registration");
        e = b.Apply(e, two, true, out why);
        Check(e.Wanted && why != null && b.Active(e.Id) == null, "initial failure");
        f.Fail = false;
        e = b.Apply(e, two, true, out why);
        Check(why == null && b.Error(e.Id) == null && b.Active(e.Id) == two && f.Live.Count == 1, "retry");
    }
    static void FilesTest()
    {
        var path = Path.Combine(root, "原文件.ahk");
        File.WriteAllText(path, "; 注释\n", Encoding.Unicode);
        ScriptFile.Load(path).Save("; 修改\r\n");
        var data = File.ReadAllBytes(path);
        Check(data.AsSpan().StartsWith(Encoding.Unicode.GetPreamble()) && File.ReadAllText(path) == "; 修改\n", "BOM or EOL lost");
        var snap = ScriptFile.Load(path);
        File.WriteAllText(path, "outside");
        Throws<EditConflict>(() => snap.Save("bad"));
        Throws<IOException>(() => ScriptFile.Create(path));
        Check(File.ReadAllText(path) == "outside", "external data lost");
    }
    static void ConfigTest()
    {
        var s = new ConfigStore(Path.Combine(root, "cfg"));
        var w = Workspace.Empty();
        s.Save(w);
        s.Save(w with
        {
            Interpreter = "trial"
        });
        var path = Path.Combine(s.Root, "workspace.json");
        File.WriteAllText(path, "broken");
        var recovered = s.Load(out var note);
        Check(recovered.Interpreter == "" && note.Length > 0, "no recovery");
        s.Save(recovered);
        File.WriteAllText(path, "bad");
        File.WriteAllText(path + ".bak", "bad");
        Throws<InvalidDataException>(() => s.Load(out _));
        Check(File.ReadAllText(path) == "bad", "overwritten");
    }
    static void WorkspaceIsolationTest()
    {
        var profile = Path.Combine(root, "isolated-profile");
        var other = new ConfigStore(Path.Combine(profile, "OtherApplication"));
        var entry = new Entry(Guid.NewGuid(), Path.Combine(profile, "sample.ahk"));
        other.Save(Workspace.Empty() with { Scripts = [entry] });
        var store = ConfigStore.ForUser(profile);
        Check(store.Root == Path.Combine(profile, "AHKFolio"), "wrong configuration folder");
        Check(store.Load(out _).Scripts.Count == 0 && !Directory.Exists(store.Root), "first launch imported or wrote data");
        store.Save(Workspace.Empty() with { Overlay = new(Alpha: 70) });
        Check(ConfigStore.ForUser(profile).Load(out _).Overlay.Alpha == 70, "stored preferences not loaded");
        Check(other.Load(out _).Scripts.Single() == entry, "unrelated workspace modified");
    }
    static Chord Candidate(IHotkeys window, out int token)
    {
        foreach (var k in Enumerable.Range(126, 9))
        {
            var key = new Chord(7, k);
            try
            {
                token = window.Acquire(key);
                return key;
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
        throw new Exception("No test chord available");
    }
    static void NativeTest()
    {
        using var a = new HotkeyWindow();
        using var b = new HotkeyWindow();
        var key = Candidate(a, out int first);
        Throws<System.ComponentModel.Win32Exception>(() => b.Acquire(key));
        a.Release(first);
        int actual = b.Acquire(key);
        int got = 0;
        b.Pressed += i => got = i;
        PostMessage(b.Handle, 0x312, actual, 0);
        Application.DoEvents();
        Check(got == actual, "WM_HOTKEY not routed");
    }
    static void RuntimeTest()
    {
        var exe = AhkRuntime.Discover("");
        Check(exe != "", "AHK v2 not installed");
        var f = Path.Combine(root, "中文 路径.ahk");
        File.WriteAllText(f, "#Requires AutoHotkey v2.0\nFileAppend(\"OK\", \"run-result.txt\")\n", new UTF8Encoding(true));
        using var p = AhkRuntime.Start(exe, f);
        Check(p.WaitForExit(8000) && p.ExitCode == 0 && File.ReadAllText(Path.Combine(root, "run-result.txt")) == "OK", "AHK did not write expected result");
    }
    static IEnumerable<Control> Tree(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (var d in Tree(c))
                yield return d;
        }
    }
    static void CloseActionTest()
    {
        var cfg = new ConfigStore(Path.Combine(root, "close-action"));
        Directory.CreateDirectory(cfg.Root);
        File.WriteAllText(Path.Combine(cfg.Root, "workspace.json"), """
            {"Version":1,"Scripts":[],"Interpreter":"","Overlay":{"Visible":false,"Monitor":"","X":20,"Y":20,"Alpha":73}}
            """);
        using (var model = new Manager(cfg))
        using (var main = new MainWindow(model))
        {
            main.Show();
            Application.DoEvents();
            using var menu = main.CreateCloseActionMenu();
            var items = menu.DropDownItems.Cast<ToolStripMenuItem>().ToArray();
            Check(items.Single(i => i.Checked).Text == "收起到系统托盘", "old config changed default");
            main.Close();
            Check(!main.IsDisposed && !main.Visible, "close did not hide to tray");
            main.RestoreWindow();
            items.Single(i => i.Text == "最小化到任务栏").PerformClick();
            main.Close();
            Check(main.Visible && main.ShowInTaskbar && main.WindowState == FormWindowState.Minimized, "close did not minimize");
            main.RestoreWindow();
            Check(main.Visible && main.WindowState != FormWindowState.Minimized, "restore after minimize");
        }
        using var restarted = new Manager(cfg);
        using var other = new MainWindow(restarted);
        other.Show();
        using var savedMenu = other.CreateCloseActionMenu();
        var savedItems = savedMenu.DropDownItems.Cast<ToolStripMenuItem>().ToArray();
        Check(savedItems.Single(i => i.Checked).Text == "最小化到任务栏" && restarted.Data.Overlay.Alpha == 73, "settings not preserved");
        savedItems.Single(i => i.Text == "退出程序").PerformClick();
        other.Close();
        Check(other.IsDisposed && cfg.Load(out _).CloseAction == MainCloseAction.Exit, "exit mode did not close form or persist");
    }
    static void OpacityTest(string[] args)
    {
        var config = new ConfigStore(Path.Combine(root, "opacity"));
        using var manager = new Manager(config);
        using var sheet = new CheatSheet(manager);
        manager.Overlay(manager.Data.Overlay with { Visible = true });
        sheet.Sync();
        bool HasAlpha(int value) => GetLayeredWindowAttributes(sheet.Handle, out _, out byte alpha, out uint flags)
            && (flags & 2) != 0 && alpha == (byte)Math.Round(value * 255d / 100);
        void Exercise(bool apply)
        {
            using var dialog = new OpacityDialog(manager, sheet);
            Exception? failed = null;
            dialog.Shown += (_, _) => dialog.BeginInvoke(() =>
            {
                try
                {
                    var slider = Tree(dialog).OfType<TrackBar>().Single();
                    var field = Tree(dialog).OfType<TextBox>().Single();
                    var ok = (Button)dialog.AcceptButton!;
                    Check(slider.Value == 84 && field.Text == "84", "initial persisted alpha");
                    slider.Value = 45;
                    Check(field.Text == "45" && HasAlpha(45), "slider to numeric and lower bound");
                    foreach (var invalid in new[] { "", "4", "xx", "101" })
                    {
                        field.Text = invalid;
                        Check(!ok.Enabled && slider.Value == 45, "invalid input accepted");
                    }
                    field.Text = "100";
                    Check(ok.Enabled && slider.Value == 100 && HasAlpha(100), "upper bound");
                    field.Text = "73";
                    sheet.RefreshSheet();
                    Check(slider.Value == 73 && HasAlpha(73) && config.Load(out _).Overlay.Alpha == 84, "preview should remain transient");
                    if (apply && Array.IndexOf(args, "--screenshot") is var idx && idx >= 0)
                    {
                        var path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[idx + 1]))!, "opacity.png");
                        using var image = new Bitmap(dialog.Width, dialog.Height);
                        dialog.DrawToBitmap(image, new(0, 0, image.Width, image.Height));
                        image.Save(path);
                    }
                    if (apply) ok.PerformClick(); else ((Button)dialog.CancelButton!).PerformClick();
                }
                catch (Exception ex) { failed = ex; dialog.Close(); }
            });
            var result = dialog.ShowDialog();
            if (failed != null) throw new Exception("opacity interaction", failed);
            Check(result == (apply ? DialogResult.OK : DialogResult.Cancel), "dialog result");
            int expected = apply ? 73 : 84;
            Check(HasAlpha(expected) && config.Load(out _).Overlay.Alpha == expected, "opacity did not restore/save");
        }
        Exercise(false);
        Exercise(true);
    }
    static void RelocationTest()
    {
        var config = new ConfigStore(Path.Combine(root, "relocate-config"));
        using var manager = new Manager(config);
        string original = Path.Combine(root, "original.ahk"), moved = Path.Combine(root, "moved.AHK");
        string listed = Path.Combine(root, "listed.ahk"), text = Path.Combine(root, "notes.txt");
        ScriptFile.Create(original);
        ScriptFile.Create(listed);
        File.WriteAllText(text, "notes");
        manager.Import(listed);
        manager.Import(original);
        var entry = manager.Data.Scripts.Single(s => s.Path == original);
        var draft = (ScriptFile.Load(original), "; unsaved");
        manager.Drafts[entry.Id] = draft;
        File.Move(original, moved);

        foreach (var target in new[] { text, original, listed })
        {
            Throws<IOException>(() => manager.Relocate(entry, target));
            Check(manager.Data.Scripts.Contains(entry) && config.Load(out _).Scripts.Contains(entry), "invalid relocation changed the entry");
            Check(manager.Drafts.TryGetValue(entry.Id, out var kept) && kept == draft, "invalid relocation discarded the draft");
        }
        Check(manager.Blocker(entry with { Path = text }) == "不是 .ahk 脚本", "non-script listed as runnable");
        manager.Relocate(entry, Path.Combine(root, ".", "moved.AHK"));
        Check(config.Load(out _).Scripts.Contains(entry with { Path = moved }), "valid relocation did not persist a normalized path");
        Check(!manager.Drafts.ContainsKey(entry.Id), "old draft retained after successful relocation");
    }
    static void LongEditorTest()
    {
        using var manager = new Manager(new ConfigStore(Path.Combine(root, "long-editor-config")));
        string path = Path.Combine(root, "long.ahk");
        string initial = string.Concat(Enumerable.Repeat(";1234567890123\r\n", 2047)) + new string(';', 15);
        Check(initial.Length == 32767, "fixture must start at the former edit limit");
        File.WriteAllText(path, initial);
        manager.Import(path);
        var entry = manager.Data.Scripts.Single();
        using (var editor = new Editor(manager, entry))
        {
            editor.Show();
            var source = Tree(editor).OfType<TextBox>().Single(t => t.Multiline);
            source.Select(source.TextLength, 0);
            const uint WM_CHAR = 0x0102;
            Check(PostMessage(source.Handle, WM_CHAR, 'x', 1), "could not post input to the test editor");
            Application.DoEvents();
            Check(source.Text == initial + "x", "input at the former edit limit was lost");
            Tree(editor).OfType<Button>().Single(b => b.Text == "保存并返回").PerformClick();
        }
        Check(File.ReadAllText(path) == initial + "x", "saved long script changed or was truncated");
        using var reopened = new Editor(manager, entry);
        Check(Tree(reopened).OfType<TextBox>().Single(t => t.Multiline).Text == initial + "x", "reopened long script differs from disk");
    }
    static void WindowTest(string[] args)
    {
        var cfg = new ConfigStore(Path.Combine(root, "ui"));
        using var manager = new Manager(cfg);
        foreach (var name in new[] { "插入邮件签名", "打开下载目录", "日期输入" })
        {
            string f = Path.Combine(root, name + ".ahk");
            ScriptFile.Create(f);
            manager.Import(f);
        }
        var entry = manager.Data.Scripts[0];
        using var holder = new HotkeyWindow();
        var key = Candidate(holder, out int blocked);
        Throws<InvalidOperationException>(() => manager.Bind(entry, key, true));
        Check(!manager.Available().Any(), "failed binding shown on overlay");
        holder.Release(blocked);
        manager.Bind(manager.Data.Scripts[0], key, true);
        Check(manager.Available().Count() == 1, "retry missing");
        using var main = new MainWindow(manager);
        main.Show();
        Application.DoEvents();
        var grid = Tree(main).OfType<DataGridView>().Single();
        Check(grid.RowCount == 3 && !Tree(main).OfType<TextBox>().Any(t => t.Multiline), "management view");
        using (var editor = new Editor(manager, entry))
        {
            editor.Show(main);
            var source = Tree(editor).OfType<TextBox>().Single(t => t.Multiline);
            source.AppendText("; 草稿");
            editor.Close();
            Check(manager.Drafts.ContainsKey(entry.Id), "return lost draft");
        }
        using (var editor = new Editor(manager, entry))
        {
            editor.Show(main);
            Tree(editor).OfType<Button>().Single(b => b.Text == "保存并返回").PerformClick();
            Check(File.ReadAllText(entry.Path).Contains("草稿"), "editor save failed");
        }
        using var image = new Bitmap(main.Width, main.Height);
        main.DrawToBitmap(image, new(0, 0, image.Width, image.Height));
        int opt = Array.IndexOf(args, "--screenshot");
        if (opt >= 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[opt + 1]))!);
            image.Save(args[opt + 1]);
        }
        using var backing = new Form { Text = "foreground probe", StartPosition = FormStartPosition.Manual, Location = new(20, 20), Size = new(420, 250), TopMost = true, ShowInTaskbar = false };
        backing.Show();
        backing.Activate();
        Application.DoEvents();
        var foreground = GetForegroundWindow();
        var sheet = main.OverlayWindow;
        manager.Overlay(new(true, Screen.FromControl(backing).DeviceName, 35, 50));
        Application.DoEvents();
        var after = GetForegroundWindow();
        Console.WriteLine($"Focus probe: before={foreground:X} after={after:X} overlay={sheet.Handle:X} backing={backing.Handle:X} visible={sheet.Displayed}");
        Check(sheet.Displayed && after == foreground, "overlay stole focus");
        var pt = new Point(sheet.Left + 10, sheet.Top + 15);
        Check(GetAncestor(WindowFromPoint(pt), 2) != sheet.Handle, "locked overlay intercepted mouse");
        sheet.Adjust();
        Application.DoEvents();
        Check(GetAncestor(WindowFromPoint(pt), 2) == sheet.Handle, "unlocked overlay not draggable");
        sheet.Adjust();
        Check(!sheet.Adjusting, "did not lock");
        for(int i=0;i<10;i++){
            manager.Overlay(manager.Data.Overlay with{Visible=false});Application.DoEvents();Check(!sheet.Displayed,"hide failed");
            manager.Overlay(manager.Data.Overlay with{Visible=true});Application.DoEvents();Check(sheet.Displayed&&GetForegroundWindow()==foreground,"reopening overlay stole focus");
        }
        manager.Overlay(manager.Data.Overlay with{Visible=false});
        manager.Remove(manager.Data.Scripts[0]);
        Check(File.Exists(entry.Path), "remove deleted source");
    }
}
