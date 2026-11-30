using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 对话框：逐字显示（标点停顿）、点击跳过 / 翻页、页末出选项。
/// 支持旁白与角色名，每显示一页回吐一次给历史记录。
/// </summary>
public partial class StoryBox : Control
{
    private const float BaseDelay = 0.028f;
    private const float PauseDelay = 0.14f;
    private const string PauseChars = "，。！？；：、…—（）《》「」“”";

    private RichTextLabel _text = null!;
    private Label _speaker = null!;
    private Panel _plate = null!;
    private Label _hint = null!;
    private VBoxContainer _choiceBox = null!;
    private Button _catcher = null!;

    private readonly List<(string speaker, string text)> _pages = new();
    private List<OptionDef>? _options;
    private Action? _onDone;
    private Action<string>? _onPick;
    private int _index;
    private string _current = "";
    private float _timer;
    private float _delay = BaseDelay;
    private int _revealed;
    private bool _typing;
    private bool _optionsShown;

    /// <summary>回吐历史记录用。</summary>
    public event Action<string, string>? LineShown;

    public bool IsBusy => Visible;

    /// <summary>调试用：确认点击接收器真的铺满了屏幕。</summary>
    public Vector2 CatcherSize => _catcher.Size;

    public override void _Ready()
    {
        // 设计空间固定 1920×1080：给死尺寸，避免锚点算出 0 尺寸导致点击失效
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;

        _catcher = new Button
        {
            Flat = true,
            FocusMode = FocusModeEnum.None,
            MouseFilter = MouseFilterEnum.Stop,
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
        };
        _catcher.Modulate = new Color(1, 1, 1, 0);
        _catcher.Pressed += Advance;
        AddChild(_catcher);

        var panel = new Panel
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(80, 676),
            Size = new Vector2(1760, 336),
        };
        panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.04f, 0.05f, 0.07f, 0.92f), new Color(0.45f, 0.62f, 0.78f, 0.55f), 6));
        AddChild(panel);

        _speaker = new Label
        {
            Position = new Vector2(56, 640),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _speaker.AddThemeFontSizeOverride("font_size", 26);
        _speaker.AddThemeColorOverride("font_color", new Color(0.88f, 0.78f, 0.52f));
        AddChild(_speaker);

        var plate = new Panel
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(40, 630),
            Size = new Vector2(300, 52),
            Visible = false,
        };
        plate.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.06f, 0.07f, 0.09f, 0.95f), new Color(0.45f, 0.62f, 0.78f, 0.45f), 4));
        AddChild(plate);
        _plate = plate;
        MoveChild(_speaker, plate.GetIndex() + 1);

        _text = new RichTextLabel
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(28, 24),
            Size = new Vector2(1704, 250),
            ScrollActive = false,
            FitContent = false,
        };
        _text.AddThemeFontSizeOverride("normal_font_size", 30);
        _text.AddThemeColorOverride("default_color", new Color(0.93f, 0.94f, 0.96f));
        _text.AddThemeConstantOverride("line_separation", 12);
        panel.AddChild(_text);

        _hint = new Label
        {
            Text = "点击继续  ▸",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(1560, 286),
        };
        _hint.AddThemeFontSizeOverride("font_size", 18);
        _hint.AddThemeColorOverride("font_color", new Color(0.55f, 0.68f, 0.80f));
        _hint.Visible = false;
        panel.AddChild(_hint);

        _choiceBox = new VBoxContainer
        {
            Position = new Vector2(530, 280),
            Size = new Vector2(860, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _choiceBox.AddThemeConstantOverride("separation", 12);
        _choiceBox.Visible = false;
        AddChild(_choiceBox);
    }

    public void ShowText(string title, IEnumerable<string> pages, Action onDone)
    {
        var list = new List<(string, string)>();
        foreach (string p in pages)
            if (!string.IsNullOrWhiteSpace(p)) list.Add(("", p));
        Start(list, null, null, onDone);
    }

    public void ShowDialogue(IEnumerable<LineDef> lines, Func<string, string> nameOf, Action onDone)
    {
        var list = new List<(string, string)>();
        foreach (LineDef l in lines)
            if (!string.IsNullOrWhiteSpace(l.Text)) list.Add((nameOf(l.Char), l.Text));
        Start(list, null, null, onDone);
    }

    public void ShowOptions(string title, List<OptionDef> options, Action<string> onPick, Action? onDone = null)
    {
        var list = string.IsNullOrWhiteSpace(title)
            ? new List<(string, string)>()
            : new List<(string, string)> { ("", title) };
        Start(list, options, onPick, onDone ?? (() => { }));
    }

    private void Start(List<(string, string)> pages, List<OptionDef>? options,
                       Action<string>? onPick, Action onDone)
    {
        _pages.Clear();
        _pages.AddRange(pages);
        _options = options;
        _onPick = onPick;
        _onDone = onDone;
        _index = 0;
        _optionsShown = false;
        ClearChoices();
        Visible = true;

        if (_pages.Count == 0)
        {
            if (_options is { Count: > 0 }) ShowChoices();
            else Finish();
            return;
        }
        ShowPage(_pages[0]);
    }

    private void ShowPage((string speaker, string text) page)
    {
        _speaker.Text = string.IsNullOrEmpty(page.speaker) ? "" : $"【{page.speaker}】";
        _speaker.Visible = !string.IsNullOrEmpty(page.speaker);
        _plate.Visible = _speaker.Visible;
        _current = page.text;
        _revealed = 0;
        _typing = _current.Length > 0;
        _timer = 0;
        _delay = BaseDelay;
        _text.Text = _current;
        _text.VisibleCharacters = 0;
        _hint.Visible = false;
        LineShown?.Invoke(page.speaker, page.text);
        if (!_typing)
        {
            _text.VisibleCharacters = -1;
            _hint.Visible = true;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible || !_typing) return;
        _timer += (float)delta;
        int guard = 0;
        while (_typing && _timer >= _delay && guard++ < 4096)
        {
            _timer -= _delay;
            _revealed++;
            if (_revealed >= _current.Length)
            {
                _revealed = _current.Length;
                _typing = false;
                _text.VisibleCharacters = -1;
                _hint.Visible = true;
                break;
            }
            _text.VisibleCharacters = _revealed;
            char c = _current[_revealed - 1];
            _delay = BaseDelay + (PauseChars.Contains(c) ? PauseDelay : 0f);
        }
    }

    private void Advance()
    {
        if (!Visible) return;

        if (_typing)
        {
            _typing = false;
            _revealed = _current.Length;
            _text.VisibleCharacters = -1;
            _hint.Visible = true;
            return;
        }

        if (_index + 1 < _pages.Count)
        {
            _index++;
            ShowPage(_pages[_index]);
            return;
        }

        if (_options is { Count: > 0 } && !_optionsShown)
        {
            ShowChoices();
            return;
        }
        if (_options is { Count: > 0 } && _optionsShown) return;

        Finish();
    }

    private void ShowChoices()
    {
        _optionsShown = true;
        _hint.Visible = false;
        _choiceBox.Visible = true;

        foreach (OptionDef opt in _options!)
        {
            var btn = new Button
            {
                Text = opt.Text,
                CustomMinimumSize = new Vector2(860, 60),
                Alignment = HorizontalAlignment.Left,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.None,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            btn.AddThemeFontSizeOverride("font_size", 22);
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.10f, 0.13f, 0.17f, 0.94f),
                BorderColor = new Color(0.38f, 0.55f, 0.70f, 0.60f),
            };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(4);
            style.SetContentMarginAll(16);
            btn.AddThemeStyleboxOverride("normal", style);

            string id = opt.Id;
            btn.Pressed += () =>
            {
                Close();
                _onPick?.Invoke(id);
            };
            _choiceBox.AddChild(btn);
        }
    }

    private void Finish()
    {
        Action done = _onDone ?? (() => { });
        Close();
        done();
    }

    public void Close()
    {
        Visible = false;
        _typing = false;
        _pages.Clear();
        _options = null;
        _onPick = null;
        _onDone = null;
        ClearChoices();
    }

    private void ClearChoices()
    {
        _choiceBox.Visible = false;
        foreach (Node child in _choiceBox.GetChildren())
        {
            _choiceBox.RemoveChild(child);
            child.QueueFree();
        }
    }
}
