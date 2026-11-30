using System;
using Godot;

namespace Shouwang;

/// <summary>不可逆操作的二次确认。</summary>
public partial class ConfirmPanel : Control
{
    private Label _title = null!;
    private Label _body = null!;
    private Action? _onOk;
    private Action? _onCancel;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        ZIndex = 80;

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.78f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(dim);

        var panel = new Panel
        {
            Position = new Vector2(520, 360),
            Size = new Vector2(880, 340),
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.08f, 0.09f, 0.11f, 0.99f), new Color(0.55f, 0.45f, 0.35f, 0.8f), 8));
        AddChild(panel);

        _title = new Label { Text = "", Position = new Vector2(44, 34) };
        _title.AddThemeFontSizeOverride("font_size", 28);
        _title.AddThemeColorOverride("font_color", new Color(0.92f, 0.86f, 0.70f));
        panel.AddChild(_title);

        _body = new Label
        {
            Text = "",
            Position = new Vector2(44, 90),
            Size = new Vector2(792, 130),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _body.AddThemeFontSizeOverride("font_size", 22);
        _body.AddThemeColorOverride("font_color", new Color(0.85f, 0.88f, 0.92f));
        panel.AddChild(_body);

        var row = new HBoxContainer
        {
            Position = new Vector2(44, 246),
            Size = new Vector2(792, 60),
        };
        row.AddThemeConstantOverride("separation", 24);
        row.Alignment = BoxContainer.AlignmentMode.End;

        var cancel = new Button
        {
            Text = "再想想",
            CustomMinimumSize = new Vector2(200, 56),
            FocusMode = FocusModeEnum.None,
        };
        cancel.AddThemeFontSizeOverride("font_size", 22);
        cancel.Pressed += () => Finish(false);
        row.AddChild(cancel);

        var ok = new Button
        {
            Text = "确定",
            CustomMinimumSize = new Vector2(200, 56),
            FocusMode = FocusModeEnum.None,
        };
        ok.AddThemeFontSizeOverride("font_size", 22);
        ok.Pressed += () => Finish(true);
        row.AddChild(ok);

        panel.AddChild(row);
    }

    public bool IsOpen => Visible;

    public void Ask(string title, string body, Action onOk, Action? onCancel = null)
    {
        _title.Text = title;
        _body.Text = body;
        _onOk = onOk;
        _onCancel = onCancel;
        Visible = true;
        MoveToFront();
    }

    private void Finish(bool accepted)
    {
        Visible = false;
        Action? cb = accepted ? _onOk : _onCancel;
        _onOk = null;
        _onCancel = null;
        cb?.Invoke();
    }

    /// <summary>代码关闭（不触发任何回调），调试与批量截图用。</summary>
    public void Close()
    {
        Visible = false;
        _onOk = null;
        _onCancel = null;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event.IsActionPressed("ui_cancel"))
        {
            Finish(false);
            GetViewport().SetInputAsHandled();
        }
    }
}
