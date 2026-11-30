using System;
using System.Threading.Tasks;
using Godot;

namespace Shouwang;

/// <summary>入口：主界面 ↔ 游戏切换、设置覆盖层、调试钩子。</summary>
public partial class Root : Control
{
    private MainMenu? _menu;
    private GameScreen? _game;
    private SettingsPanel _settings = null!;
    private SaveSlotPanel _slots = null!;
    private GalleryPanel _gallery = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = UiTheme.Create();
        SettingsStore.Load();

        _settings = new SettingsPanel();
        AddChild(_settings);

        _slots = new SaveSlotPanel();
        AddChild(_slots);

        _gallery = new GalleryPanel();
        AddChild(_gallery);

        if (IsArg("--layouts"))
        {
            _ = LayoutProbe();
            return;
        }

        if (IsArg("--shots"))
        {
            _ = RunBatchShots();
            return;
        }

        if (IsArg("--smoke-link"))
        {
            StartGame(false);
            _game?.RunSmoke(null, false, "ch1-part1-end");
            return;
        }

        if (IsArg("--smoke2"))
        {
            StartGame(false);
            _game?.RunSmoke("chap-2-tower", IsArg("--grant"));
            return;
        }

        if (IsArg("--smoke"))
        {
            StartGame(false);
            _game?.RunSmoke();
            return;
        }

        string? gotoId = ArgValue("--goto");
        if (!string.IsNullOrEmpty(gotoId))
        {
            TransitionLayer.Verbose = true;
            StartGame(false);
            _game?.JumpTo(gotoId, IsArg("--shot"));
            string? px = ArgValue("--px");
            if (!string.IsNullOrEmpty(px) && float.TryParse(px, out float ratio))
                _game?.SetPlayerRatio(ratio);
            if (IsArg("--shot")) _ = ShotAndQuit();
            else _ = FadeQuit();
            return;
        }

        if (IsArg("--shot"))
        {
            StartGame(false);
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--black"))
        {
            TransitionLayer.Verbose = true;
            StartGame(false);
            _game?.ShowBlackForDebug();
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--fade"))
        {
            TransitionLayer.Verbose = true;
            StartGame(false);
            _game?.JumpTo("ch1-floor1", true);
            _game?.JumpTo("ch1-meeting", true);
            _ = FadeQuit();
            return;
        }

        if (IsArg("--dialog"))
        {
            _ = ShotDialog();
            return;
        }

        if (IsArg("--shot2"))
        {
            _ = Shot2();
            return;
        }

        if (IsArg("--map"))
        {
            StartGame(false);
            _game?.ShowMapForDebug();
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--confirm"))
        {
            StartGame(false);
            _game?.JumpTo("ch1-gate");
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--resume"))
        {
            StartGame(true);
            if (IsArg("--shot")) _ = ShotAndQuit();
            else GetTree().Quit();
            return;
        }

        if (IsArg("--saveslot"))
        {
            StartGame(false);
            _game?.JumpTo("ch1-meeting", true);
            bool ok = _game?.SaveToSlot(1) ?? false;
            GD.Print($"[saveslot] 手动槽 1 写入={ok}");
            GetTree().Quit();
            return;
        }

        if (IsArg("--gallery"))
        {
            ShowMenu();
            _gallery.Open();
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--slots"))
        {
            ShowMenu();
            _slots.Open(false, _ => { });
            _ = ShotAndQuit();
            return;
        }

        if (IsArg("--menushot"))
        {
            ShowMenu();
            _ = ShotAndQuit();
            return;
        }

        ShowMenu();
    }

    public void ShowMenu()
    {
        if (_game != null)
        {
            _game.QueueFree();
            _game = null;
        }
        if (_menu != null)
        {
            _menu.QueueFree();
            _menu = null;
        }

        var menu = new MainMenu();
        AddChild(menu);
        _menu = menu;

        menu.NewGameRequested += () => StartGame(false);
        menu.ContinueRequested += () => OpenSlots(false);
        menu.SettingsRequested += OpenSettings;
        menu.GalleryRequested += () => _gallery.Open();
        menu.QuitRequested += () => GetTree().Quit();

        // 进度行接口已备好，按约定暂不显示内容
        menu.SetProgressLine("");
        menu.PlayIntroAnimation();
    }

    private void StartGame(bool resume, int slot = SaveManager.AutoSlot)
    {
        if (_menu != null)
        {
            _menu.QueueFree();
            _menu = null;
        }
        if (_game != null)
        {
            _game.QueueFree();
            _game = null;
        }

        var game = new GameScreen();
        AddChild(game);
        _game = game;

        game.BackToMenuRequested += ShowMenu;
        game.SettingsRequested += OpenSettings;
        game.SaveRequested += () => OpenSlots(true);

        if (resume) game.Resume(slot);
        else game.BeginNew();
    }

    /// <summary>存档/读档槽位面板。</summary>
    private void OpenSlots(bool saveMode)
    {
        if (saveMode && _game == null) return;      // 没进游戏时只能读

        _slots.Open(saveMode, slot =>
        {
            if (saveMode)
            {
                _game?.SaveToSlot(slot);
                return;
            }

            if (_game != null) _game.Resume(slot);
            else StartGame(true, slot);
        });
    }

    private void OpenSettings()
    {
        _settings.MoveToFront();
        _settings.Open();
    }

    /// <summary>
    /// 布局探针：验证 SetAnchorsPreset 与 SetAnchorsAndOffsetsPreset 的实际差别。
    /// 三种情况都是「代码 new 出来的 Control，加到 1920×1080 的父节点下」。
    /// </summary>
    private async Task LayoutProbe()
    {
        var host = new Control { Position = Vector2.Zero, Size = new Vector2(1920, 1080) };
        AddChild(host);

        var a = new ColorRect();
        a.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        host.AddChild(a);

        var b = new ColorRect();
        b.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        host.AddChild(b);

        var c = new ColorRect { Size = new Vector2(100, 100) };
        c.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        host.AddChild(c);

        var d = new Control();
        d.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize);
        host.AddChild(d);

        await Settle(0f);
        GD.Print($"[probe] host={host.Size}");
        GD.Print($"[probe] A anchorsPresetOnly      size={a.Size} offsets=({a.OffsetLeft},{a.OffsetTop},{a.OffsetRight},{a.OffsetBottom})");
        GD.Print($"[probe] B anchorsAndOffsets      size={b.Size} offsets=({b.OffsetLeft},{b.OffsetTop},{b.OffsetRight},{b.OffsetBottom})");
        GD.Print($"[probe] C presetAfterSizeSet     size={c.Size} offsets=({c.OffsetLeft},{c.OffsetTop},{c.OffsetRight},{c.OffsetBottom})");
        GD.Print($"[probe] D anchorsAndOffsets/Minsize size={d.Size}");

        // E：父节点建出来是 0 尺寸，子节点先锚好，再把父节点撑到 1920×1080
        var hostE = new Control();
        AddChild(hostE);
        var e = new ColorRect();
        e.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hostE.AddChild(e);
        await Settle(0f);
        GD.Print($"[probe] E before-parent-resize   child={e.Size}");
        hostE.Size = new Vector2(1920, 1080);
        await Settle(0f);
        GD.Print($"[probe] E after-parent-resize    child={e.Size} parent={hostE.Size}");

        // F：同上，但父节点一开始是隐藏的，之后才显示
        var hostF = new Control { Visible = false };
        AddChild(hostF);
        var f = new ColorRect();
        f.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hostF.AddChild(f);
        hostF.Size = new Vector2(1920, 1080);
        await Settle(0f);
        GD.Print($"[probe] F hidden-then-sized      child={f.Size} parent={hostF.Size}");
        hostF.Visible = true;
        await Settle(0f);
        GD.Print($"[probe] F after-show             child={f.Size} parent={hostF.Size}");

        // G：走真实链路，看 Root / GameScreen / 各浮层到底多大
        StartGame(false);
        await Settle(0.1f);
        GD.Print($"[probe] G root={Size} viewport={GetViewportRect().Size} game={_game?.Size}");
        GD.Print($"[probe] G {_game?.DebugUiSizes()}");

        GetTree().Quit();
    }

    /// <summary>
    /// 批量截图：一个进程里依次切状态、拍照，避免每张图起一个窗口。
    /// 输出 docs/shots/auto_*.png，共 8 张。
    /// </summary>
    private async Task RunBatchShots()
    {
        const string dir = "res://docs/shots";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));

        ShowMenu();
        await Settle(0.40f);
        SaveShot(dir, "auto_01_menu");

        StartGame(false);
        await Settle(1.10f);
        GD.Print($"[shots] {_game?.DebugUiSizes()}");
        SaveShot(dir, "auto_02_intro");

        _game?.JumpTo("ch1-floor1", true);
        _game?.SetPlayerRatio(0.28f);
        await Settle(0.40f);
        SaveShot(dir, "auto_03_floor1");

        _game?.ShowMapForDebug();
        await Settle(0.25f);
        SaveShot(dir, "auto_04_map");
        _game?.CloseOverlaysForDebug();

        _game?.ShowBagForDebug();
        await Settle(0.25f);
        SaveShot(dir, "auto_09_bag");
        _game?.CloseOverlaysForDebug();

        _game?.JumpTo("ch1-gate");
        await Settle(0.50f);
        SaveShot(dir, "auto_05_confirm");
        _game?.CloseOverlaysForDebug();

        _game?.ShowBlackForDebug("黑屏切换场景：火花塔底");
        await Settle(0.30f);
        SaveShot(dir, "auto_06_black");
        _game?.CloseOverlaysForDebug();

        _game?.ShowEndingForDebug("ch1-end-stay");
        await Settle(0.35f);
        SaveShot(dir, "auto_07_ending");

        OpenSettings();
        await Settle(0.30f);
        SaveShot(dir, "auto_08_settings");

        GD.Print("[shots] 批量截图完成，共 8 张");
        GetTree().Quit();
    }

    private async Task Settle(float seconds)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (seconds > 0f)
            await ToSignal(GetTree().CreateTimer(seconds), Timer.SignalName.Timeout);
    }

    private void SaveShot(string dir, string name)
    {
        Image img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng($"{dir}/{name}.png");
        GD.Print($"[shot] {name} err={err} {img.GetWidth()}x{img.GetHeight()}");
    }

    private async Task FadeQuit()
    {
        await ToSignal(GetTree().CreateTimer(3.0), Timer.SignalName.Timeout);
        GD.Print("[fade] quit");
        GetTree().Quit();
    }

    private async Task ShotDialog()
    {
        StartGame(false);
        _game?.EnterCh2ForDebug();
        _game?.JumpTo("ch2-gatekeeper");

        await ToSignal(GetTree().CreateTimer(0.35), Timer.SignalName.Timeout);
        _game?.DebugAdvanceStory();
        await ToSignal(GetTree().CreateTimer(0.45), Timer.SignalName.Timeout);

        Image img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng("res://.shot.png");
        GD.Print($"[shot] dialog err={err}");
        GetTree().Quit();
    }

    private async Task Shot2()
    {
        StartGame(false);
        _game?.EnterCh2ForDebug();
        _game?.JumpTo("ch2-girl");

        await ToSignal(GetTree().CreateTimer(0.35), Timer.SignalName.Timeout);
        _game?.DebugAdvanceStory();      // 补全当前页打字
        await ToSignal(GetTree().CreateTimer(0.15), Timer.SignalName.Timeout);
        _game?.DebugAdvanceStory();      // 翻页 → 出选项
        await ToSignal(GetTree().CreateTimer(0.30), Timer.SignalName.Timeout);
        _game?.ShowToastForDebug("获得　抗辐射药");
        await ToSignal(GetTree().CreateTimer(0.35), Timer.SignalName.Timeout);

        Image img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng("res://.shot.png");
        GD.Print($"[shot] shot2 err={err} {img.GetWidth()}x{img.GetHeight()}");
        GetTree().Quit();
    }

    private async Task ShotAndQuit()
    {
        await ToSignal(GetTree().CreateTimer(1.2), Timer.SignalName.Timeout);
        Image img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng("res://.shot.png");
        GD.Print($"[shot] err={err} size={img.GetWidth()}x{img.GetHeight()}");
        GetTree().Quit();
    }

    private static bool IsArg(string flag)
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Length == 0) args = OS.GetCmdlineArgs();
        return Array.IndexOf(args, flag) >= 0;
    }

    private static string? ArgValue(string prefix)
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Length == 0) args = OS.GetCmdlineArgs();
        foreach (string a in args)
            if (a.StartsWith(prefix + "=", StringComparison.Ordinal))
                return a[(prefix.Length + 1)..];
        return null;
    }
}
