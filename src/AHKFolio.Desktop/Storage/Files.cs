using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AHKFolio.Core;

namespace AHKFolio.Desktop.Storage;

public sealed class ConfigStore(string folder)
{
    internal static ConfigStore ForUser(string localAppData) => new(Path.Combine(localAppData, "AHKFolio"));
    public string Root { get; } = folder;
    public void AppendLog(string line)
    {
        string dir = Path.Combine(Root, "logs");
        Directory.CreateDirectory(dir);
        File.AppendAllText(Path.Combine(dir, DateTime.Now.ToString("yyyy-MM") + ".log"), line + Environment.NewLine);
    }
    private string PathName => Path.Combine(Root, "workspace.json");
    private bool recovered;
    private static Workspace Read(string name)
    {
        var w = JsonSerializer.Deserialize<Workspace>(File.ReadAllBytes(name));
        if (w is not { Version: 1, Scripts: not null, Overlay: not null, Interpreter: not null } || w.Scripts.Any(s => s == null || s.Id == Guid.Empty || string.IsNullOrWhiteSpace(s.Path) || !Path.IsPathFullyQualified(s.Path) || s.Key is { Valid: false } || s.Wanted && s.Key == null) || w.Scripts.Select(s => s.Id).Distinct().Count() != w.Scripts.Count)
            throw new InvalidDataException("配置内容或版本不受支持。");
        return w;
    }
    public Workspace Load(out string warning)
    {
        warning = "";
        if (!File.Exists(PathName) && !File.Exists(PathName + ".bak"))
            return Workspace.Empty();
        try
        {
            return Read(PathName);
        }
        catch (Exception first) { try { var backup = Read(PathName + ".bak"); recovered = true; warning = "已从最近的有效备份恢复配置。"; return backup; } catch { throw new InvalidDataException("配置无法读取且无可用备份，未覆盖原文件：" + PathName, first); } }
    }
    public void Save(Workspace w)
    {
        Directory.CreateDirectory(Root);
        string tmp = Path.Combine(Root, Guid.NewGuid() + ".tmp");
        try
        {
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(w, new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(PathName))
                File.Replace(tmp, PathName, recovered ? null : PathName + ".bak");
            else
                File.Move(tmp, PathName);
            recovered = false;
        }
        finally { File.Delete(tmp); }
    }
}

public sealed record ScriptFile(string Path, string Text, string Fingerprint, Encoding Codec, string Eol)
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    public static ScriptFile Load(string path)
    {
        var data = File.ReadAllBytes(path);
        Encoding enc = Utf8;
        int skip = 0;
        foreach (var e in new Encoding[] { new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true), new UTF8Encoding(true, true), new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true) })
            if (data.AsSpan().StartsWith(e.GetPreamble()))
            {
                enc = e;
                skip = e.GetPreamble().Length;
                break;
            }
        string text = enc.GetString(data, skip, data.Length - skip);
        if (text.Contains('\0'))
            throw new InvalidDataException("文件包含空字符，无法确认编码；请先另存为 UTF-8。");
        string nl = text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : text.Contains('\r') ? "\r" : "\r\n";
        return new(path, text, Convert.ToHexString(SHA256.HashData(data)), enc, nl);
    }
    public void Save(string text)
    {
        string tmp = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, Guid.NewGuid() + ".tmp");
        try
        {
            File.WriteAllText(tmp, text.ReplaceLineEndings(Eol), Codec);
            if (!File.Exists(Path) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path))) != Fingerprint)
                throw new EditConflict();
            File.Replace(tmp, Path, null);
        }
        finally { File.Delete(tmp); }
    }
    public static void Create(string path)
    {
        using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var sw = new StreamWriter(fs, new UTF8Encoding(true));
        sw.Write("#Requires AutoHotkey v2.0\r\n\r\n");
    }
}
public sealed class EditConflict() : IOException("原文件已在外部修改或移走，未覆盖。请另存草稿或重新载入。");
