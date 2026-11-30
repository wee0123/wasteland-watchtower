using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Shouwang;

public class SaveData
{
    [JsonPropertyName("saveVersion")] public int SaveVersion { get; set; } = 1;
    [JsonPropertyName("chapterId")] public string ChapterId { get; set; } = "";
    [JsonPropertyName("checkpointId")] public string CheckpointId { get; set; } = "";
    [JsonPropertyName("nodeId")] public string NodeId { get; set; } = "";
    [JsonPropertyName("playTimeSec")] public int PlayTimeSec { get; set; }
    [JsonPropertyName("savedAt")] public string SavedAt { get; set; } = "";
    [JsonPropertyName("flags")] public Dictionary<string, JsonElement> Flags { get; set; } = new();
    [JsonPropertyName("inventory")] public Dictionary<string, int> Inventory { get; set; } = new();
}

/// <summary>
/// 检查点式单槽存档：user://save.json。
/// 文档要求四个检查点（章节开始 / 进控制室 / 决策A前 / 离开避难所前），
/// 另外每次进入 location 也顺手存一次，免得中途退出丢进度。
/// </summary>
public static class SaveManager
{
    public const string SavePath = "user://save.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static bool Exists() => FileAccess.FileExists(SavePath);

    public static void Delete()
    {
        if (!Exists()) return;
        using DirAccess? dir = DirAccess.Open("user://");
        dir?.Remove("save.json");
    }

    public static bool Save(string chapterId, string nodeId, string checkpointId,
                            int playTimeSec, Flags flags, Inventory inventory, out string error)
    {
        error = "";
        try
        {
            var payload = new SaveData
            {
                ChapterId = chapterId,
                NodeId = nodeId,
                CheckpointId = checkpointId,
                PlayTimeSec = playTimeSec,
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Flags = flags.ToElements(),
                Inventory = inventory.ToSave(),
            };
            using FileAccess f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (f == null)
            {
                error = $"无法写入 {SavePath}（{FileAccess.GetOpenError()}）";
                return false;
            }
            f.StoreString(JsonSerializer.Serialize(payload, Options));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static SaveData? Load()
    {
        if (!Exists()) return null;
        try
        {
            string json = FileAccess.GetFileAsString(SavePath);
            return JsonSerializer.Deserialize<SaveData>(json, Options);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveManager] 存档解析失败：{ex.Message}");
            return null;
        }
    }

    public static string Describe()
    {
        SaveData? d = Load();
        if (d == null) return "";
        string cp = string.IsNullOrEmpty(d.CheckpointId) ? "" : $"　[{d.CheckpointId}]";
        return $"上次停在：{d.ChapterId}{cp}　{d.SavedAt}";
    }
}
