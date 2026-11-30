using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Shouwang;

/// <summary>
/// 结局图鉴：解锁记录存在存档之外（user://gallery.json），
/// 重开新游戏不会清空（策划第 12 条）。
/// </summary>
public static class GalleryStore
{
    private const string Path = "user://gallery.json";
    private static HashSet<string>? _unlocked;

    public static void EnsureLoaded()
    {
        if (_unlocked != null) return;
        _unlocked = new HashSet<string>();
        if (!FileAccess.FileExists(Path)) return;

        using FileAccess? f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        if (f == null) return;
        try
        {
            List<string>? list = JsonSerializer.Deserialize<List<string>>(f.GetAsText());
            if (list != null) _unlocked.UnionWith(list);
        }
        catch
        {
            GD.PushWarning("[Gallery] 图鉴文件损坏，按空处理");
        }
    }

    public static bool IsUnlocked(string endingId)
    {
        EnsureLoaded();
        return _unlocked!.Contains(endingId);
    }

    public static IReadOnlyCollection<string> UnlockedIds
    {
        get
        {
            EnsureLoaded();
            return _unlocked!;
        }
    }

    /// <summary>解锁并立刻落盘。</summary>
    public static void Unlock(string endingId)
    {
        if (string.IsNullOrEmpty(endingId)) return;
        EnsureLoaded();
        if (!_unlocked!.Add(endingId)) return;

        using FileAccess? f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushWarning("[Gallery] 写图鉴失败");
            return;
        }
        f.StoreString(JsonSerializer.Serialize(_unlocked.OrderBy(s => s).ToList()));
        GD.Print($"[gallery] 解锁结局 {endingId}（共 {_unlocked.Count}）");
    }
}
