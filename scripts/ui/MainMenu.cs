using System;
using Godot;

namespace Shouwang;

/// <summary>
/// 主界面：标题 + 四个按钮。
/// 动效与进度行目前只留接口，不启用（<see cref="DecorLayer"/> 为空 Control）。
/// </summary>
public partial class MainMenu : Control
{
    private const float DesignW = 1920f;

    private Label _title = null!;
    private Label _progress = null!;
    private Button _continue = null!;

    /// <summary>预留给背景图 / 粒子 / 标题动效。</summary>
    public Control DecorLayer { get; private set; } = null!;

    public event Action? NewGameRequested;
    public event Action? ContinueRequested;
    public event Action? SettingsRequested;
    public event Action? GalleryRequested;
    public event Action? QuitRequested;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bg = new ColorRect { Color = new Color(0.055f, 0.065f, 0.085f) };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bg.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(bg);

        DecorLayer = new Control { Name = "DecorLayer", MouseFilter = MouseFilterEnum.Ignore };
        DecorLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(DecorLayer);

        _title = new Label
        {
            Text = "废土守望者",
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 250),
            Size = new Vector2(DesignW, 130),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _title.AddThemeFontSizeOverride("font_size", 92);
        _title.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.95f));
        AddChild(_title);

        var subtitle = new Label
        {
            Text = "守望 · C-18",
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 392),
            Size = new Vector2(DesignW, 40),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        subtitle.AddThemeFontSizeOverride("font_size", 24);
        subtitle.AddThemeColorOverride("font_color", new Color(0.48f, 0.58f, 0.68f));
        AddChild(subtitle);

        var box = new VBoxContainer
        {
            Position = new Vector2((DesignW - 340) / 2f, 510),
            Size = new Vector2(340, 0),
        };
        box.AddThemeConstantOverride("separation", 14);
        AddChild(box);

        box.AddChild(MakeButton("开始新的守望", () => NewGameRequested?.Invoke()));

        _continue = MakeButton("继续守望", () => ContinueRequested?.Invoke());
        _continue.Disabled = !SaveManager.AnyExists();
        box.AddChild(_continue);

        box.AddChild(MakeButton("结局鉴赏", () => GalleryRequested?.Invoke()));
        box.AddChild(MakeButton("设置", () => SettingsRequested?.Invoke()));
        box.AddChild(MakeButton("退出", () => QuitRequested?.Invoke()));

        _progress = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 870),
            Size = new Vector2(DesignW, 32),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _progress.AddThemeFontSizeOverride("font_size", 18);
        _progress.AddThemeColorOverride("font_color", new Color(0.42f, 0.50f, 0.58f));
        _progress.Visible = false;
        AddChild(_progress);
    }

    private static Button MakeButton(string text, Action onPressed)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(340, 58),
            FocusMode = FocusModeEnum.None,
        };
        btn.AddThemeFontSizeOverride("font_size", 24);
        btn.Pressed += onPressed;
        return btn;
    }

    /// <summary>进度行接口：传空串即隐藏。目前不接任何内容。</summary>
    public void SetProgressLine(string text)
    {
        _progress.Text = text ?? "";
        _progress.Visible = !string.IsNullOrWhiteSpace(text);
    }

    public void RefreshContinueState() => _continue.Disabled = !SaveManager.AnyExists();

    /// <summary>动效入口：现在只做标题淡入，将来可换成标题位移 / 背景粒子。</summary>
    public void PlayIntroAnimation()
    {
        _title.Modulate = new Color(1, 1, 1, 0);
        Tween tween = CreateTween();
        tween.TweenProperty(_title, "modulate:a", 1.0f, 0.45f);
    }
}
