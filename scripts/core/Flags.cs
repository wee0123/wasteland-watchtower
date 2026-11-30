using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Shouwang;

/// <summary>
/// 扁平状态键值（bool / int / string），不做嵌套。
/// 新键必须给默认值；旧存档读入时按默认值补齐。
/// </summary>
public class Flags
{
    private readonly Dictionary<string, bool> _bools = new();
    private readonly Dictionary<string, int> _ints = new();
    private readonly Dictionary<string, string> _strings = new();

    public IEnumerable<string> AllKeys =>
        _bools.Keys.Concat(_ints.Keys).Concat(_strings.Keys);

    public void Define(JsonElement defaults)
    {
        foreach (JsonProperty p in defaults.EnumerateObject())
            ApplyRaw(p.Name, p.Value);
    }

    /// <summary>只补缺失的键，已有值不动（跨章切换用，避免把上一章的状态冲掉）。</summary>
    public void DefineMissing(JsonElement defaults)
    {
        foreach (JsonProperty p in defaults.EnumerateObject())
            if (!Has(p.Name)) ApplyRaw(p.Name, p.Value);
    }

    public void ApplyPatch(Dictionary<string, JsonElement> patch)
    {
        if (patch == null) return;
        foreach (KeyValuePair<string, JsonElement> kv in patch)
            ApplyRaw(kv.Key, kv.Value);
    }

    private void ApplyRaw(string key, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
                _bools[key] = value.GetBoolean();
                _ints.Remove(key);
                _strings.Remove(key);
                break;
            case JsonValueKind.Number:
                _ints[key] = value.GetInt32();
                _bools.Remove(key);
                _strings.Remove(key);
                break;
            case JsonValueKind.String:
                _strings[key] = value.GetString() ?? "";
                _bools.Remove(key);
                _ints.Remove(key);
                break;
            case JsonValueKind.Null:
                _bools[key] = false;
                _ints.Remove(key);
                _strings.Remove(key);
                break;
        }
    }

    public bool Has(string key) => _bools.ContainsKey(key) || _ints.ContainsKey(key) || _strings.ContainsKey(key);

    public bool GetBool(string key) => _bools.TryGetValue(key, out bool v) && v;

    public int GetInt(string key) => _ints.TryGetValue(key, out int v) ? v : 0;

    public string GetString(string key) => _strings.TryGetValue(key, out string? v) ? v : "";

    public void SetBool(string key, bool value)
    {
        _bools[key] = value;
        _ints.Remove(key);
        _strings.Remove(key);
    }

    public void SetInt(string key, int value)
    {
        _ints[key] = value;
        _bools.Remove(key);
        _strings.Remove(key);
    }

    public void SetString(string key, string value)
    {
        _strings[key] = value ?? "";
        _bools.Remove(key);
        _ints.Remove(key);
    }

    /// <summary>条件求值用的数值视图：bool 当 0/1，int 取自身，string 取 0。</summary>
    public int Numeric(string key)
    {
        if (_ints.TryGetValue(key, out int i)) return i;
        if (_bools.TryGetValue(key, out bool b)) return b ? 1 : 0;
        return 0;
    }

    /// <summary>存档序列化：统一成 JSON 原生类型。</summary>
    public Dictionary<string, object> ToJson()
    {
        var d = new Dictionary<string, object>();
        foreach (KeyValuePair<string, bool> kv in _bools) d[kv.Key] = kv.Value;
        foreach (KeyValuePair<string, int> kv in _ints) d[kv.Key] = kv.Value;
        foreach (KeyValuePair<string, string> kv in _strings) d[kv.Key] = kv.Value;
        return d;
    }

    /// <summary>存档用：保留类型信息，读回来还能按原类型还原。</summary>
    public Dictionary<string, JsonElement> ToElements()
    {
        var d = new Dictionary<string, JsonElement>();
        foreach (KeyValuePair<string, bool> kv in _bools) d[kv.Key] = JsonSerializer.SerializeToElement(kv.Value);
        foreach (KeyValuePair<string, int> kv in _ints) d[kv.Key] = JsonSerializer.SerializeToElement(kv.Value);
        foreach (KeyValuePair<string, string> kv in _strings) d[kv.Key] = JsonSerializer.SerializeToElement(kv.Value);
        return d;
    }

    public void LoadFrom(Dictionary<string, JsonElement> saved, JsonElement defaults)
    {
        Define(defaults);
        ApplyPatch(saved);
    }

    public string Dump()
    {
        var parts = new List<string>();
        foreach (KeyValuePair<string, bool> kv in _bools.OrderBy(k => k.Key)) parts.Add($"{kv.Key}={kv.Value.ToString().ToLowerInvariant()}");
        foreach (KeyValuePair<string, int> kv in _ints.OrderBy(k => k.Key)) parts.Add($"{kv.Key}={kv.Value}");
        foreach (KeyValuePair<string, string> kv in _strings.OrderBy(k => k.Key)) parts.Add($"{kv.Key}=\"{kv.Value}\"");
        return string.Join("  ", parts);
    }
}
