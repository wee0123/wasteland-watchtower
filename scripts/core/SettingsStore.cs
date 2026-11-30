using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Shouwang;

public class SettingsData
{
    /// <summary>主音量 0-1。</summary>
    [JsonPropertyName("volume")] public float Volume { get; set; } = 0.8f;
    [JsonPropertyName("fullscreen")] public bool Fullscreen { get; set; }
}

/// <summary>设置项只有两项：主音量、全屏。改完立刻生效并落盘。</summary>
public static class SettingsStore
{
    public const string Path = "user://settings.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static SettingsData Data { get; private set; } = new();

    public static void Load()
    {
        if (FileAccess.FileExists(Path))
        {
            try
            {
                string json = FileAccess.GetFileAsString(Path);
                SettingsData? loaded = JsonSerializer.Deserialize<SettingsData>(json, Options);
                if (loaded != null) Data = loaded;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[Settings] 读取失败，用默认值：{ex.Message}");
            }
        }
        Apply();
    }

    public static void Save()
    {
        try
        {
            using FileAccess f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
            f?.StoreString(JsonSerializer.Serialize(Data, Options));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Settings] 写入失败：{ex.Message}");
        }
    }

    public static void SetVolume(float value)
    {
        Data.Volume = Math.Clamp(value, 0f, 1f);
        ApplyVolume();
        Save();
    }

    public static void SetFullscreen(bool on)
    {
        Data.Fullscreen = on;
        ApplyWindow();
        Save();
    }

    public static void Apply()
    {
        ApplyVolume();
        ApplyWindow();
    }

    private static void ApplyVolume()
    {
        float v = Math.Clamp(Data.Volume, 0f, 1f);
        AudioServer.SetBusVolumeDb(0, v <= 0.001f ? -80f : Mathf.LinearToDb(v));
        AudioServer.SetBusMute(0, v <= 0.001f);
    }

    private static void ApplyWindow()
    {
        DisplayServer.WindowMode mode = Data.Fullscreen
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != mode)
            DisplayServer.WindowSetMode(mode);
    }
}
