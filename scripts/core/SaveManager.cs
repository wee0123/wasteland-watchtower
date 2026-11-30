using System;
using System.Collections.Generic;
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
/// 三槽存档（策划第 11 条）：
///   槽 0 = 自动（进检查点、切场景时自动写，玩家不能手动覆盖）
///   槽 1、2 = 手动（玩家在任意场景主动存）
/// 文件：user://save_0.json / save_1.json / save_2.json。
/// </summary>
public static class SaveManager
{
    public const int SlotCount = 3;
    public const int AutoSlot = 0;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string PathFor(int slot) => $"user://save_{slot}.json";

    public static bool Exists(int slot = AutoSlot) => FileAccess.FileExists(PathFor(slot));

    public static bool AnyExists()
    {
        for (int i = 0; i < SlotCount; i++)
            if (Exists(i)) return true;
        return false;
    }

    public static void Delete(int slot = AutoSlot)
    {
        if (!Exists(slot)) return;
        using DirAccess? dir = DirAccess.Open("user://");
        dir?.Remove($"save_{slot}.json");
    }

    /// <summary>开始新游戏只清自动槽，手动存档保留。</summary>
    public static void DeleteAuto() => Delete(AutoSlot);

    public static bool Save(int slot, string chapterId, string nodeId, string checkpointId,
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
            string path = PathFor(slot);
            using FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
            if (f == null)
            {
                error = $"无法写入 {path}（{FileAccess.GetOpenError()}）";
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

    public static SaveData? Load(int slot = AutoSlot)
    {
        if (!Exists(slot)) return null;
        try
        {
            string json = FileAccess.GetFileAsString(PathFor(slot));
            return JsonSerializer.Deserialize<SaveData>(json, Options);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveManager] 槽 {slot} 解析失败：{ex.Message}");
            return null;
        }
    }

    /// <summary>槽位摘要，没有存档返回空串。</summary>
    public static string Describe(int slot)
    {
        SaveData? d = Load(slot);
        if (d == null) return "";
        string chapter = string.IsNullOrEmpty(d.ChapterId) ? "未知章节" : d.ChapterId;
        int min = d.PlayTimeSec / 60;
        return $"{chapter}　{min} 分钟　{d.SavedAt}";
    }

    public static string SlotName(int slot) => slot == AutoSlot ? "自动存档" : $"手动存档 {slot}";
}
