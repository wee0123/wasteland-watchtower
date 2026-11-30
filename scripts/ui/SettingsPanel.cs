using System;
using Godot;

namespace Shouwang;

/// <summary>设置覆盖层：主音量 + 全屏。打开时暂停游戏树。</summary>
public partial class SettingsPanel : Control
{
    private HSlider _volume = null!;
    private Label _volumeValue = null!;
    private CheckButton _fullscreen = null!;
    private bool _syncing;

    public event Action? Closed;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        ZIndex = 100;

        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.72f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        dim.MouseFilter = MouseFilterEnum.Stop;
        AddChild(dim);

        var panel = new Panel
        {
            Position = new Vector2(580, 320),
            Size = new Vector2(760, 440),
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.08f, 0.09f, 0.11f, 0.98f), new Color(0.36f, 0.46f, 0.58f, 0.7f), 8));
        AddChild(panel);

        var title = new Label
        {
            Text = "设置",
            Position = new Vector2(40, 24),
        };
        title.AddThemeFontSizeOverride("font_size", 32);
        title.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.95f));
        panel.AddChild(title);

        // 主音量
        var volRow = new HBoxContainer
        {
            Position = new Vector2(40, 110),
            Size = new Vector2(680, 48),
        };
        volRow.AddThemeConstantOverride("separation", 20);

        var volLabel = new Label
        {
            Text = "主音量",
            CustomMinimumSize = new Vector2(140, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        volLabel.AddThemeFontSizeOverride("font_size", 22);
        volRow.AddChild(volLabel);

        _volume = new HSlider
        {
            MinValue = 0,
            MaxValue = 100,
            Step = 1,
            CustomMinimumSize = new Vector2(400, 32),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None,
        };
        volRow.AddChild(_volume);

        _volumeValue = new Label
        {
            CustomMinimumSize = new Vector2(80, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _volumeValue.AddThemeFontSizeOverride("font_size", 20);
        _volumeValue.AddThemeColorOverride("font_color", new Color(0.60f, 0.66f, 0.72f));
        volRow.AddChild(_volumeValue);
        panel.AddChild(volRow);

        // 全屏
        var fsRow = new HBoxContainer
        {
            Position = new Vector2(40, 190),
            Size = new Vector2(680, 48),
        };
        fsRow.AddThemeConstantOverride("separation", 20);

        var fsLabel = new Label
        {
            Text = "全屏",
            CustomMinimumSize = new Vector2(140, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        fsLabel.AddThemeFontSizeOverride("font_size", 22);
        fsRow.AddChild(fsLabel);

        _fullscreen = new CheckButton
        {
            Text = "开启全屏",
            FocusMode = FocusModeEnum.None,
        };
        _fullscreen.AddThemeFontSizeOverride("font_size", 20);
        fsRow.AddChild(_fullscreen);
        panel.AddChild(fsRow);

        var hint = new Label
        {
            Text = "改动即时生效，并自动保存。",
            Position = new Vector2(40, 262),
        };
        hint.AddThemeFontSizeOverride("font_size", 16);
        hint.AddThemeColorOverride("font_color", new Color(0.45f, 0.50f, 0.56f));
        panel.AddChild(hint);

        var close = new Button
        {
            Text = "关闭",
            Position = new Vector2(280, 330),
            Size = new Vector2(200, 54),
            FocusMode = FocusModeEnum.None,
        };
        close.AddThemeFontSizeOverride("font_size", 22);
        close.Pressed += Close;
        panel.AddChild(close);

        _volume.ValueChanged += OnVolumeChanged;
        _fullscreen.Toggled += OnFullscreenToggled;

        SyncFromStore();
    }

    private void SyncFromStore()
    {
        _syncing = true;
        _volume.Value = Math.Round(SettingsStore.Data.Volume * 100);
        _volumeValue.Text = $"{(int)_volume.Value}%";
        _fullscreen.ButtonPressed = SettingsStore.Data.Fullscreen;
        _syncing = false;
    }

    private void OnVolumeChanged(double value)
    {
        _volumeValue.Text = $"{(int)value}%";
        if (_syncing) return;
        SettingsStore.SetVolume((float)(value / 100.0));
    }

    private void OnFullscreenToggled(bool on)
    {
        if (_syncing) return;
        SettingsStore.SetFullscreen(on);
    }

    public void Open()
    {
        SyncFromStore();
        Visible = true;
        GetTree().Paused = true;
    }

    public void Close()
    {
        Visible = false;
        GetTree().Paused = false;
        Closed?.Invoke();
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
