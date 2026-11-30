using System;
using Godot;

namespace Shouwang;

/// <summary>
/// 转场层：淡出 / 黑屏停留 / 淡入。
/// 用法：FadeThrough(中间动作) —— 先压到全黑，执行切换，再揭开。
/// </summary>
public partial class TransitionLayer : Control
{
    private ColorRect _black = null!;
    private Label _caption = null!;
    private Tween? _tween;

    /// <summary>调试时打印转场完成，便于无头验证。</summary>
    public static bool Verbose;

    /// <summary>打断正在跑的转场，避免上一个 tween 把新的覆盖掉。</summary>
    private void KillTween()
    {
        if (_tween != null && _tween.IsValid()) _tween.Kill();
        _tween = null;
    }

    public override void _Ready()
    {
        // 设计空间固定 1920×1080，直接给死尺寸，避免锚点算出 0 尺寸
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        ZIndex = 60;

        _black = new ColorRect
        {
            Color = new Color(0, 0, 0, 0),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(_black);

        _caption = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector2(0, 470),
            Size = new Vector2(1920, 140),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _caption.AddThemeFontSizeOverride("font_size", 30);
        _caption.AddThemeColorOverride("font_color", new Color(0.72f, 0.70f, 0.62f, 0.95f));
        AddChild(_caption);
    }

    public bool IsRunning { get; private set; }

    /// <summary>压黑 → 执行 middle → 揭开。hold 为全黑停留秒数。</summary>
    public void FadeThrough(Action? middle, float outTime = 0.18f, float inTime = 0.26f,
                            float hold = 0f, string caption = "")
    {
        IsRunning = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        _black.Color = new Color(0, 0, 0, 0);
        _caption.Text = caption;
        _caption.Visible = !string.IsNullOrEmpty(caption);

        KillTween();
        Tween tween = CreateTween();
        _tween = tween;
        tween.TweenProperty(_black, "color:a", 1f, outTime);
        if (hold > 0f) tween.TweenInterval(hold);
        tween.TweenCallback(Callable.From(() =>
        {
            middle?.Invoke();
        }));
        tween.TweenProperty(_black, "color:a", 0f, inTime);
        tween.TweenCallback(Callable.From(() =>
        {
            _caption.Visible = false;
            Visible = false;
            MouseFilter = MouseFilterEnum.Ignore;
            IsRunning = false;
            if (Verbose) GD.Print($"[transition] 完成 hold={hold:F1}s cap=\"{caption}\"");
        }));
    }

    /// <summary>从全黑揭开（开场用）。</summary>
    public void FadeIn(float time = 0.5f)
    {
        IsRunning = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        _black.Color = new Color(0, 0, 0, 1);
        _caption.Visible = false;

        KillTween();
        Tween tween = CreateTween();
        _tween = tween;
        tween.TweenProperty(_black, "color:a", 0f, time);
        tween.TweenCallback(Callable.From(() =>
        {
            Visible = false;
            MouseFilter = MouseFilterEnum.Ignore;
            IsRunning = false;
        }));
    }

    /// <summary>强制压黑并停住（调试 / 章节结束用）。</summary>
    public void ShowBlack(string caption = "")
    {
        KillTween();
        IsRunning = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        _black.Color = new Color(0, 0, 0, 1);
        _caption.Text = caption;
        _caption.Visible = !string.IsNullOrEmpty(caption);
    }

    public void Clear()
    {
        KillTween();
        IsRunning = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        _black.Color = new Color(0, 0, 0, 0);
        _caption.Visible = false;
    }
}
