using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 背包：左侧物品格子，右侧固定描述区（策划第 6 条）。
/// 按钮或 B 键开关，Esc 关闭；悬停左侧格子时右侧显示对应描述。
/// </summary>
public partial class InventoryPanel : Control
{
    private ChapterData? _chapter;
    private Inventory? _inv;

    private Panel _panel = null!;
    private Control _grid = null!;
    private Label _empty = null!;

    private Panel _detail = null!;
    private Label _detailName = null!;
    private Label _detailKind = null!;
    private Label _detailDesc = null!;

    private readonly Dictionary<string, Control> _slots = new();

    private const int Cols = 3;
    private const float SlotW = 236f;
    private const float SlotH = 118f;
    private const float Gap = 16f;
    private const float GridX = 44f;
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
            Position = new Vector2(250, 150),
            Size = new Vector2(1420, 780),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _panel.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.06f, 0.07f, 0.09f, 0.99f), new Color(0.45f, 0.58f, 0.70f, 0.65f), 8));
        AddChild(_panel);

        var title = new Label { Text = "背包", Position = new Vector2(44, 30) };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.95f));
        _panel.AddChild(title);

        var sub = new Label
        {
            Text = "任务物品　·　悬停查看描述　·　Esc 关闭",
            Position = new Vector2(44, 80),
        };
        sub.AddThemeFontSizeOverride("font_size", 17);
        sub.AddThemeColorOverride("font_color", new Color(0.50f, 0.56f, 0.62f));
        _panel.AddChild(sub);

        _grid = new Control { Position = new Vector2(GridX, GridY), MouseFilter = MouseFilterEnum.Ignore };
        _panel.AddChild(_grid);

        _empty = new Label
        {
            Text = "还没有获得任何东西。",
            Position = new Vector2(GridX + 8, GridY + 10),
            Visible = false,
        };
        _empty.AddThemeFontSizeOverride("font_size", 22);
        _empty.AddThemeColorOverride("font_color", new Color(0.48f, 0.52f, 0.58f));
        _panel.AddChild(_empty);

        BuildDetail();
    }

    private void BuildDetail()
    {
        _detail = new Panel
        {
            Position = new Vector2(820, 108),
            Size = new Vector2(556, 640),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _detail.AddThemeStyleboxOverride("panel",
            UiTheme.Panel(new Color(0.09f, 0.10f, 0.13f, 1f), new Color(0.32f, 0.39f, 0.47f, 0.85f), 6));
        _panel.AddChild(_detail);

        _detailName = new Label
        {
            Text = "",
            Position = new Vector2(28, 24),
            Size = new Vector2(500, 40),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipText = true,
        };
        _detailName.AddThemeFontSizeOverride("font_size", 28);
        _detailName.AddThemeColorOverride("font_color", new Color(0.94f, 0.89f, 0.72f));
        _detail.AddChild(_detailName);

        _detailKind = new Label
        {
            Text = "",
            Position = new Vector2(28, 70),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _detailKind.AddThemeFontSizeOverride("font_size", 17);
        _detailKind.AddThemeColorOverride("font_color", new Color(0.55f, 0.63f, 0.70f));
        _detail.AddChild(_detailKind);

        var rule = new ColorRect
        {
            Color = new Color(0.28f, 0.34f, 0.40f, 0.8f),
            Position = new Vector2(28, 106),
            Size = new Vector2(500, 2),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _detail.AddChild(rule);

        // 公告这类信息物品全文较长，描述区要能滚动
        var scroll = new ScrollContainer
        {
            Position = new Vector2(20, 118),
            Size = new Vector2(516, 500),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _detail.AddChild(scroll);

        _detailDesc = new Label
        {
            Text = "",
            CustomMinimumSize = new Vector2(492, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Top,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _detailDesc.AddThemeFontSizeOverride("font_size", 20);
        _detailDesc.AddThemeColorOverride("font_color", new Color(0.82f, 0.86f, 0.90f));
        scroll.AddChild(_detailDesc);
    }

    public bool IsOpen => Visible;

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

        if (_chapter == null || _inv == null) return;

        List<string> ids = _inv.Ids.ToList();
        bool any = false;
        int i = 0;
        foreach (string id in ids)
        {
            ItemDef? def = ItemDb.Get(id) ?? _chapter.Item(id);
            if (def == null) continue;
            any = true;

            int col = i % Cols;
            int row = i / Cols;
            var pos = new Vector2(col * (SlotW + Gap), row * (SlotH + Gap));
            _grid.AddChild(BuildSlot(def, _inv.Get(id), pos));
            i++;
        }

        _empty.Visible = !any;

        // 默认选中第一件，右侧不留空
        if (any)
        {
            string first = ids.First(id => (ItemDb.Get(id) ?? _chapter.Item(id)) != null);
            ItemDef? def = ItemDb.Get(first) ?? _chapter.Item(first);
            if (def != null) ShowDetail(def, _inv.Get(first));
        }
        else
        {
            _detailName.Text = "";
            _detailKind.Text = "";
            _detailDesc.Text = "背包是空的。";
        }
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
            Position = new Vector2(14, 18),
            Size = new Vector2(52, 52),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        slot.AddChild(icon);

        var badge = new Label
        {
            Text = KindMark(def.Kind),
            Position = new Vector2(14, 18),
            Size = new Vector2(52, 52),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        badge.AddThemeFontSizeOverride("font_size", 20);
        badge.AddThemeColorOverride("font_color", new Color(0.08f, 0.09f, 0.11f));
        slot.AddChild(badge);

        var name = new Label
        {
            Text = def.Name,
            Position = new Vector2(78, 20),
            Size = new Vector2(SlotW - 90, 32),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipText = true,
        };
        name.AddThemeFontSizeOverride("font_size", 20);
        name.AddThemeColorOverride("font_color", new Color(0.88f, 0.91f, 0.94f));
        slot.AddChild(name);

        var kind = new Label
        {
            Text = $"{KindLabel(def.Kind)}　×{count}",
            Position = new Vector2(78, 56),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        kind.AddThemeFontSizeOverride("font_size", 16);
        kind.AddThemeColorOverride("font_color", new Color(0.55f, 0.62f, 0.70f));
        slot.AddChild(kind);

        slot.MouseEntered += () =>
        {
            ShowDetail(def, count);
            slot.AddThemeStyleboxOverride("panel",
                UiTheme.Panel(new Color(0.16f, 0.19f, 0.23f, 1f), new Color(0.86f, 0.72f, 0.40f, 0.95f), 6));
        };
        slot.MouseExited += () =>
        {
            slot.AddThemeStyleboxOverride("panel",
                UiTheme.Panel(new Color(0.11f, 0.13f, 0.16f, 1f), new Color(0.34f, 0.42f, 0.50f, 0.8f), 6));
        };

        _slots[def.Id] = slot;
        return slot;
    }

    private void ShowDetail(ItemDef def, int count)
    {
        _detailName.Text = def.Name;
        _detailKind.Text = $"{KindLabel(def.Kind)}　持有 {count}";
        _detailDesc.Text = string.IsNullOrEmpty(def.Desc) ? "（暂无描述）" : def.Desc;
    }

    /// <summary>调试用：让右侧固定展示某件物品（截图验证）。</summary>
    public void SelectForDebug(string itemId)
    {
        ItemDef? def = ItemDb.Get(itemId) ?? _chapter?.Item(itemId);
        if (def == null) return;
        ShowDetail(def, _inv?.Get(itemId) ?? 0);
    }

    public void Toggle()
    {
        Visible = !Visible;
        if (Visible)
        {
            Rebuild();
            MoveToFront();
        }
    }

    public void Close() => Visible = false;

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
