using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 背包：只展示当前持有的任务物品。点背包按钮或 Esc 关闭，悬停物品出描述。
/// </summary>
public partial class InventoryPanel : Control
{
    private ChapterData? _chapter;
    private Inventory? _inv;

    private Panel _panel = null!;
    private Control _grid = null!;
    private Label _empty = null!;
    private Panel _tip = null!;
    private Label _tipName = null!;
    private Label _tipKind = null!;
    private Label _tipDesc = null!;

    private readonly Dictionary<string, Control> _slots = new();
    private const int Cols = 4;
    private const float SlotW = 236f;
    private const float SlotH = 128f;
    private const float Gap = 18f;
    private const float GridX = 56f;
    private const float GridY = 132f;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1920, 1080);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ZIndex = 45;

        var dim = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.80f),
            Position = Vector2.Zero,
            Size = new Vector2(1920, 1080),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(dim);

        _panel = new Panel
        {
            Position = new Vector2(310, 150),
            Size = new Vector2(1300, 780),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.06f, 0.07f, 0.09f, 0.99f), new Color(0.45f, 0.58f, 0.70f, 0.65f), 8));
        AddChild(_panel);

        var title = new Label { Text = "背包", Position = new Vector2(56, 34) };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.95f));
        _panel.AddChild(title);

        var sub = new Label { Text = "任务物品　·　悬停查看描述　·　Esc 关闭", Position = new Vector2(56, 84) };
        sub.AddThemeFontSizeOverride("font_size", 17);
        sub.AddThemeColorOverride("font_color", new Color(0.50f, 0.56f, 0.62f));
        _panel.AddChild(sub);

        _grid = new Control { Position = new Vector2(GridX, GridY), MouseFilter = MouseFilterEnum.Ignore };
        _panel.AddChild(_grid);

        _empty = new Label
        {
            Text = "还没有获得任何东西。",
            Position = new Vector2(56, 160),
            Visible = false,
        };
        _empty.AddThemeFontSizeOverride("font_size", 22);
        _empty.AddThemeColorOverride("font_color", new Color(0.48f, 0.52f, 0.58f));
        _panel.AddChild(_empty);

        BuildTooltip();
    }

    private void BuildTooltip()
    {
        _tip = new Panel
        {
            Size = new Vector2(440, 190),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 5,
        };
        _tip.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.10f, 0.11f, 0.14f, 0.99f), new Color(0.62f, 0.68f, 0.76f, 0.75f), 6));
        AddChild(_tip);

        _tipName = new Label { Position = new Vector2(18, 14) };
        _tipName.AddThemeFontSizeOverride("font_size", 24);
        _tipName.AddThemeColorOverride("font_color", new Color(0.92f, 0.88f, 0.72f));
        _tip.AddChild(_tipName);

        _tipKind = new Label { Position = new Vector2(18, 50) };
        _tipKind.AddThemeFontSizeOverride("font_size", 16);
        _tipKind.AddThemeColorOverride("font_color", new Color(0.55f, 0.63f, 0.70f));
        _tip.AddChild(_tipKind);

        _tipDesc = new Label
        {
            Position = new Vector2(18, 82),
            Size = new Vector2(404, 96),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _tipDesc.AddThemeFontSizeOverride("font_size", 18);
        _tipDesc.AddThemeColorOverride("font_color", new Color(0.84f, 0.87f, 0.90f));
        _tip.AddChild(_tipDesc);
    }

    public bool IsOpen => Visible;

    /// <summary>调试用：强制显示某个物品的悬停描述（截图验证 tooltip）。</summary>
    public void ShowTipForDebug(string itemId)
    {
        if (!_slots.TryGetValue(itemId, out Control? slot)) return;
        ItemDef? def = ItemDb.Get(itemId) ?? _chapter?.Item(itemId);
        if (def == null) return;
        // 刚 Rebuild 完还没走布局，GlobalPosition 不可靠，按父子偏移算绝对位置
        Vector2 pos = _panel.Position + _grid.Position + slot.Position;
        ShowTip(def, _inv?.Get(itemId) ?? 0, pos);
    }

    public void Configure(ChapterData chapter, Inventory inv)
    {
        _chapter = chapter;
        _inv = inv;
        Rebuild();
    }

    private void Rebuild()
    {
        foreach (Node child in _grid.GetChildren())
        {
            _grid.RemoveChild(child);
            child.QueueFree();
        }
        _slots.Clear();
        _tip.Visible = false;

        if (_chapter == null || _inv == null) return;

        List<string> ids = _inv.Ids.ToList();
        bool any = false;
        int i = 0;
        foreach (string id in ids)
        {
            ItemDef? def = ItemDb.Get(id) ?? _chapter.Item(id);
            if (def == null) continue;      // 数据里没定义的物品不展示
            any = true;

            int col = i % Cols;
            int row = i / Cols;
            var pos = new Vector2(col * (SlotW + Gap), row * (SlotH + Gap));
            _grid.AddChild(BuildSlot(def, _inv.Get(id), pos));
            i++;
        }

        _empty.Visible = !any;
    }

    private Control BuildSlot(ItemDef def, int count, Vector2 pos)
    {
        var slot = new Panel
        {
            Position = pos,
            Size = new Vector2(SlotW, SlotH),
            MouseFilter = MouseFilterEnum.Stop,
        };
        slot.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.11f, 0.13f, 0.16f, 1f), new Color(0.34f, 0.42f, 0.50f, 0.8f), 6));

        var icon = new ColorRect
        {
            Color = KindColor(def.Kind),
            Position = new Vector2(16, 20),
            Size = new Vector2(56, 56),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        slot.AddChild(icon);

        var badge = new Label
        {
            Text = KindMark(def.Kind),
            Position = new Vector2(16, 20),
            Size = new Vector2(56, 56),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        badge.AddThemeFontSizeOverride("font_size", 22);
        badge.AddThemeColorOverride("font_color", new Color(0.08f, 0.09f, 0.11f));
        slot.AddChild(badge);

        var name = new Label
        {
            Text = def.Name,
            Position = new Vector2(84, 22),
            Size = new Vector2(SlotW - 96, 34),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipText = true,
        };
        name.AddThemeFontSizeOverride("font_size", 20);
        name.AddThemeColorOverride("font_color", new Color(0.88f, 0.91f, 0.94f));
        slot.AddChild(name);

        var kind = new Label
        {
            Text = $"{KindLabel(def.Kind)}　×{count}",
            Position = new Vector2(84, 58),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        kind.AddThemeFontSizeOverride("font_size", 16);
        kind.AddThemeColorOverride("font_color", new Color(0.55f, 0.62f, 0.70f));
        slot.AddChild(kind);

        slot.MouseEntered += () => ShowTip(def, count, slot.GlobalPosition);
        slot.MouseExited += () => _tip.Visible = false;
        _slots[def.Id] = slot;
        return slot;
    }

    private void ShowTip(ItemDef def, int count, Vector2 global)
    {
        _tipName.Text = def.Name;
        _tipKind.Text = $"{KindLabel(def.Kind)}　持有 {count}";
        _tipDesc.Text = string.IsNullOrEmpty(def.Desc) ? "（暂无描述）" : def.Desc;

        // 贴在被悬停格子的上方，超出上边界就放到下方
        var tipPos = new Vector2(global.X + 20, global.Y - 200);
        if (tipPos.Y < 160) tipPos.Y = global.Y + SlotH + 10;
        tipPos.X = Mathf.Min(tipPos.X, 1920 - 460);
        _tip.Position = tipPos;
        _tip.Visible = true;
        _tip.MoveToFront();
    }

    public void Toggle()
    {
        Visible = !Visible;
        if (Visible)
        {
            Rebuild();
            MoveToFront();
        }
        else
        {
            _tip.Visible = false;
        }
    }

    public void Close()
    {
        Visible = false;
        _tip.Visible = false;
    }

    private static Color KindColor(string kind) => kind switch
    {
        "key" => new Color(0.82f, 0.66f, 0.30f),
        "consumable" => new Color(0.42f, 0.70f, 0.46f),
        "info" => new Color(0.44f, 0.60f, 0.82f),
        _ => new Color(0.55f, 0.55f, 0.58f),
    };

    private static string KindMark(string kind) => kind switch
    {
        "key" => "关",
        "consumable" => "耗",
        "info" => "信",
        _ => "物",
    };

    private static string KindLabel(string kind) => kind switch
    {
        "key" => "关键物品",
        "consumable" => "消耗品",
        "info" => "信息",
        _ => "物品",
    };
}
