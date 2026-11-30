using Godot;

namespace Shouwang;

/// <summary>物品入包提示：屏幕中心偏上浮现，停留后淡出（策划第 10 条）。</summary>
public partial class ToastLayer : Control
{
    private VBoxContainer _box = null!;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 55;

        // 右侧被对话面板占着，提示条居中在左半屏，避免压到面板
        var holder = new CenterContainer
        {
            Position = new Vector2(0, 190),
            Size = new Vector2(1120, 70),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(holder);

        _box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _box.AddThemeConstantOverride("separation", 10);
        holder.AddChild(_box);
    }

    public void ShowToast(string text)
    {
        var panel = new Panel
        {
            CustomMinimumSize = new Vector2(640, 66),
            Modulate = new Color(1, 1, 1, 0),
            Scale = new Vector2(0.96f, 0.96f),
            PivotOffset = new Vector2(320, 33),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.08f, 0.10f, 0.12f, 0.96f), new Color(0.86f, 0.72f, 0.40f, 0.9f), 6));

        var label = new Label
        {
            Text = text,
            Position = new Vector2(0, 0),
            Size = new Vector2(640, 66),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 24);
        label.AddThemeColorOverride("font_color", new Color(0.94f, 0.89f, 0.72f));
        panel.AddChild(label);

        _box.AddChild(panel);

        Tween t = CreateTween();
        t.SetParallel(true);
        t.TweenProperty(panel, "modulate:a", 1f, 0.16f);
        t.TweenProperty(panel, "scale", Vector2.One, 0.16f);
        t.SetParallel(false);
        t.TweenInterval(1.5f);
        t.TweenProperty(panel, "modulate:a", 0f, 0.45f);
        t.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(panel))
            {
                _box.RemoveChild(panel);
                panel.QueueFree();
            }
        }));
    }

    public void Clear()
    {
        foreach (Node child in _box.GetChildren())
        {
            _box.RemoveChild(child);
            child.QueueFree();
        }
    }
}
