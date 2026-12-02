namespace AHKFolio.Core;

// Modifier bits match the documented MOD_* constants, not WinForms.Keys.
public readonly record struct Chord(int Mods, int Key)
{
    public bool Valid => Mods is >= 0 and <= 15 && (Key is >= 112 and <= 135 || Mods != 0 && (Key is >= 65 and <= 90 or >= 48 and <= 57));
    public override string ToString() => string.Join(" + ", new[] { (Mods & 2) != 0 ? "Ctrl" : null, (Mods & 1) != 0 ? "Alt" : null, (Mods & 4) != 0 ? "Shift" : null, (Mods & 8) != 0 ? "Win" : null, Key >= 112 ? $"F{Key - 111}" : ((char)Key).ToString() }.Where(x => x != null));
}
public sealed record Entry(Guid Id, string Path, Chord? Key = null, bool Wanted = false)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
}
public sealed record OverlayOptions(bool Visible = false, string Monitor = "", int X = 20, int Y = 20, int Alpha = 84)
{
    public const int MinAlpha = 45, MaxAlpha = 100;
    public static int ClampAlpha(int alpha) => Math.Clamp(alpha, MinAlpha, MaxAlpha);
}
public enum MainCloseAction { HideToTray = 0, MinimizeToTaskbar = 1, Exit = 2 }

public sealed record Workspace(int Version, List<Entry> Scripts, string Interpreter, OverlayOptions Overlay)
{
    public MainCloseAction CloseAction { get; init; } = MainCloseAction.HideToTray;
    public static Workspace Empty() => new(1, [], "", new());
}
public interface IHotkeys
{
    int Acquire(Chord chord);
    void Release(int token);
}
