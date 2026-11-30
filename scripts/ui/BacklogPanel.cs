using System.Collections.Generic;
using Godot;

namespace Shouwang;

/// <summary>对话历史回看（Tab 开关）。</summary>
public partial class BacklogPanel : Control
{
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private readonly List<string> _history = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 50;

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.82f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
        };
        AddChild(dim);

        var panel = new Panel
        {
            Position = new Vector2(220, 120),
            Size = new Vector2(1480, 840),
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.05f, 0.06f, 0.08f, 0.98f), new Color(0.40f, 0.55f, 0.70f, 0.6f), 8));
        AddChild(panel);

        var title = new Label { Text = "对话历史（Tab 关闭）", Position = new Vector2(40, 22) };
        title.AddThemeFontSizeOverride("font_size", 28);
        title.AddThemeColorOverride("font_color", new Color(0.85f, 0.88f, 0.92f));
        panel.AddChild(title);

        _scroll = new ScrollContainer
        {
            Position = new Vector2(40, 80),
            Size = new Vector2(1400, 730),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        panel.AddChild(_scroll);

        _list = new VBoxContainer { CustomMinimumSize = new Vector2(1380, 0) };
        _list.AddThemeConstantOverride("separation", 14);
        _scroll.AddChild(_list);
    }

    public void Add(string speaker, string text)
    {
        string line = string.IsNullOrEmpty(speaker) ? text : $"【{speaker}】{text}";
        _history.Add(line);

        var label = new Label
        {
            Text = line,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(1360, 0),
        };
        label.AddThemeFontSizeOverride("font_size", 22);
        label.AddThemeColorOverride("font_color",
            string.IsNullOrEmpty(speaker) ? new Color(0.78f, 0.82f, 0.88f) : new Color(0.90f, 0.85f, 0.68f));
        _list.AddChild(label);

        if (_history.Count > 300)
        {
            _history.RemoveAt(0);
            Node first = _list.GetChild(0);
            _list.RemoveChild(first);
            first.QueueFree();
        }
    }

    public void Toggle()
    {
        Visible = !Visible;
        if (Visible)
        {
            MoveToFront();
            CallDeferred(nameof(ScrollToBottom));
        }
    }

    private void ScrollToBottom()
    {
        _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
    }
}
