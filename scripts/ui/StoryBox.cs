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
    private Panel _panel = null!;
    private Panel _portrait = null!;
    private ColorRect _portraitBlock = null!;
    private Label _portraitInitial = null!;
    private Label _portraitName = null!;

    private readonly List<(string speaker, string text)> _pages = new();
    private List<OptionEntry>? _options;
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

        _panel = new Panel
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(80, 676),
            Size = new Vector2(1760, 336),
        };
        _panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.04f, 0.05f, 0.07f, 0.92f), new Color(0.45f, 0.62f, 0.78f, 0.55f), 6));
        AddChild(_panel);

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
        _panel.AddChild(_text);

        _hint = new Label
        {
            Text = "点击继续  ▸",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(1560, 286),
        };
        _hint.AddThemeFontSizeOverride("font_size", 18);
        _hint.AddThemeColorOverride("font_color", new Color(0.55f, 0.68f, 0.80f));
        _hint.Visible = false;
        _panel.AddChild(_hint);

        _choiceBox = new VBoxContainer
        {
            Position = new Vector2(530, 280),
            Size = new Vector2(860, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _choiceBox.AddThemeConstantOverride("separation", 12);
        _choiceBox.Visible = false;
        AddChild(_choiceBox);

        BuildPortrait();
    }

    /// <summary>右侧立绘占位（策划第 8 条：极乐迪斯科式布局，美术未到位先用色块）。</summary>
    private void BuildPortrait()
    {
        _portrait = new Panel
        {
            Position = new Vector2(1320, 168),
            Size = new Vector2(520, 476),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        _portrait.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.05f, 0.06f, 0.08f, 0.92f), new Color(0.42f, 0.52f, 0.64f, 0.55f), 6));
        AddChild(_portrait);

        _portraitBlock = new ColorRect
        {
            Position = new Vector2(20, 20),
            Size = new Vector2(480, 350),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portrait.AddChild(_portraitBlock);

        _portraitInitial = new Label
        {
            Position = new Vector2(20, 20),
            Size = new Vector2(480, 350),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portraitInitial.AddThemeFontSizeOverride("font_size", 96);
        _portraitInitial.AddThemeColorOverride("font_color", new Color(0.06f, 0.07f, 0.09f, 0.85f));
        _portrait.AddChild(_portraitInitial);

        _portraitName = new Label
        {
            Position = new Vector2(20, 392),
            Size = new Vector2(480, 48),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portraitName.AddThemeFontSizeOverride("font_size", 26);
        _portraitName.AddThemeColorOverride("font_color", new Color(0.88f, 0.80f, 0.58f));
        _portrait.AddChild(_portraitName);
    }

    /// <summary>有说话人时对话框让出右侧给立绘。</summary>
    private void ApplyLayout(bool withPortrait, string speaker)
    {
        float w = withPortrait ? 1180f : 1760f;
        _panel.Size = new Vector2(w, 336);
        _text.Size = new Vector2(w - 56, 250);
        _hint.Position = new Vector2(w - 200, 286);
        _choiceBox.Position = new Vector2(80 + (w - 860) / 2f, 280);

        _portrait.Visible = withPortrait;
        if (!withPortrait) return;

        _portraitName.Text = speaker ?? "";
        _portraitInitial.Text = string.IsNullOrEmpty(speaker) ? "？" : speaker[..1];
        _portraitBlock.Color = ColorFor(speaker ?? "");
    }

    /// <summary>按名字散列出一个稳定的占位色，保证同一角色换场景不变色。</summary>
    private static Color ColorFor(string name)
    {
        int h = 0;
        foreach (char c in name) h = (h * 31 + c) & 0x7fffffff;
        float hue = h % 360 / 360f;
        return Color.FromHsv(hue, 0.32f, 0.58f);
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

    public void ShowOptions(string title, List<OptionEntry> options, Action<string> onPick, Action? onDone = null)
    {
        var list = string.IsNullOrWhiteSpace(title)
            ? new List<(string, string)>()
            : new List<(string, string)> { ("", title) };
        Start(list, options, onPick, onDone ?? (() => { }));
    }

    private void Start(List<(string, string)> pages, List<OptionEntry>? options,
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
        ApplyLayout(_speaker.Visible, page.speaker);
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

    /// <summary>调试用：等价于点击一次（补全打字 / 翻页 / 出选项）。</summary>
    public void DebugAdvance() => Advance();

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

        Button? firstEnabled = null;

        foreach (OptionEntry entry in _options!)
        {
            OptionDef opt = entry.Option;

            var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 4);
            _choiceBox.AddChild(row);
            var btn = new Button
            {
                Text = opt.Text,
                CustomMinimumSize = new Vector2(860, 60),
                Alignment = HorizontalAlignment.Left,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = entry.Enabled ? FocusModeEnum.All : FocusModeEnum.None,
                Disabled = !entry.Enabled,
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

            var focusStyle = (StyleBoxFlat)style.Duplicate();
            focusStyle.BgColor = new Color(0.18f, 0.24f, 0.30f, 0.98f);
            focusStyle.BorderColor = new Color(0.92f, 0.80f, 0.48f, 0.95f);
            focusStyle.SetBorderWidthAll(2);
            btn.AddThemeStyleboxOverride("hover", focusStyle);
            btn.AddThemeStyleboxOverride("focus", focusStyle);

            // 按钮先入 row，缺物品提示才能显示在它下方
            row.AddChild(btn);

            // 不可选：置灰 + 下方提示缺什么（策划第 9 条）
            if (!entry.Enabled)
            {
                btn.AddThemeColorOverride("font_disabled_color", new Color(0.42f, 0.45f, 0.50f));
                var disabled = new StyleBoxFlat
                {
                    BgColor = new Color(0.08f, 0.09f, 0.11f, 0.85f),
                    BorderColor = new Color(0.24f, 0.27f, 0.31f, 0.8f),
                };
                disabled.SetBorderWidthAll(1);
                disabled.SetCornerRadiusAll(4);
                disabled.SetContentMarginAll(16);
                btn.AddThemeStyleboxOverride("disabled", disabled);

                if (!string.IsNullOrEmpty(entry.Reason))
                {
                    var why = new Label
                    {
                        Text = "　↳ " + entry.Reason,
                        MouseFilter = MouseFilterEnum.Ignore,
                    };
                    why.AddThemeFontSizeOverride("font_size", 17);
                    why.AddThemeColorOverride("font_color", new Color(0.62f, 0.52f, 0.40f));
                    row.AddChild(why);
                }
            }
            else
            {
                firstEnabled ??= btn;
            }

            string id = opt.Id;
            btn.Pressed += () =>
            {
                Close();
                _onPick?.Invoke(id);
            };
        }

        // 键盘：上下键在选项间移动，回车/空格确认（策划第 3 条）
        firstEnabled?.CallDeferred(Control.MethodName.GrabFocus);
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
