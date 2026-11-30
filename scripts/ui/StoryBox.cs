using System;
using System.Collections.Generic;
using Godot;

namespace Shouwang;

/// <summary>
/// 对话层（按策划手绘稿）：
///   右侧竖长对话框：上方累积显示对话/旁白，下方排列选项；
///   左侧偏上是角色立绘位（美术未到位时用色块 + 首字占位）。
/// 逐字显示，点击/空格补全当前句，再点推进下一句。
/// </summary>
public partial class StoryBox : Control
{
    private const float BaseDelay = 0.028f;
    private const float PauseDelay = 0.14f;
    private const string PauseChars = "，。！？；：、…—（）《》「」“”";

    // 版式
    private const float PanelX = 1150f;
    private const float PanelY = 120f;
    private const float PanelW = 706f;
    private const float PanelH = 840f;
    private const float PadX = 26f;
    private const float LogH = 470f;
    private const float PortraitX = 620f;
    private const float PortraitY = 150f;
    private const float PortraitW = 450f;
    private const float PortraitH = 570f;

    private ColorRect _scrim = null!;

    private Panel _panel = null!;
    private Panel _portrait = null!;
    private ColorRect _portraitBlock = null!;
    private Label _portraitInitial = null!;
    private Label _portraitName = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _log = null!;
    private Label _hint = null!;
    private VBoxContainer _choiceBox = null!;
    private Button _catcher = null!;

    /// <summary>当前正在逐字显示的那一条。</summary>
    private RichTextLabel _active = null!;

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

        // 对话时压暗场景，立绘和主角重叠才不会显得错乱
        _scrim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.45f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_scrim);

        BuildPortrait();
        BuildPanel();
    }

    private void BuildPortrait()
    {
        _portrait = new Panel
        {
            Position = new Vector2(PortraitX, PortraitY),
            Size = new Vector2(PortraitW, PortraitH),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        _portrait.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.05f, 0.06f, 0.08f, 0.90f), new Color(0.42f, 0.52f, 0.64f, 0.5f), 6));
        AddChild(_portrait);

        _portraitBlock = new ColorRect
        {
            Position = new Vector2(16, 16),
            Size = new Vector2(PortraitW - 32, PortraitH - 96),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portrait.AddChild(_portraitBlock);

        _portraitInitial = new Label
        {
            Position = new Vector2(16, 16),
            Size = new Vector2(PortraitW - 32, PortraitH - 96),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portraitInitial.AddThemeFontSizeOverride("font_size", 120);
        _portraitInitial.AddThemeColorOverride("font_color", new Color(0.06f, 0.07f, 0.09f, 0.8f));
        _portrait.AddChild(_portraitInitial);

        _portraitName = new Label
        {
            Position = new Vector2(16, PortraitH - 68),
            Size = new Vector2(PortraitW - 32, 48),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _portraitName.AddThemeFontSizeOverride("font_size", 27);
        _portraitName.AddThemeColorOverride("font_color", new Color(0.90f, 0.82f, 0.60f));
        _portrait.AddChild(_portraitName);
    }

    private void BuildPanel()
    {
        _panel = new Panel
        {
            Position = new Vector2(PanelX, PanelY),
            Size = new Vector2(PanelW, PanelH),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.04f, 0.05f, 0.07f, 0.93f), new Color(0.45f, 0.62f, 0.78f, 0.55f), 6));
        AddChild(_panel);

        _scroll = new ScrollContainer
        {
            Position = new Vector2(PadX, 24),
            Size = new Vector2(PanelW - PadX * 2, LogH),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _panel.AddChild(_scroll);

        _log = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(PanelW - PadX * 2 - 16, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _log.AddThemeConstantOverride("separation", 14);
        _scroll.AddChild(_log);

        _hint = new Label
        {
            Text = "点击继续  ▸",
            Position = new Vector2(PanelW - PadX - 190, 502),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        _hint.AddThemeFontSizeOverride("font_size", 17);
        _hint.AddThemeColorOverride("font_color", new Color(0.55f, 0.68f, 0.80f));
        _panel.AddChild(_hint);

        _choiceBox = new VBoxContainer
        {
            Position = new Vector2(PadX, 540),
            Size = new Vector2(PanelW - PadX * 2, 0),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        _choiceBox.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(_choiceBox);
    }

    // ---------- 对外接口 ----------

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

    // ---------- 内部 ----------

    private void Start(List<(string, string)> pages, List<OptionEntry>? options,
                       Action<string>? onPick, Action onDone)
    {
        ClearLog();
        _pages.Clear();
        _pages.AddRange(pages);
        _options = options;
        _onPick = onPick;
        _onDone = onDone;
        _index = 0;
        _optionsShown = false;
        _choiceBox.Visible = false;
        ClearChoices();
        Visible = true;
        _scrim.Visible = true;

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
        ApplyPortrait(page.speaker);

        _active = AddBlock(page.speaker, page.text);
        _current = page.text;
        _revealed = 0;
        _typing = _current.Length > 0;
        _timer = 0;
        _delay = BaseDelay;
        _active.VisibleCharacters = 0;
        _hint.Visible = false;
        LineShown?.Invoke(page.speaker, page.text);

        if (!_typing)
        {
            _active.VisibleCharacters = -1;
            _hint.Visible = true;
        }
        ScrollToBottom();
    }

    /// <summary>往右侧面板里追加一条（不覆盖上一条，形成 A/B 交替的记录块）。</summary>
    private RichTextLabel AddBlock(string speaker, string text)
    {
        var block = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        block.AddThemeConstantOverride("separation", 4);
        _log.AddChild(block);

        if (!string.IsNullOrEmpty(speaker))
        {
            var name = new Label
            {
                Text = $"{speaker}：",
                MouseFilter = MouseFilterEnum.Ignore,
            };
            name.AddThemeFontSizeOverride("font_size", 20);
            name.AddThemeColorOverride("font_color", new Color(0.88f, 0.78f, 0.52f));
            block.AddChild(name);
        }

        var label = new RichTextLabel
        {
            BbcodeEnabled = false,
            ScrollActive = false,
            FitContent = true,
            CustomMinimumSize = new Vector2(PanelW - PadX * 2 - 20, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("normal_font_size", 24);
        label.AddThemeColorOverride("default_color",
            string.IsNullOrEmpty(speaker) ? new Color(0.80f, 0.84f, 0.88f) : new Color(0.93f, 0.94f, 0.96f));
        label.AddThemeConstantOverride("line_separation", 8);
        label.Text = text;
        block.AddChild(label);
        return label;
    }

    private void ApplyPortrait(string speaker)
    {
        bool has = !string.IsNullOrEmpty(speaker);
        _portrait.Visible = has;
        if (!has) return;

        _portraitName.Text = speaker;
        _portraitInitial.Text = speaker[..1];
        _portraitBlock.Color = ColorFor(speaker);
    }

    /// <summary>按名字散列出一个稳定占位色，同一角色换场景不变色。</summary>
    private static Color ColorFor(string name)
    {
        int h = 0;
        foreach (char c in name) h = (h * 31 + c) & 0x7fffffff;
        return Color.FromHsv(h % 360 / 360f, 0.32f, 0.58f);
    }

    private void ScrollToBottom()
    {
        // 等布局算完再滚，否则拿到的是上一帧的最大值
        CallDeferred(nameof(DoScrollToBottom));
    }

    private void DoScrollToBottom()
    {
        if (!IsInstanceValid(_scroll)) return;
        _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
    }

    public override void _Process(double delta)
    {
        if (!Visible || !_typing || _active == null) return;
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
                _active.VisibleCharacters = -1;
                _hint.Visible = true;
                ScrollToBottom();
                break;
            }
            _active.VisibleCharacters = _revealed;
            char c = _current[_revealed - 1];
            _delay = BaseDelay + (PauseChars.Contains(c) ? PauseDelay : 0f);
        }
    }

    /// <summary>调试用：等价于点击一次（补全打字 / 推进 / 出选项）。</summary>
    public void DebugAdvance() => Advance();

    private void Advance()
    {
        if (!Visible) return;

        if (_typing)
        {
            _typing = false;
            _revealed = _current.Length;
            if (_active != null) _active.VisibleCharacters = -1;
            _hint.Visible = true;
            ScrollToBottom();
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
                CustomMinimumSize = new Vector2(PanelW - PadX * 2 - 8, 58),
                Alignment = HorizontalAlignment.Left,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = entry.Enabled ? FocusModeEnum.All : FocusModeEnum.None,
                Disabled = !entry.Enabled,
            };
            btn.AddThemeFontSizeOverride("font_size", 20);

            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.10f, 0.13f, 0.17f, 0.94f),
                BorderColor = new Color(0.38f, 0.55f, 0.70f, 0.60f),
            };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(4);
            style.SetContentMarginAll(14);
            btn.AddThemeStyleboxOverride("normal", style);

            var focusStyle = (StyleBoxFlat)style.Duplicate();
            focusStyle.BgColor = new Color(0.18f, 0.24f, 0.30f, 0.98f);
            focusStyle.BorderColor = new Color(0.92f, 0.80f, 0.48f, 0.95f);
            focusStyle.SetBorderWidthAll(2);
            btn.AddThemeStyleboxOverride("hover", focusStyle);
            btn.AddThemeStyleboxOverride("focus", focusStyle);

            row.AddChild(btn);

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
                disabled.SetContentMarginAll(14);
                btn.AddThemeStyleboxOverride("disabled", disabled);

                if (!string.IsNullOrEmpty(entry.Reason))
                {
                    var why = new Label
                    {
                        Text = "　↳ " + entry.Reason,
                        MouseFilter = MouseFilterEnum.Ignore,
                    };
                    why.AddThemeFontSizeOverride("font_size", 15);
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

    private void ClearChoices()
    {
        foreach (Node child in _choiceBox.GetChildren())
        {
            _choiceBox.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void ClearLog()
    {
        foreach (Node child in _log.GetChildren())
        {
            _log.RemoveChild(child);
            child.QueueFree();
        }
        _active = null!;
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
        _hint.Visible = false;
        _choiceBox.Visible = false;
        _portrait.Visible = false;
        _scrim.Visible = false;
        ClearChoices();
        ClearLog();
        _pages.Clear();
        _options = null;
        _onDone = null;
        _onPick = null;
        _index = 0;
        _optionsShown = false;
    }
}
