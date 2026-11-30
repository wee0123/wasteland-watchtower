using System;
using Godot;

namespace Shouwang;

/// <summary>
/// 调试控制台（` 开关）。文档 5.8 要求的 goto(nodeId) / flags() / setFlag(k,v)。
/// </summary>
public partial class DebugConsole : Control
{
    private LineEdit _input = null!;
    private RichTextLabel _log = null!;

    public event Action<string>? CommandSubmitted;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        ZIndex = 90;

        var panel = new Panel
        {
            Position = new Vector2(0, 560),
            Size = new Vector2(1920, 520),
            MouseFilter = MouseFilterEnum.Stop,
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0f, 0f, 0f, 0.88f), new Color(0.30f, 0.45f, 0.35f, 0.7f), 0));
        AddChild(panel);

        _log = new RichTextLabel
        {
            Position = new Vector2(24, 16),
            Size = new Vector2(1872, 440),
            ScrollActive = true,
        };
        _log.AddThemeFontSizeOverride("normal_font_size", 20);
        _log.AddThemeColorOverride("default_color", new Color(0.72f, 0.86f, 0.72f));
        panel.AddChild(_log);

        _input = new LineEdit
        {
            Position = new Vector2(24, 464),
            Size = new Vector2(1872, 44),
            PlaceholderText = "goto ch1-battery ｜ flags ｜ set battery_taken true ｜ help",
        };
        _input.AddThemeFontSizeOverride("font_size", 20);
        _input.TextSubmitted += OnSubmit;
        panel.AddChild(_input);

        Print("调试控制台。输入 help 查看命令。");
    }

    public void Toggle()
    {
        Visible = !Visible;
        if (Visible)
        {
            MoveToFront();
            _input.GrabFocus();
        }
    }

    public bool IsOpen => Visible;

    public void Print(string line)
    {
        _log.AppendText(line + "\n");
    }

    private void OnSubmit(string text)
    {
        _input.Clear();
        Print("> " + text);
        CommandSubmitted?.Invoke(text.Trim());
    }
}
