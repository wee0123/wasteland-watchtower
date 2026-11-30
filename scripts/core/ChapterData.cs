using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Shouwang;

public class LocationDef
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("bg")] public string Bg { get; set; } = "";
    /// <summary>场景宽度，单位为「屏」（1 = 1920px）。横向滚动靠它。</summary>
    [JsonPropertyName("width")] public float Width { get; set; } = 1f;
    /// <summary>所属区域，如 floor1。用于地图分组与美术资源归属。</summary>
    [JsonPropertyName("area")] public string Area { get; set; } = "";
    [JsonPropertyName("area_name")] public string AreaName { get; set; } = "";
}

public class CharacterDef
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
}

public class LineDef
{
    [JsonPropertyName("char")] public string Char { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
}

public class OptionDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
    [JsonPropertyName("target")] public string Target { get; set; } = "";
    [JsonPropertyName("condition")] public string Condition { get; set; } = "";
    /// <summary>
    /// true = 条件不满足时直接隐藏（剧情隐藏判定）；
    /// false = 条件不满足时置灰并提示缺什么（缺物品门槛）。
    /// </summary>
    [JsonPropertyName("hide")] public bool HideWhenUnmet { get; set; }
    [JsonPropertyName("write")] public Dictionary<string, JsonElement> Write { get; set; } = new();
    [JsonPropertyName("give")] public List<string> Give { get; set; } = new();
    [JsonPropertyName("take")] public List<string> Take { get; set; } = new();
}

public class OptionEntry
{
    public OptionDef Option { get; set; } = new();
    public bool Enabled { get; set; } = true;
    /// <summary>不可选的原因，如「缺少 钥匙部件 ×1」。</summary>
    public string Reason { get; set; } = "";
}

public class InteractableDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    /// <summary>横向位置，0-100，指角色所站的地面位置。</summary>
    [JsonPropertyName("x")] public float X { get; set; }
    [JsonPropertyName("target")] public string Target { get; set; } = "";
    [JsonPropertyName("condition")] public string Condition { get; set; } = "";
    /// <summary>触发后写入的标记，配合 once 使用。</summary>
    [JsonPropertyName("set_flag")] public string SetFlag { get; set; } = "";
    /// <summary>true 表示只能触发一次（以 set_flag 是否存在为准）。</summary>
    [JsonPropertyName("once")] public bool Once { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = "look";
}

public class NodeDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "event";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("locationId")] public string LocationId { get; set; } = "";
    [JsonPropertyName("content")] public List<string> Content { get; set; } = new();
    [JsonPropertyName("lines")] public List<LineDef> Lines { get; set; } = new();
    [JsonPropertyName("options")] public List<OptionDef> Options { get; set; } = new();
    [JsonPropertyName("write")] public Dictionary<string, JsonElement> Write { get; set; } = new();
    [JsonPropertyName("give")] public List<string> Give { get; set; } = new();
    [JsonPropertyName("take")] public List<string> Take { get; set; } = new();
    [JsonPropertyName("next")] public string Next { get; set; } = "";
    /// <summary>本章结束、跳入下一章时填章节 id。</summary>
    [JsonPropertyName("next_chapter")] public string NextChapter { get; set; } = "";
    [JsonPropertyName("interactables")] public List<InteractableDef> Interactables { get; set; } = new();
    [JsonPropertyName("checkpoint")] public string Checkpoint { get; set; } = "";
    /// <summary>非空表示进入该节点前要二次确认（不可逆点）。</summary>
    [JsonPropertyName("confirm")] public string Confirm { get; set; } = "";
    /// <summary>转场："black" 表示黑屏停留后再显示；空表示直切。</summary>
    [JsonPropertyName("transition")] public string Transition { get; set; } = "";
    [JsonPropertyName("caption")] public string Caption { get; set; } = "";
    [JsonPropertyName("hold")] public float Hold { get; set; }
    [JsonPropertyName("ending")] public string Ending { get; set; } = "";
    [JsonPropertyName("enter_content")] public List<string> EnterContent { get; set; } = new();

    [JsonIgnore] public bool IsLocation => Type == "location";
}

public class ChapterData
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("start")] public string Start { get; set; } = "";
    [JsonPropertyName("characters")] public Dictionary<string, CharacterDef> Characters { get; set; } = new();
    [JsonPropertyName("locations")] public Dictionary<string, LocationDef> Locations { get; set; } = new();
    [JsonPropertyName("items")] public Dictionary<string, ItemDef> Items { get; set; } = new();
    [JsonPropertyName("flags")] public JsonElement Flags { get; set; }
    [JsonPropertyName("nodes")] public List<NodeDef> Nodes { get; set; } = new();

    private Dictionary<string, NodeDef>? _index;

    public NodeDef? Get(string id)
    {
        _index ??= Build();
        return _index.TryGetValue(id, out NodeDef? n) ? n : null;
    }

    private Dictionary<string, NodeDef> Build()
    {
        var d = new Dictionary<string, NodeDef>();
        foreach (NodeDef n in Nodes) d[n.Id] = n;
        return d;
    }

    public string CharName(string charId)
    {
        if (string.IsNullOrEmpty(charId)) return "";
        return Characters.TryGetValue(charId, out CharacterDef? c) ? c.Name : charId;
    }

    public LocationDef? Location(string id)
        => !string.IsNullOrEmpty(id) && Locations.TryGetValue(id, out LocationDef? l) ? l : null;

    public ItemDef? Item(string id)
        => !string.IsNullOrEmpty(id) && Items.TryGetValue(id, out ItemDef? i) ? i : null;

    public static ChapterData Load(string path)
    {
        using FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Read)
            ?? throw new System.IO.FileNotFoundException($"无法读取 {path}（{FileAccess.GetOpenError()}）");
        var opts = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        ChapterData? data = JsonSerializer.Deserialize<ChapterData>(f.GetAsText(), opts);
        if (data == null) throw new System.IO.InvalidDataException($"{path} 解析为空");
        return data;
    }
}
