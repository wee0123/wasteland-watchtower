using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 地图：按区域分组画所有场景，当前所在场景高亮；
/// 当前场景里可对话的角色额外标注（策划第 7 条）。
/// </summary>
public partial class MapPanel : Control
{
    private ChapterData? _chapter;
    private readonly HashSet<string> _visited = new();
    private string _current = "";
    private HashSet<string> _talkers = new();

    private static readonly Color BgDim = new(0f, 0f, 0f, 0.86f);
    private static readonly Color FrameLine = new(0.32f, 0.42f, 0.52f, 0.55f);
    private static readonly Color RoomVisited = new(0.18f, 0.24f, 0.30f, 1f);
    private static readonly Color RoomCurrent = new(0.26f, 0.40f, 0.30f, 1f);
    private static readonly Color RoomUnknown = new(0.11f, 0.12f, 0.14f, 1f);
    private static readonly Color TextOn = new(0.88f, 0.91f, 0.94f);
    private static readonly Color TextOff = new(0.40f, 0.44f, 0.48f);
    private static readonly Color Accent = new(0.86f, 0.74f, 0.42f);
    private static readonly Color Npc = new(0.55f, 0.75f, 0.92f);

    private static readonly string[] AreaOrder =
    {
        "floor1", "b1", "b2", "outside", "town1", "town2", "radzone", "ward", "towertop",
    };

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 40;
    }

    public bool IsOpen => Visible;

    public void Configure(ChapterData chapter, HashSet<string> visited, string currentLocationId,
                          IEnumerable<InteractableDef>? visibleTalks = null)
    {
        _chapter = chapter;
        _visited.Clear();
        _visited.UnionWith(visited);
        _current = currentLocationId ?? "";
        _talkers = new HashSet<string>(
            (visibleTalks ?? Enumerable.Empty<InteractableDef>())
                .Where(i => i.Kind == "talk")
                .Select(i => i.Label));
        QueueRedraw();
    }

    public void Toggle()
    {
        Visible = !Visible;
        if (Visible)
        {
            MoveToFront();
            QueueRedraw();
        }
    }

    public void Close() => Visible = false;

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), BgDim);

        Font font = GetThemeDefaultFont();

        if (_chapter == null) return;

        var groups = new List<(string area, string areaName, List<KeyValuePair<string, LocationDef>> rooms)>();
        foreach (IGrouping<string, KeyValuePair<string, LocationDef>> g in
                 _chapter.Locations.GroupBy(kv => kv.Value.Area ?? "other"))
        {
            string name = g.First().Value.AreaName;
            if (string.IsNullOrEmpty(name)) name = g.Key;
            groups.Add((g.Key, name, g.ToList()));
        }
        groups.Sort((a, b) => AreaRank(a.area).CompareTo(AreaRank(b.area)));

        const float left = 264f;
        const float right = 1660f;
        const float top = 230f;
        const float boxW = 196f;
        const float boxH = 62f;
        const float gapX = 16f;
        const float gapY = 10f;
        const float titleH = 30f;
        const float bandGap = 20f;

        int perRow = Mathf.Max(1, (int)((right - left + gapX) / (boxW + gapX)));

        // 先算总高，面板跟着内容收，不留大片空白
        float contentH = 0f;
        foreach ((string _, string _, List<KeyValuePair<string, LocationDef>> rooms) in groups)
        {
            int rows = Mathf.Max(1, (rooms.Count + perRow - 1) / perRow);
            contentH += titleH + rows * (boxH + gapY) + bandGap;
        }
        float panelH = Mathf.Clamp(contentH + 190f, 420f, 880f);

        DrawRect(new Rect2(220, 100, 1480, panelH), new Color(0.05f, 0.06f, 0.08f, 0.99f), true);
        DrawRect(new Rect2(220, 100, 1480, panelH), FrameLine, false, 2f);

        DrawString(font, new Vector2(264, 158), "地图", HorizontalAlignment.Left, -1, 34, TextOn);
        DrawString(font, new Vector2(264, 192), "M 关闭　·　蓝点＝当前场景里可对话的人",
            HorizontalAlignment.Left, -1, 17, new Color(0.50f, 0.56f, 0.62f));

        float y = top;
        foreach ((string _, string areaName, List<KeyValuePair<string, LocationDef>> rooms) in groups)
        {
            DrawString(font, new Vector2(left, y + 20), areaName,
                HorizontalAlignment.Left, -1, 20, new Color(0.60f, 0.69f, 0.78f));
            y += titleH;

            for (int i = 0; i < rooms.Count; i++)
            {
                int col = i % perRow;
                int row = i / perRow;
                var rect = new Rect2(left + col * (boxW + gapX), y + row * (boxH + gapY), boxW, boxH);
                DrawRoom(font, rooms[i].Key, rooms[i].Value, rect);
            }

            int rows = Mathf.Max(1, (rooms.Count + perRow - 1) / perRow);
            y += rows * (boxH + gapY) + bandGap;
        }

        DrawString(font, new Vector2(left, 100 + panelH - 24),
            "？＝未探索　·　暗色＝去过但不在　·　绿框＝当前所在",
            HorizontalAlignment.Left, -1, 17, new Color(0.46f, 0.52f, 0.58f));
    }

    private static int AreaRank(string area)
    {
        int idx = Array.IndexOf(AreaOrder, area);
        return idx >= 0 ? idx : 99;
    }

    private void DrawRoom(Font font, string locationId, LocationDef loc, Rect2 rect)
    {
        // 注意：_current 与 _visited 存的都是 location id，不是显示名
        bool current = locationId == _current;
        bool visited = _visited.Contains(locationId);

        Color fill = current ? RoomCurrent : visited ? RoomVisited : RoomUnknown;
        Color text = visited || current ? TextOn : TextOff;
        Color border = current ? Accent : new Color(0.28f, 0.34f, 0.40f);

        DrawRect(rect, fill, true);
        DrawRect(rect, border, false, current ? 3f : 1.5f);
        DrawCentered(font, rect, visited || current ? loc.Name : "？", text, 20);

        if (!current) return;

        DrawString(font, new Vector2(rect.Position.X, rect.Position.Y - 8), "你在这里",
            HorizontalAlignment.Left, -1, 15, Accent);

        float dy = 14f;
        foreach (string who in _talkers.OrderBy(s => s))
        {
            var dot = new Vector2(rect.Position.X + rect.Size.X + 18, rect.Position.Y + dy);
            DrawCircle(dot, 5f, Npc);
            DrawString(font, new Vector2(dot.X + 12, dot.Y + 6), who,
                HorizontalAlignment.Left, -1, 16, Npc);
            dy += 22f;
        }
    }

    private void DrawCentered(Font font, Rect2 rect, string text, Color color, int size)
    {
        Vector2 measured = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pos = new Vector2(rect.Position.X + (rect.Size.X - measured.X) / 2f,
                              rect.Position.Y + rect.Size.Y / 2f + size * 0.36f);
        DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }
}
