using System.ComponentModel;
using System.Runtime.InteropServices;
using AHKFolio.Core;

namespace AHKFolio.Desktop.Windows;

public sealed class HotkeyWindow : NativeWindow, IHotkeys, IDisposable
{
    [DllImport("user32", SetLastError = true)] static extern bool RegisterHotKey(nint hwnd, int id, uint mods, uint key);
    [DllImport("user32", SetLastError = true)] static extern bool UnregisterHotKey(nint hwnd, int id);
    public event Action<int>? Pressed;
    private readonly HashSet<int> tokens = [];
    private int serial;
    public HotkeyWindow() => CreateHandle(new CreateParams { Parent = new nint(-3), Caption = "AHKFolio.Hotkeys" });
    public int Acquire(Chord chord)
    {
        if (!chord.Valid)
            throw new ArgumentException("无效的快捷键。");
        int id = serial;
        do
        {
            id = id % 0xbfff + 1;
        } while (tokens.Contains(id) && id != serial);
        if (tokens.Contains(id))
            throw new InvalidOperationException("热键数量已达上限");
        if (!RegisterHotKey(Handle, id, (uint)chord.Mods | 0x4000u, (uint)chord.Key))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        serial = id;
        tokens.Add(id);
        return id;
    }
    public void Release(int token)
    {
        if (!UnregisterHotKey(Handle, token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        tokens.Remove(token);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            Pressed?.Invoke(m.WParam.ToInt32());
            return;
        }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        foreach (int token in tokens)
            UnregisterHotKey(Handle, token);
        tokens.Clear();
        DestroyHandle();
    }
}
