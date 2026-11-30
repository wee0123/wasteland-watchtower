using System;
using System.Collections.Generic;
using Godot;

namespace Shouwang;

/// <summary>
/// 避难所平面图：按区域分组，标已探索 / 当前所在 / 未开启的门。
/// 纯代码绘制，不依赖美术资源；M 开关。
/// </summary>
public partial class MapPanel : Control
{
    private ChapterData? _chapter;
    private readonly HashSet<string> _visited = new();
    private string _current = "";
    private Flags? _flags;

    private static readonly Color BgDim = new(0f, 0f, 0f, 0.86f);
    private static readonly Color FrameLine = new(0.32f, 0.42f, 0.52f, 0.55f);
    private static readonly Color RoomVisited = new(0.18f, 0.24f, 0.30f, 1f);
    private static readonly Color RoomCurrent = new(0.30f, 0.42f, 0.28f, 1f);
    private static readonly Color RoomUnknown = new(0.11f, 0.12f, 0.14f, 1f);
    private static readonly Color TextOn = new(0.88f, 0.91f, 0.94f);
    private static readonly Color TextOff = new(0.40f, 0.44f, 0.48f);
    private static readonly Color Accent = new(0.80f, 0.74f, 0.48f);
    private static readonly Color LinkColor = new(0.45f, 0.55f, 0.65f, 0.8f);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 40;
    }

    public bool IsOpen => Visible;

    public void Configure(ChapterData chapter, HashSet<string> visited, string currentLocationId, Flags flags)
    {
        _chapter = chapter;
        _visited.Clear();
        _visited.UnionWith(visited);
        _current = currentLocationId ?? "";
        _flags = flags;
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

        var panel = new Rect2(220, 110, 1480, 860);
        DrawRect(panel, new Color(0.05f, 0.06f, 0.08f, 0.99f), true);
        DrawRect(panel, FrameLine, false, 2f);

        Font font = GetThemeDefaultFont();
        DrawString(font, new Vector2(260, 172), "避难所平面图", HorizontalAlignment.Left, -1, 34, TextOn);
        DrawString(font, new Vector2(260, 206), "M 关闭　亮点＝当前位置　灰＝未探索",
            HorizontalAlignment.Left, -1, 17, new Color(0.50f, 0.56f, 0.62f));

        // 一层
        DrawArea(font, new Rect2(260, 240, 900, 400), "一层（floor1）");
        DrawRoom(font, "loc-guardroom", new Rect2(300, 320, 170, 84), "保安室");
        DrawRoom(font, "loc-floor1", new Rect2(540, 320, 240, 84), "避难所一层");
        DrawRoom(font, "loc-meeting", new Rect2(540, 470, 170, 84), "会议室");
        DrawRoom(font, "loc-lounge", new Rect2(740, 470, 170, 84), "娱乐室");

        Link(new Vector2(470, 362), new Vector2(540, 362));
        Link(new Vector2(660, 404), new Vector2(660, 470));
        Link(new Vector2(770, 404), new Vector2(800, 470));

        // 大门：锁着 / 已开
        bool gateOpen = _flags?.GetBool("battery_resolved") ?? false;
        var gateRect = new Rect2(860, 320, 150, 84);
        DrawRect(gateRect, gateOpen ? RoomVisited : new Color(0.14f, 0.12f, 0.12f), true);
        DrawRect(gateRect, gateOpen ? Accent : new Color(0.45f, 0.35f, 0.32f), false, 2f);
        DrawCentered(font, gateRect, gateOpen ? "大门（已开）" : "大门（锁）",
            gateOpen ? TextOn : new Color(0.55f, 0.48f, 0.45f), 20);
        Link(new Vector2(780, 362), new Vector2(860, 362));

        // 地下一层
        DrawArea(font, new Rect2(260, 680, 560, 230), "地下一层（b1）");
        DrawRoom(font, "loc-b1", new Rect2(320, 770, 240, 84), "地下一层");
        DrawArrow(font, new Vector2(660, 640), new Vector2(660, 770), "楼梯");

        // 地下二层
        DrawArea(font, new Rect2(860, 680, 620, 230), "地下二层（b2）");
        DrawRoom(font, "loc-control", new Rect2(920, 770, 260, 84), "控制室");
        DrawArrow(font, new Vector2(820, 812), new Vector2(920, 812), "东部楼梯");
    }

    private void DrawArea(Font font, Rect2 rect, string title)
    {
        DrawRect(rect, new Color(0.08f, 0.09f, 0.11f, 0.9f), true);
        DrawRect(rect, FrameLine, false, 2f);
        DrawString(font, new Vector2(rect.Position.X + 18, rect.Position.Y + 32), title,
            HorizontalAlignment.Left, -1, 20, new Color(0.62f, 0.70f, 0.78f));
    }

    private void DrawRoom(Font font, string locationId, Rect2 rect, string label)
    {
        bool current = locationId == _current;
        bool visited = _visited.Contains(locationId);
        Color fill = current ? RoomCurrent : visited ? RoomVisited : RoomUnknown;
        Color text = visited || current ? TextOn : TextOff;
        Color border = current ? Accent : new Color(0.28f, 0.34f, 0.40f);

        DrawRect(rect, fill, true);
        DrawRect(rect, border, false, current ? 3f : 1.5f);
        DrawCentered(font, rect, visited || current ? label : "？", text, 20);

        if (current)
            DrawString(font, new Vector2(rect.Position.X, rect.Position.Y - 8), "你在处",
                HorizontalAlignment.Left, -1, 15, Accent);
    }

    private void Link(Vector2 a, Vector2 b)
    {
        DrawLine(a, b, LinkColor, 2f);
    }

    private void DrawArrow(Font font, Vector2 from, Vector2 to, string label)
    {
        DrawLine(from, to, LinkColor, 2f);
        float mx = (from.X + to.X) / 2f;
        float my = (from.Y + to.Y) / 2f;
        DrawString(font, new Vector2(mx - 40, my - 8), label, HorizontalAlignment.Left, -1, 16,
            new Color(0.50f, 0.58f, 0.66f));
    }

    private void DrawCentered(Font font, Rect2 rect, string text, Color color, int size)
    {
        Vector2 measured = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pos = new Vector2(rect.Position.X + (rect.Size.X - measured.X) / 2f,
                              rect.Position.Y + rect.Size.Y / 2f + size * 0.36f);
        DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }
}
