using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Shouwang;

public class ItemDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>key=关键、consumable=消耗、info=信息</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = "key";
    [JsonPropertyName("desc")] public string Desc { get; set; } = "";
}

/// <summary>
/// 全局物品表（data/items.json）。物品是跨章节的资产，不挂在某一章下面，
/// 否则第一章拿到的东西在第二章的背包里会查不到名字。
/// </summary>
public static class ItemDb
{
    private static Dictionary<string, ItemDef>? _items;

    public static void EnsureLoaded()
    {
        if (_items != null) return;
        _items = new Dictionary<string, ItemDef>();

        using FileAccess? f = FileAccess.Open("res://data/items.json", FileAccess.ModeFlags.Read);
        if (f == null)
        {
            GD.PushWarning("[ItemDb] 找不到 data/items.json，物品名会显示为 id");
            return;
        }

        var opts = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        Dictionary<string, ItemDef>? parsed =
            JsonSerializer.Deserialize<Dictionary<string, ItemDef>>(f.GetAsText(), opts);
        if (parsed == null) return;

        foreach (KeyValuePair<string, ItemDef> kv in parsed)
        {
            if (string.IsNullOrEmpty(kv.Value.Id)) kv.Value.Id = kv.Key;
            _items[kv.Key] = kv.Value;
        }
    }

    public static ItemDef? Get(string id)
    {
        EnsureLoaded();
        return _items != null && _items.TryGetValue(id, out ItemDef? d) ? d : null;
    }
}

/// <summary>
/// 背包：只存物品 id 与数量。文档要求「仓库/物品单独一层，不要塞进 flags」。
/// 跨章节携带，随存档序列化。
/// </summary>
public class Inventory
{
    private readonly Dictionary<string, int> _counts = new();

    public IReadOnlyDictionary<string, int> Counts => _counts;

    public int Get(string id) => _counts.TryGetValue(id, out int n) ? n : 0;

    public bool Has(string id) => Get(id) > 0;

    public void Add(string id, int n = 1)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;
        _counts[id] = Get(id) + n;
    }

    /// <summary>数量减到 0 时移除条目。</summary>
    public void Remove(string id, int n = 1)
    {
        if (string.IsNullOrEmpty(id) || n <= 0) return;
        int left = Get(id) - n;
        if (left > 0) _counts[id] = left;
        else _counts.Remove(id);
    }

    public void Clear() => _counts.Clear();

    public IEnumerable<string> Ids => _counts.Keys.OrderBy(k => k);

    public Dictionary<string, int> ToSave() => new(_counts);

    public void LoadFrom(Dictionary<string, int>? saved)
    {
        _counts.Clear();
        if (saved == null) return;
        foreach (KeyValuePair<string, int> kv in saved)
            if (kv.Value > 0) _counts[kv.Key] = kv.Value;
    }
}
