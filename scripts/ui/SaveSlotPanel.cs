using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>三槽存档界面：存档模式只允许槽 1/2，读档模式三个都能读（策划第 11 条）。</summary>
public partial class SaveSlotPanel : Control
{
    private Panel _panel = null!;
    private VBoxContainer _rows = null!;
    private Label _title = null!;

    private bool _saveMode;
    private Action<int>? _onPick;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 70;

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.80f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(dim);

        _panel = new Panel
        {
            Position = new Vector2(460, 260),
            Size = new Vector2(1000, 560),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.06f, 0.07f, 0.09f, 0.99f), new Color(0.45f, 0.58f, 0.70f, 0.7f), 8));
        AddChild(_panel);

        _title = new Label { Text = "读取存档", Position = new Vector2(44, 30) };
        _title.AddThemeFontSizeOverride("font_size", 32);
        _title.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.95f));
        _panel.AddChild(_title);

        var sub = new Label
        {
            Text = "槽 1 为自动存档（进入检查点时自动写入）；槽 2、3 手动存",
            Position = new Vector2(44, 76),
        };
        sub.AddThemeFontSizeOverride("font_size", 16);
        sub.AddThemeColorOverride("font_color", new Color(0.50f, 0.56f, 0.62f));
        _panel.AddChild(sub);

        _rows = new VBoxContainer
        {
            Position = new Vector2(44, 116),
            Size = new Vector2(912, 360),
        };
        _rows.AddThemeConstantOverride("separation", 14);
        _panel.AddChild(_rows);

        var close = new Button
        {
            Text = "返回",
            Position = new Vector2(756, 480),
            Size = new Vector2(200, 52),
            FocusMode = FocusModeEnum.None,
        };
        close.AddThemeFontSizeOverride("font_size", 20);
        close.Pressed += Close;
        _panel.AddChild(close);
    }

    public bool IsOpen => Visible;

    public void Open(bool saveMode, Action<int> onPick)
    {
        _saveMode = saveMode;
        _onPick = onPick;
        _title.Text = saveMode ? "存档" : "读取存档";
        Rebuild();
        Visible = true;
        MoveToFront();
    }

    private void Rebuild()
    {
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        for (int slot = 0; slot < SaveManager.SlotCount; slot++)
        {
            int s = slot;
            bool exists = SaveManager.Exists(s);
            bool isAuto = s == SaveManager.AutoSlot;
            bool usable = _saveMode ? !isAuto : exists;

            var row = new Panel { CustomMinimumSize = new Vector2(912, 104), MouseFilter = MouseFilterEnum.Stop };
            row.AddThemeStyleboxOverride("panel",
                UiTheme.Panel(new Color(0.10f, 0.12f, 0.15f, 1f), new Color(0.30f, 0.37f, 0.44f, 0.8f), 6));
            _rows.AddChild(row);

            var name = new Label
            {
                Text = SaveManager.SlotName(s),
                Position = new Vector2(24, 20),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            name.AddThemeFontSizeOverride("font_size", 22);
            name.AddThemeColorOverride("font_color",
                new Color(0.88f, 0.91f, 0.94f));
            row.AddChild(name);

            var desc = new Label
            {
                Text = exists ? SaveManager.Describe(s) : "空",
                Position = new Vector2(24, 56),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            desc.AddThemeFontSizeOverride("font_size", 16);
            desc.AddThemeColorOverride("font_color",
                exists ? new Color(0.58f, 0.65f, 0.72f) : new Color(0.40f, 0.44f, 0.48f));
            row.AddChild(desc);

            var btn = new Button
            {
                Text = _saveMode ? (exists ? "覆盖" : "存入") : "读取",
                Position = new Vector2(740, 24),
                Size = new Vector2(150, 56),
                FocusMode = FocusModeEnum.None,
                Disabled = !usable,
            };
            btn.AddThemeFontSizeOverride("font_size", 19);
            btn.Pressed += () =>
            {
                Close();
                _onPick?.Invoke(s);
            };
            row.AddChild(btn);
        }
    }

    public void Close()
    {
        Visible = false;
        _onPick = null;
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
