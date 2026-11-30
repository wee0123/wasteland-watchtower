using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 游戏主界面：装配章节数据、节点执行器、横版场景、对话框、历史、调试台。
/// </summary>
public partial class GameScreen : Control
{
    private const string ChapterPath = "res://data/chapters/chap-1-shelter.json";

    private ChapterData _chapter = null!;
    private Flags _flags = new();
    private Inventory _inventory = new();
    private ChapterRunner _runner = null!;
    private WalkView _walk = null!;
    private StoryBox _story = null!;
    private BacklogPanel _backlog = null!;
    private DebugConsole _console = null!;
    private MapPanel _map = null!;
    private InventoryPanel _bag = null!;
    private ConfirmPanel _confirm = null!;
    private TransitionLayer _transition = null!;
    private ToastLayer _toast = null!;
    private Control _endingPanel = null!;
    private Label _endingTitle = null!;
    private Label _endingSub = null!;

    private double _playTime;
    private string _lastCheckpoint = "";
    private string _lastLocationId = "";
    private bool _smoke;
    private bool _skipText;
    private readonly HashSet<string> _smokeUsed = new();
    private readonly HashSet<string> _visited = new();
    private readonly HashSet<string> _confirmedNodes = new();

    public event Action? BackToMenuRequested;

    public override void _Ready()
    {
        // 关键：用 SetAnchorsAndOffsetsPreset。只调 SetAnchorsPreset 会保留当前矩形（此刻是 0×0），
        // 于是 GameScreen 变成 0×0，锚在它上面的浮层（遮罩、点击接收器）全部失效。
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        try
        {
            _chapter = ChapterData.Load(ChapterPath);
        }
        catch (Exception ex)
        {
            GD.PushError($"[GameScreen] 章节载入失败：{ex.Message}");
            return;
        }

        BuildUi();
        Rebind();
    }

    private void BuildUi()
    {
        _walk = new WalkView();
        AddChild(_walk);
        _walk.Interacted += OnInteracted;

        _backlog = new BacklogPanel();
        AddChild(_backlog);

        _story = new StoryBox();
        AddChild(_story);
        _story.LineShown += (speaker, text) => _backlog.Add(speaker, text);

        _console = new DebugConsole();
        AddChild(_console);
        _console.CommandSubmitted += OnCommand;

        _map = new MapPanel();
        AddChild(_map);

        _bag = new InventoryPanel();
        AddChild(_bag);

        _confirm = new ConfirmPanel();
        AddChild(_confirm);

        _transition = new TransitionLayer();
        AddChild(_transition);

        _toast = new ToastLayer();
        AddChild(_toast);

        var saveBtn = new Button
        {
            Text = "存档",
            Position = new Vector2(1232, 34),
            Size = new Vector2(140, 48),
            FocusMode = FocusModeEnum.None,
        };
        saveBtn.AddThemeFontSizeOverride("font_size", 20);
        saveBtn.Pressed += () => SaveRequested?.Invoke();
        AddChild(saveBtn);

        var bagBtn = new Button
        {
            Text = "背包",
            Position = new Vector2(1392, 34),
            Size = new Vector2(140, 48),
            FocusMode = FocusModeEnum.None,
        };
        bagBtn.AddThemeFontSizeOverride("font_size", 20);
        bagBtn.Pressed += ToggleBag;
        AddChild(bagBtn);

        var settingsBtn = new Button
        {
            Text = "设置",
            Position = new Vector2(1552, 34),
            Size = new Vector2(140, 48),
            FocusMode = FocusModeEnum.None,
        };
        settingsBtn.AddThemeFontSizeOverride("font_size", 20);
        settingsBtn.Pressed += () => SettingsRequested?.Invoke();
        AddChild(settingsBtn);

        var menuBtn = new Button
        {
            Text = "主界面",
            Position = new Vector2(1712, 34),
            Size = new Vector2(148, 48),
            FocusMode = FocusModeEnum.None,
        };
        menuBtn.AddThemeFontSizeOverride("font_size", 20);
        menuBtn.Pressed += () => BackToMenuRequested?.Invoke();
        AddChild(menuBtn);

        var hint = new Label
        {
            Text = "A / D 或 ← → 移动　E 交互　Tab 历史　` 调试台",
            Position = new Vector2(60, 1032),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hint.AddThemeFontSizeOverride("font_size", 16);
        hint.AddThemeColorOverride("font_color", new Color(0.50f, 0.55f, 0.62f));
        AddChild(hint);

        _endingPanel = BuildEndingPanel();
        AddChild(_endingPanel);
    }

    public event Action? SettingsRequested;
    public event Action? SaveRequested;

    private Control BuildEndingPanel()
    {
        var root = new Control
        {
            Visible = false,
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };

        var dim = new ColorRect
        {
            Color = new Color(0.02f, 0.03f, 0.04f, 0.95f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
        };
        root.AddChild(dim);

        var box = new VBoxContainer
        {
            Position = new Vector2(360, 360),
            Size = new Vector2(1200, 380),
        };
        box.AddThemeConstantOverride("separation", 22);
        root.AddChild(box);

        _endingTitle = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _endingTitle.AddThemeFontSizeOverride("font_size", 56);
        _endingTitle.AddThemeColorOverride("font_color", new Color(0.88f, 0.90f, 0.94f));
        box.AddChild(_endingTitle);

        _endingSub = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _endingSub.AddThemeFontSizeOverride("font_size", 22);
        _endingSub.AddThemeColorOverride("font_color", new Color(0.55f, 0.62f, 0.70f));
        box.AddChild(_endingSub);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 24);

        var again = new Button { Text = "重新开始", CustomMinimumSize = new Vector2(240, 56), FocusMode = FocusModeEnum.None };
        again.AddThemeFontSizeOverride("font_size", 22);
        again.Pressed += BeginNew;
        row.AddChild(again);

        var back = new Button { Text = "回到主界面", CustomMinimumSize = new Vector2(240, 56), FocusMode = FocusModeEnum.None };
        back.AddThemeFontSizeOverride("font_size", 22);
        back.Pressed += () => BackToMenuRequested?.Invoke();
        row.AddChild(back);

        box.AddChild(row);
        return root;
    }

    // ---------------- 流程 ----------------

    private void Rebind()
    {
        _runner = new ChapterRunner(_chapter, _flags, _inventory);

        _runner.OnText = (node, pages) =>
        {
            if (_smoke) { SmokeNode(node); _runner.Continue(); return; }
            if (_skipText) { _runner.Continue(); return; }

            List<string> text = Interp(pages);

            if (!string.IsNullOrEmpty(node.Confirm) && !_confirmedNodes.Contains(node.Id))
            {
                _walk.Active = false;
                _confirm.Ask(node.Title, node.Confirm,
                    () =>
                    {
                        _confirmedNodes.Add(node.Id);
                        _story.ShowText(node.Title, text, () => _runner.Continue());
                    },
                    () => _runner.AbortToLocation());
                return;
            }

            if (node.Transition == "black")            {
                _walk.Active = false;
                _transition.FadeThrough(
                    () => _story.ShowText(node.Title, text, () => _runner.Continue()),
                    outTime: 0.25f, inTime: 0.45f,
                    hold: node.Hold > 0f ? node.Hold : 0.9f,
                    caption: string.IsNullOrEmpty(node.Caption) ? node.Title : node.Caption);
                return;
            }

            _walk.Active = false;
            _story.ShowText(node.Title, text, () => _runner.Continue());
        };

        _runner.OnDialogue = (node, lines) =>
        {
            if (_smoke) { SmokeNode(node); _runner.Continue(); return; }
            _walk.Active = false;
            _story.ShowDialogue(InterpLines(lines), _chapter.CharName, () => _runner.Continue());
        };

        _runner.OnOptions = (node, entries) =>
        {
            if (_smoke)
            {
                SmokeNode(node);
                OptionEntry pick = entries.Find(e => e.Enabled) ?? entries[0];
                GD.Print($"       选项 → {pick.Option.Id}");
                _runner.Choose(pick.Option.Id);
                return;
            }
            ShowOptionsNode(node, entries);
        };

        _runner.OnEnterLocation = node =>
        {
            if (_smoke) { GD.Print($"[loc ] {node.Id}（{node.Title}）可交互 {_runner.ActiveInteractables().Count}"); }
            EnterLocation(node);
        };

        _runner.OnEnding = (node, endingId) =>
        {
            _walk.Active = false;

            // 章末接下一章：不清档，串行推进；离开即无法返回，先警告（策划第 13 条）
            if (!string.IsNullOrEmpty(node.NextChapter))
            {
                if (_smoke)
                {
                    GD.Print($"[chapter] {node.Id} → {node.NextChapter}");
                    _story.Close();
                    LoadChapter(node.NextChapter);
                    return;
                }

                string caption = string.IsNullOrEmpty(node.Caption) ? "第二章　塔底" : node.Caption;
                _walk.Active = false;
                _confirm.Ask("离开本章",
                    "接下来进入下一章，这一章的场景将无法再返回。\n\n确定继续吗？",
                    () => _transition.FadeThrough(
                        () => { _story.Close(); LoadChapter(node.NextChapter); },
                        outTime: 0.30f, inTime: 0.50f, hold: 0.70f, caption: caption),
                    () => _runner.AbortToLocation());
                return;
            }

            GalleryStore.Unlock(endingId);
            SaveManager.DeleteAuto();
            if (_smoke)
            {
                GD.Print($"[end ] {node.Id} → {endingId}");
                GD.Print($"[flag] {_flags.Dump()}");
                GD.Print($"[item] {_inventory.ToSave().Count} 种");
                GetTree().Quit();
                return;
            }
            _story.ShowText(node.Title, Interp(node.Content), () => ShowEnding(node));
        };

        _runner.OnCheckpoint = cp =>
        {
            _lastCheckpoint = cp;
            SaveNow(cp);
            _console?.Print($"[检查点] {cp}");
        };

        _runner.OnItemGained = (id, count) =>
        {
            string name = ItemDb.Get(id)?.Name ?? id;
            _toast?.ShowToast($"获得　{name}" + (count > 1 ? $" ×{count}" : ""));
        };
    }

    public void BeginNew()
    {
        SaveManager.DeleteAuto();
        _flags = new Flags();
        _flags.Define(_chapter.Flags);
        _inventory = new Inventory();
        _playTime = 0;
        _lastCheckpoint = "";
        _lastLocationId = "";
        _visited.Clear();
        _confirmedNodes.Clear();
        _endingPanel.Visible = false;
        _story.Close();
        _map.Close();
        Rebind();
        _runner.Start();
        _transition.FadeIn(0.6f);
    }

    public void Resume() => Resume(SaveManager.AutoSlot);

    /// <summary>读某一槽。槽里章节与当前章节不同时先切章。</summary>
    public void Resume(int slot)
    {
        SaveData? save = SaveManager.Load(slot);
        if (save == null)
        {
            BeginNew();
            return;
        }

        if (!string.IsNullOrEmpty(save.ChapterId) && save.ChapterId != _chapter.Id)
        {
            try { LoadChapter(save.ChapterId); }
            catch (Exception ex) { GD.PushWarning($"[resume] 切章失败：{ex.Message}"); }
        }

        _flags = new Flags();
        _flags.Define(_chapter.Flags);
        _flags.ApplyPatch(save.Flags);
        _inventory = new Inventory();
        _inventory.LoadFrom(save.Inventory);
        _playTime = save.PlayTimeSec;
        _lastCheckpoint = save.CheckpointId;
        _lastLocationId = "";
        _visited.Clear();
        _confirmedNodes.Clear();
        _endingPanel.Visible = false;
        _story.Close();
        _map.Close();
        Rebind();

        if (!string.IsNullOrEmpty(save.NodeId) && _chapter.Get(save.NodeId) != null)
        {
            GD.Print($"[resume] 存档节点={save.NodeId} 检查点={save.CheckpointId} 时长={save.PlayTimeSec}s");
            GD.Print($"[resume] flags={_flags.Dump()}");
            _runner.EnterNode(save.NodeId);
        }
        else
        {
            GD.Print("[resume] 存档没有可用节点，从头开始");
            _runner.Start();
        }

        _transition.FadeIn(0.5f);
    }

    /// <summary>调试用：直接跳节点。skipText=true 时把沿途文本快进掉。</summary>
    public void JumpTo(string nodeId, bool skipText = false)
    {
        _skipText = skipText;
        _story.Close();
        _runner.EnterNode(nodeId);
        _skipText = false;
    }

    /// <summary>调试用：直接显示某个结局的结算面板。</summary>
    public void ShowEndingForDebug(string nodeId)
    {
        NodeDef? node = _chapter.Get(nodeId);
        if (node == null) return;
        CloseOverlaysForDebug();
        _story.Close();
        ShowEnding(node);
    }

    /// <summary>手动存到指定槽（槽 0 是自动槽，界面不会给入口）。</summary>
    public bool SaveToSlot(int slot)
    {
        bool ok = SaveManager.Save(slot, _chapter.Id, _runner?.Current?.Id ?? "", _lastCheckpoint,
                                   (int)_playTime, _flags, _inventory, out string error);
        if (!ok)
        {
            GD.PushWarning($"[save] 槽 {slot} 失败：{error}");
            _toast?.ShowToast("存档失败");
            return false;
        }
        _toast?.ShowToast($"已存入　{SaveManager.SlotName(slot)}");
        return true;
    }

    /// <summary>调试用：推进对话一次（补全打字或翻页）。</summary>
    public void DebugAdvanceStory() => _story.DebugAdvance();

    /// <summary>调试用：切到第二章。</summary>
    public void EnterCh2ForDebug() => LoadChapter("chap-2-tower");

    /// <summary>调试用：弹一条获得物品提示。</summary>
    public void ShowToastForDebug(string text) => _toast?.ShowToast(text);

    /// <summary>调试用：塞几个示例物品并打开背包。</summary>
    public void ShowBagForDebug()
    {
        foreach (string id in new[] { "id_card", "key_part", "key_part", "rad_medicine", "wine", "song", "notice" })
            _inventory.Add(id);
        _bag.Configure(_chapter, _inventory);
        if (!_bag.IsOpen) _bag.Toggle();
        _bag.SelectForDebug("notice");
    }
    /// <summary>调试用：报告关键控件的实际尺寸（锚点算错会变成 0）。</summary>
    public string DebugUiSizes()
        => $"screen={Size} story={_story.Size} catcher={_story.CatcherSize} ending={_endingPanel.Size} map={_map.Size}";

    /// <summary>调试用：清掉所有浮层（批量截图之间用）。</summary>
    public void CloseOverlaysForDebug()
    {
        _confirm.Close();
        _map.Close();
        _bag.Close();
        _story.Close();
        _transition.Clear();
        if (_endingPanel != null) _endingPanel.Visible = false;
    }

    /// <summary>调试用：直接压黑并停住（截转场用）。</summary>
    public void ShowBlackForDebug(string caption = "黑屏切换场景：火花塔底")
    {
        _transition.ShowBlack(caption);
    }

    /// <summary>调试用：直接把地图打开（带上若干已探索场景）。</summary>
    public void ShowMapForDebug()
    {
        _flags.SetBool("map_unlocked", true);
        foreach (string id in new[] { "loc-guardroom", "loc-floor1", "loc-meeting", "loc-b1" })
            _visited.Add(id);
        _map.Configure(_chapter, _visited, "loc-floor1", _runner?.ActiveInteractables());
        _map.Toggle();
    }

    /// <summary>调试用：把角色放到当前场景的比例位置。</summary>
    public void SetPlayerRatio(float ratio) => _walk.SetPlayerRatio(ratio);

    /// <summary>无头自检：不点 UI，沿主线和所有可交互物跑一遍，打印节点流与最终状态。</summary>
    public void RunSmoke(string? chapterId = null, bool grantKeys = false, string? startNode = null)
    {
        _smoke = true;

        if (string.IsNullOrEmpty(chapterId))
        {
            BeginNew();
            if (!string.IsNullOrEmpty(startNode)) JumpTo(startNode);
        }
        else
        {
            _flags = new Flags();
            _inventory = new Inventory();
            _playTime = 0;
            _lastCheckpoint = "";
            _smokeUsed.Clear();
            _chapter = ChapterData.Load($"res://data/chapters/{chapterId}.json");
            _flags.Define(_chapter.Flags);
            Rebind();
            _runner.Start();
        }

        // 测试钩子：补齐三把钥匙与能源，用来单独验证电梯门槛与塔顶结局
        if (grantKeys)
        {
            _inventory.Add("key_part", 3);
            _inventory.Add("core", 1);
            GD.Print("[smoke] 已注入 3 把钥匙 + 能源");
        }

        for (int step = 0; step < 80 && !_runner.Finished; step++)
        {
            if (_runner.CurrentLocation == null)
            {
                GD.Print("[smoke] 没有当前场景，停止");
                break;
            }
            List<InteractableDef> list = _runner.ActiveInteractables();
            InteractableDef? pick = list.FirstOrDefault(i => !_smokeUsed.Contains(i.Id));
            if (pick == null)
            {
                GD.Print("[smoke] 场景已无新交互，停止");
                break;
            }
            _smokeUsed.Add(pick.Id);
            GD.Print($"       交互 → {pick.Id}（{pick.Label}）");
            _runner.Interact(pick);
        }

        if (!_runner.Finished)
        {
            GD.Print("[smoke] 未走到结局");
            GD.Print($"[flag] {_flags.Dump()}");
            GetTree().Quit();
        }
    }

    private void SmokeNode(NodeDef node)
    {
        GD.Print($"[node] {node.Id}（{node.Type}）{node.Title}");
    }

    private void ShowOptionsNode(NodeDef node, List<OptionEntry> entries)
    {
        _walk.Active = false;
        _story.ShowOptions(node.Title, entries, id =>
        {
            if (!string.IsNullOrEmpty(node.Confirm))
            {
                OptionEntry? chosen = entries.Find(e => e.Option.Id == id);
                string label = chosen?.Option.Text ?? id;
                _confirm.Ask(node.Title, $"{node.Confirm}\n\n你的选择：{label}",
                    () =>
                    {
                        _confirmedNodes.Add(node.Id);
                        _runner.Choose(id);
                    },
                    () => ShowOptionsNode(node, entries));
                return;
            }
            _runner.Choose(id);
        });
    }

    /// <summary>切到另一章：沿用 flags 与背包，只补新章的默认键。</summary>
    private void LoadChapter(string chapterId)
    {
        ChapterData next;
        try
        {
            next = ChapterData.Load($"res://data/chapters/{chapterId}.json");
        }
        catch (Exception ex)
        {
            GD.PushError($"[GameScreen] 章节 {chapterId} 载入失败：{ex.Message}");
            return;
        }

        _chapter = next;
        _flags.DefineMissing(next.Flags);

        // 文档 1 节：第二章不直接读第一章字段，映射成 energy_from_shelter
        if (chapterId == "chap-2-tower")
            _flags.SetBool("energy_from_shelter", _flags.GetBool("battery_taken"));

        _lastLocationId = "";
        _visited.Clear();
        _confirmedNodes.Clear();
        _story.Close();
        _map.Close();
        _bag.Close();
        Rebind();
        _runner.Start();
    }

    private void ToggleBag()
    {
        if (_bag.IsOpen) { _bag.Close(); return; }
        _walk.Active = false;
        _bag.Configure(_chapter, _inventory);
        _bag.Toggle();
    }

    /// <summary>文本插值：{flag} / {item.xxx}。</summary>
    private List<string> Interp(List<string> pages)
        => pages.Select(p => FlagCondition.Interpolate(p, _flags, _inventory)).ToList();

    private List<LineDef> InterpLines(List<LineDef> lines)
        => lines.Select(l => new LineDef
        {
            Char = l.Char,
            Text = FlagCondition.Interpolate(l.Text, _flags, _inventory),
        }).ToList();

    private void EnterLocation(NodeDef node)
    {
        bool changed = !string.IsNullOrEmpty(_lastLocationId) && _lastLocationId != node.LocationId;
        _lastLocationId = node.LocationId;

        void DoEnter()
        {
            _visited.Add(node.LocationId);
            _map.Configure(_chapter, _visited, node.LocationId, _runner?.ActiveInteractables());
            LocationDef? loc = _chapter.Location(node.LocationId);
            var def = loc ?? new LocationDef { Name = string.IsNullOrEmpty(node.Title) ? "未知区域" : node.Title };
            _walk.Setup(def, _runner.ActiveInteractables(), node.Title);
            _walk.Active = true;
            SaveNow(_lastCheckpoint);
        }

        // 换场景时淡出淡入；同一场景内（如返回探索）不闪
        if (changed && !_smoke) _transition.FadeThrough(DoEnter);
        else DoEnter();
    }

    private void OnInteracted(InteractableDef it)
    {
        bool ok = _runner.Interact(it);
        if (!ok)
        {
            _walk.Active = true;
            _console?.Print($"[交互未触发] {it.Id}（条件不满足或已用过）");
        }
    }

    private void ShowEnding(NodeDef node)
    {
        _endingTitle.Text = node.Title;
        _endingSub.Text = $"结局标识：{node.Ending}";
        _endingPanel.Visible = true;
    }

    private void SaveNow(string checkpointId)
    {
        bool ok = SaveManager.Save(SaveManager.AutoSlot, _chapter.Id, _runner?.Current?.Id ?? "", checkpointId ?? "",
                                   (int)_playTime, _flags, _inventory, out string error);
        if (!ok) GD.PushWarning($"[GameScreen] 存档失败：{error}");
    }

    public override void _Process(double delta)
    {
        _playTime += delta;
    }

    // ---------------- 输入 ----------------

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        switch (key.PhysicalKeycode)
        {
            case Key.Tab:
                _backlog.Toggle();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Quoteleft:
                _console.Toggle();
                GetViewport().SetInputAsHandled();
                break;
            case Key.M:
                if (_flags.GetBool("map_unlocked"))
                {
                    _map.Configure(_chapter, _visited, _runner.CurrentLocation?.LocationId ?? "", _runner?.ActiveInteractables());
                    _map.Toggle();
                }
                else
                {
                    _console.Print("[地图] 还没拿到地图（先去公告栏）");
                }
                GetViewport().SetInputAsHandled();
                break;
            case Key.B:
                ToggleBag();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Escape:
                if (_confirm.IsOpen) { GetViewport().SetInputAsHandled(); }
                else if (_console.IsOpen) { _console.Toggle(); GetViewport().SetInputAsHandled(); }
                else if (_bag.IsOpen) { _bag.Close(); GetViewport().SetInputAsHandled(); }
                else if (_map.IsOpen) { _map.Close(); GetViewport().SetInputAsHandled(); }
                else if (_backlog.Visible) { _backlog.Toggle(); GetViewport().SetInputAsHandled(); }
                break;
        }
    }

    // ---------------- 调试命令 ----------------

    private void OnCommand(string line)
    {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        switch (parts[0].ToLowerInvariant())
        {
            case "help":
                _console.Print("goto <nodeId>      跳到节点");
                _console.Print("flags              打印全部状态");
                _console.Print("set <key> <value>  改状态（true/false/数字/字符串）");
                _console.Print("loc <nodeId>       跳到 location 节点");
                _console.Print("node               打印当前节点");
                break;

            case "goto":
            case "loc":
                if (parts.Length < 2) { _console.Print("用法：goto <nodeId>"); break; }
                _story.Close();
                _runner.EnterNode(parts[1]);
                _console.Print($"[跳转] {parts[1]}");
                break;

            case "flags":
                _console.Print(_flags.Dump());
                break;

            case "node":
                _console.Print($"当前节点 {_runner.Current?.Id}（{_runner.Current?.Type}）");
                break;

            case "set":
                if (parts.Length < 3) { _console.Print("用法：set <key> <value>"); break; }
                ApplyDebugFlag(parts[1], parts[2]);
                _console.Print($"[设置] {parts[1]} = {parts[2]}");
                break;

            case "give":
                if (parts.Length < 2) { _console.Print("用法：give <itemId> [数量]"); break; }
                int n = parts.Length >= 3 && int.TryParse(parts[2], out int parsed) ? parsed : 1;
                _inventory.Add(parts[1], n);
                _console.Print($"[物品] +{n} {parts[1]}（现在 {_inventory.Get(parts[1])}）");
                break;

            case "bag":
                _console.Print(_inventory.Ids.Any()
                    ? "背包：" + string.Join("  ", _inventory.Ids.Select(id => $"{id}×{_inventory.Get(id)}"))
                    : "背包是空的");
                break;

            default:
                _console.Print($"未知命令：{parts[0]}（help 查看）");
                break;
        }
    }

    private void ApplyDebugFlag(string key, string raw)
    {
        if (bool.TryParse(raw, out bool b)) _flags.SetBool(key, b);
        else if (int.TryParse(raw, out int i)) _flags.SetInt(key, i);
        else _flags.SetString(key, raw);
    }
}
