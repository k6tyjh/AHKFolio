using System.Diagnostics;
using AHKFolio.Core;
using AHKFolio.Desktop.Storage;
using AHKFolio.Desktop.Runtime;
using AHKFolio.Desktop.Windows;

namespace AHKFolio.Desktop;

public sealed class Manager : IDisposable
{
    public Workspace Data
    {
        get; private set;
    }
    public string Interpreter
    {
        get; private set;
    }
    public Bindings Keys
    {
        get;
    }
    public List<string> History { get; } = [];
    public Dictionary<Guid, (ScriptFile File, string Draft)> Drafts { get; } = [];
    public event Action? Changed;
    private readonly ConfigStore store;
    private readonly HotkeyWindow window;
    private readonly List<(Guid Id, Process Process)> children = [];
    private readonly System.Windows.Forms.Timer reaper = new() { Interval = 1500 };
    public int Running(Guid id) => children.Count(x => x.Id == id);
    public int RunningCount => children.Count;
    public Manager(ConfigStore config)
    {
        store = config;
        Data = store.Load(out string note);
        Interpreter = AhkRuntime.Discover(Data.Interpreter);
        window = new();
        Keys = new(window);
        foreach (var s in Data.Scripts.Where(s => s.Wanted))
            Keys.Apply(s, s.Key, true, out _);
        window.Pressed += token => { if (Keys.Owner(token) is Guid id && Data.Scripts.Find(s => s.Id == id) is { } entry) Run(entry); };
        reaper.Tick += (_, _) => { foreach (var child in children.ToArray()) if (child.Process.HasExited) { var result = child.Process.ExitCode; child.Process.Dispose(); children.Remove(child); Log($"{Data.Scripts.Find(e => e.Id == child.Id)?.Name ?? "脚本"} 已结束（{result}）"); } };
        reaper.Start();
        Log(note.Length > 0 ? note : "工作区就绪");
    }
    public string? Blocker(Entry s) => !File.Exists(s.Path) ? "文件缺失" : !File.Exists(Interpreter) ? "未找到 AHK v2" : null;
    public IEnumerable<Entry> Available() => Data.Scripts.Where(s => Keys.Active(s.Id) != null && Blocker(s) == null);
    public void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss}   {message}";
        try
        {
            store.AppendLog($"{DateTime.Now:yyyy-MM-dd} {line}");
        }
        catch (IOException) { line += "（日志未写入磁盘）"; }
        catch (UnauthorizedAccessException) { line += "（日志目录不可写）"; }
        History.Insert(0, line);
        if (History.Count > 150)
            History.RemoveAt(150);
        Changed?.Invoke();
    }
    void Commit(Workspace next)
    {
        store.Save(next);
        Data = next;
    }
    void Replace(Entry next) => Commit(Data with { Scripts = Data.Scripts.Select(s => s.Id == next.Id ? next : s).ToList() });
    public void Bind(Entry s, Chord? chord, bool wanted)
    {
        var next = Keys.Apply(s, chord, wanted, out string? problem);
        try
        {
            if (next != s)
                Replace(next);
        }
        catch (Exception save) { Keys.Apply(next, s.Key, s.Wanted, out var rollback); Log("配置未保存：" + save.Message + (rollback == null ? "" : "；恢复绑定失败：" + rollback)); throw; }
        Log(problem == null ? $"{s.Name}：{(wanted ? "快捷键已启用" : "快捷键已停用")}" : $"{s.Name}：{problem}");
        if (problem != null)
            throw new InvalidOperationException(problem + (Keys.Active(s.Id) != null ? "；原绑定仍有效。" : ""));
    }
    public void Import(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path) || !path.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择存在的 .ahk 文件。");
        if (Data.Scripts.Any(s => s.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("该脚本已在列表内。");
        Commit(Data with
        {
            Scripts = [new(Guid.NewGuid(), path), .. Data.Scripts]
        });
        Log("已添加：" + Path.GetFileName(path));
    }
    public void Remove(Entry s)
    {
        var disabled = Keys.Apply(s, s.Key, false, out var err);
        if (err != null)
            throw new IOException(err);
        try
        {
            Commit(Data with
            {
                Scripts = Data.Scripts.Where(x => x.Id != s.Id).ToList()
            });
        }
        catch { Keys.Apply(disabled, s.Key, s.Wanted, out _); throw; }
        Drafts.Remove(s.Id);
        Log("已移除，原文件保留：" + s.Name);
    }
    public void Relocate(Entry s, string path)
    {
        if (Data.Scripts.Any(x => x.Id != s.Id && x.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("该文件已在列表内。");
        Replace(s with
        {
            Path = path
        });
        Drafts.Remove(s.Id);
        Log("已重新定位：" + Path.GetFileName(path));
    }
    public void Configure(string path)
    {
        if (!AhkRuntime.IsV2(path))
            throw new IOException("不是有效的 AutoHotkey v2 解释器。");
        Commit(Data with
        {
            Interpreter = path
        });
        Interpreter = path;
        Log("已设置 AHK v2");
    }
    public void Overlay(OverlayOptions o)
    {
        Commit(Data with
        {
            Overlay = o
        });
        Changed?.Invoke();
    }
    public void SetCloseAction(MainCloseAction action)
    {
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        if (Data.CloseAction != action) Commit(Data with { CloseAction = action });
    }
    public void Run(Entry s)
    {
        try
        {
            children.Add((s.Id, AhkRuntime.Start(Interpreter, s.Path)));
            Log("已启动：" + s.Name);
        }
        catch (Exception ex) { Log($"启动失败 · {s.Name}：{ex.Message}"); }
    }
    public void Dispose()
    {
        reaper.Dispose();
        window.Dispose();
        foreach (var c in children)
            c.Process.Dispose();
    }
}
