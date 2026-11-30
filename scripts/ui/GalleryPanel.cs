using System.Collections.Generic;
using Godot;

namespace Shouwang;

/// <summary>
/// 结局鉴赏：列出所有结局，已解锁显示标题，未解锁显示 ？？？。
/// 解锁记录在 user://gallery.json，重开游戏不会重置（策划第 12 条）。
/// </summary>
public partial class GalleryPanel : Control
{
    private const int Cols = 3;
    private const float CardW = 404f;
    private const float CardH = 132f;
    private const float GapX = 22f;
    private const float GapY = 18f;

    private Control _grid = null!;
    private Label _summary = null!;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 70;

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.86f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(dim);

        var panel = new Panel
        {
            Position = new Vector2(240, 90),
            Size = new Vector2(1440, 900),
            MouseFilter = MouseFilterEnum.Stop,
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.05f, 0.06f, 0.08f, 0.99f), new Color(0.45f, 0.58f, 0.70f, 0.7f), 8));
        AddChild(panel);

        var title = new Label { Text = "结局鉴赏", Position = new Vector2(48, 34) };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.AddThemeColorOverride("font_color", new Color(0.92f, 0.89f, 0.76f));
        panel.AddChild(title);

        _summary = new Label { Text = "", Position = new Vector2(48, 84) };
        _summary.AddThemeFontSizeOverride("font_size", 17);
        _summary.AddThemeColorOverride("font_color", new Color(0.52f, 0.59f, 0.66f));
        panel.AddChild(_summary);

        _grid = new Control { Position = new Vector2(48, 130), MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(_grid);

        var close = new Button
        {
            Text = "返回",
            Position = new Vector2(1190, 810),
            Size = new Vector2(200, 54),
            FocusMode = FocusModeEnum.None,
        };
        close.AddThemeFontSizeOverride("font_size", 20);
        close.Pressed += Close;
        panel.AddChild(close);
    }

    public bool IsOpen => Visible;

    public void Open()
    {
        Rebuild();
        Visible = true;
        MoveToFront();
    }

    public void Close() => Visible = false;

    private static List<(string id, string title)> LoadEndings()
    {
        var res = new List<(string, string)>();
        var seen = new HashSet<string>();
        foreach (string file in new[] { "chap-1-shelter", "chap-2-tower" })
        {
            ChapterData data;
            try { data = ChapterData.Load($"res://data/chapters/{file}.json"); }
            catch { continue; }

            foreach (NodeDef n in data.Nodes)
            {
                if (n.Type != "ending") continue;
                if (string.IsNullOrEmpty(n.Ending)) continue;
                if (!string.IsNullOrEmpty(n.NextChapter)) continue;   // 章末衔接不算结局
                if (!seen.Add(n.Ending)) continue;                    // 同一结局跨章只算一条
                res.Add((n.Ending, n.Title));
            }
        }
        return res;
    }

    private void Rebuild()
    {
        foreach (Node child in _grid.GetChildren())
        {
            _grid.RemoveChild(child);
            child.QueueFree();
        }

        List<(string id, string title)> all = LoadEndings();
        int unlocked = 0;

        for (int i = 0; i < all.Count; i++)
        {
            (string id, string title) = all[i];
            bool got = GalleryStore.IsUnlocked(id);
            if (got) unlocked++;

            int col = i % Cols;
            int row = i / Cols;
            var pos = new Vector2(col * (CardW + GapX), row * (CardH + GapY));

            var card = new Panel
            {
                Position = pos,
                Size = new Vector2(CardW, CardH),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            card.AddThemeStyleboxOverride("panel", UiTheme.Panel(
                got ? new Color(0.13f, 0.16f, 0.20f, 1f) : new Color(0.08f, 0.09f, 0.11f, 1f),
                got ? new Color(0.80f, 0.68f, 0.38f, 0.9f) : new Color(0.22f, 0.25f, 0.29f),
                6));

            var idx = new Label
            {
                Text = $"NO.{i + 1:00}",
                Position = new Vector2(20, 18),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            idx.AddThemeFontSizeOverride("font_size", 15);
            idx.AddThemeColorOverride("font_color",
                got ? new Color(0.72f, 0.62f, 0.38f) : new Color(0.30f, 0.33f, 0.37f));
            card.AddChild(idx);

            var name = new Label
            {
                Text = got ? title : "？？？",
                Position = new Vector2(20, 46),
                Size = new Vector2(CardW - 40, 40),
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true,
            };
            name.AddThemeFontSizeOverride("font_size", 23);
            name.AddThemeColorOverride("font_color",
                got ? new Color(0.92f, 0.90f, 0.84f) : new Color(0.34f, 0.37f, 0.41f));
            card.AddChild(name);

            var state = new Label
            {
                Text = got ? "已解锁" : "未达成",
                Position = new Vector2(20, 92),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            state.AddThemeFontSizeOverride("font_size", 16);
            state.AddThemeColorOverride("font_color",
                got ? new Color(0.50f, 0.72f, 0.55f) : new Color(0.36f, 0.39f, 0.43f));
            card.AddChild(state);

            _grid.AddChild(card);
        }

        _summary.Text = $"已解锁 {unlocked} / {all.Count}　·　解锁记录与存档分开保存，重新开始不会丢失";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event.IsActionPressed("ui_cancel"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }
}
