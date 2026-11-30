using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 横版场景（横向滚动）：角色左右走动，相机跟随并在两端夹住，
/// 靠近物件高亮，按 E 交互。美术到位前用色块占位。
/// </summary>
public partial class WalkView : Control
{
    public const float ScreenW = 1920f;
    private const float FloorY = 812f;
    /// <summary>角色占屏高约 30%（策划要求 1/4–1/3）。</summary>
    private const float ActorW = 120f;
    private const float ActorH = 320f;
    private const float Speed = 560f;
    private const float Edge = 90f;
    private const float Reach = 110f;

    public event Action<InteractableDef>? Interacted;

    private Control _world = null!;
    private ColorRect _bg = null!;
    private ColorRect _floorFill = null!;
    private ColorRect _floorLine = null!;
    private Control _actor = null!;
    private Label _prompt = null!;
    private Label _locationLabel = null!;
    private Label _areaLabel = null!;

    private readonly List<(InteractableDef def, Control node, Label label)> _marks = new();
    private readonly List<ColorRect> _dashes = new();

    private float _levelW = ScreenW;
    private float _x = 960f;
    private float _camX;
    private InteractableDef? _near;
    private string _curKey = "";
    private readonly Dictionary<string, float> _remember = new();

    public bool Active { get; set; } = true;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _world = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_world);

        _bg = new ColorRect
        {
            Color = new Color(0.10f, 0.11f, 0.13f),
            Position = Vector2.Zero,
            Size = new Vector2(ScreenW, 1080),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _world.AddChild(_bg);

        _floorFill = new ColorRect
        {
            Color = new Color(0.10f, 0.11f, 0.13f),
            Position = new Vector2(0, FloorY),
            Size = new Vector2(ScreenW, 1080 - FloorY),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _world.AddChild(_floorFill);

        _floorLine = new ColorRect
        {
            Color = new Color(0.22f, 0.23f, 0.26f),
            Position = new Vector2(0, FloorY),
            Size = new Vector2(ScreenW, 4),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _world.AddChild(_floorLine);

        _actor = new Control { Position = new Vector2(_x, FloorY - ActorH), Size = new Vector2(ActorW, ActorH) };
        _actor.AddChild(new ColorRect
        {
            Color = new Color(0.72f, 0.56f, 0.32f),
            Size = new Vector2(ActorW, ActorH),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        _actor.AddChild(new ColorRect
        {
            Color = new Color(0.95f, 0.85f, 0.55f),
            Position = new Vector2(ActorW * 0.25f, ActorH * 0.12f),
            Size = new Vector2(ActorW * 0.5f, ActorH * 0.11f),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        _world.AddChild(_actor);

        _prompt = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(220, 36),
        };
        _prompt.AddThemeFontSizeOverride("font_size", 24);
        _prompt.AddThemeColorOverride("font_color", new Color(0.95f, 0.90f, 0.70f));
        _world.AddChild(_prompt);

        _locationLabel = new Label
        {
            Position = new Vector2(60, 36),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _locationLabel.AddThemeFontSizeOverride("font_size", 30);
        _locationLabel.AddThemeColorOverride("font_color", new Color(0.82f, 0.86f, 0.90f, 0.85f));
        AddChild(_locationLabel);

        _areaLabel = new Label
        {
            Position = new Vector2(60, 78),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _areaLabel.AddThemeFontSizeOverride("font_size", 18);
        _areaLabel.AddThemeColorOverride("font_color", new Color(0.48f, 0.56f, 0.64f));
        AddChild(_areaLabel);
    }

    public void Setup(LocationDef location, IEnumerable<InteractableDef> items, string displayName)
    {
        // 离开上一个场景时记住站位，回来还站在原处
        if (!string.IsNullOrEmpty(_curKey)) _remember[_curKey] = _x;
        _curKey = location.Name;

        _locationLabel.Text = string.IsNullOrEmpty(displayName) ? location.Name : displayName;
        _areaLabel.Text = string.IsNullOrEmpty(location.AreaName) ? "" : $"— {location.AreaName} —";
        _bg.Color = BackgroundFor(location.Name);

        _levelW = Mathf.Max(1f, location.Width) * ScreenW;
        _bg.Size = new Vector2(_levelW, 1080f);
        _floorFill.Size = new Vector2(_levelW, 1080f - FloorY);
        _floorLine.Size = new Vector2(_levelW, 4);

        RebuildDashes();

        foreach ((InteractableDef _, Control node, Label _) in _marks)
        {
            _world.RemoveChild(node);
            node.QueueFree();
        }
        _marks.Clear();

        foreach (InteractableDef it in items)
        {
            float mx = it.X / 100f * _levelW;
            var holder = new Control
            {
                Position = new Vector2(mx - 70, FloorY - 270),
                Size = new Vector2(140, 270),
                MouseFilter = MouseFilterEnum.Ignore,
            };

            holder.AddChild(new ColorRect
            {
                Color = new Color(0.30f, 0.34f, 0.40f),
                Position = new Vector2(66, 40),
                Size = new Vector2(8, 170),
                MouseFilter = MouseFilterEnum.Ignore,
            });
            holder.AddChild(new ColorRect
            {
                Color = new Color(0.55f, 0.68f, 0.82f, 0.85f),
                Position = new Vector2(38, 0),
                Size = new Vector2(64, 64),
                MouseFilter = MouseFilterEnum.Ignore,
            });

            var label = new Label
            {
                Text = it.Label,
                Position = new Vector2(0, 168),
                Size = new Vector2(140, 34),
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            label.AddThemeFontSizeOverride("font_size", 18);
            holder.AddChild(label);

            _world.AddChild(holder);
            _marks.Add((it, holder, label));
        }

        _x = _remember.TryGetValue(_curKey, out float last)
            ? Mathf.Clamp(last, Edge, _levelW - Edge)
            : Mathf.Clamp(_levelW * 0.42f, Edge, _levelW - Edge);
        _actor.Position = new Vector2(_x - ActorW / 2f, FloorY - ActorH);
        UpdateCamera();
        UpdateProximity();
    }

    private void RebuildDashes()
    {
        foreach (ColorRect d in _dashes)
        {
            _world.RemoveChild(d);
            d.QueueFree();
        }
        _dashes.Clear();

        for (float x = 120; x < _levelW - 40; x += 240)
        {
            var dash = new ColorRect
            {
                Color = new Color(0.30f, 0.31f, 0.35f),
                Position = new Vector2(x, FloorY + 10),
                Size = new Vector2(80, 3),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _world.AddChild(dash);
            _dashes.Add(dash);
        }
    }

    private static Color BackgroundFor(string name) => name switch
    {
        "保安室" => new Color(0.11f, 0.12f, 0.16f),
        "避难所一层" => new Color(0.13f, 0.14f, 0.18f),
        "会议室" => new Color(0.12f, 0.13f, 0.15f),
        "娱乐室" => new Color(0.14f, 0.12f, 0.12f),
        "地下一层" => new Color(0.09f, 0.10f, 0.12f),
        "地下二层控制室" => new Color(0.08f, 0.09f, 0.13f),
        _ => new Color(0.10f, 0.11f, 0.13f),
    };

    public override void _Process(double delta)
    {
        if (Active)
        {
            float dir = 0;
            if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left)) dir -= 1;
            if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) dir += 1;
            if (dir != 0)
            {
                _x = Mathf.Clamp(_x + dir * Speed * (float)delta, Edge, _levelW - Edge);
                _actor.Position = new Vector2(_x - ActorW / 2f, FloorY - ActorH);
                UpdateCamera();
                UpdateProximity();
            }
        }

        foreach ((InteractableDef def, Control node, Label label) in _marks)
        {
            bool near = _near != null && _near.Id == def.Id;
            node.Modulate = near ? new Color(1, 1, 1, 1) : new Color(1, 1, 1, 0.72f);
            label.AddThemeColorOverride("font_color",
                near ? new Color(0.95f, 0.90f, 0.70f) : new Color(0.70f, 0.76f, 0.82f));
        }
    }

    /// <summary>相机跟随，并把镜头夹在场景两端。</summary>
    private void UpdateCamera()
    {
        float maxCam = Mathf.Max(0, _levelW - ScreenW);
        _camX = Mathf.Clamp(_x - ScreenW * 0.5f, 0, maxCam);
        _world.Position = new Vector2(-_camX, 0);
    }

    private void UpdateProximity()
    {
        _near = null;
        float best = Reach;
        foreach ((InteractableDef def, Control node, Label _) in _marks)
        {
            float mx = def.X / 100f * _levelW;
            float d = Mathf.Abs(mx - _x);
            if (d < best)
            {
                best = d;
                _near = def;
            }
        }

        if (_near == null)
        {
            _prompt.Visible = false;
            return;
        }

        _prompt.Visible = true;
        _prompt.Text = $"[E] {_near.Label}";
        _prompt.Position = new Vector2(_near.X / 100f * _levelW - 110, FloorY - ActorH - 70);
    }

    /// <summary>调试用：把角色放到场景的某个比例位置（0-1）。</summary>
    public void SetPlayerRatio(float ratio)
    {
        _x = Mathf.Clamp(ratio * _levelW, Edge, _levelW - Edge);
        _actor.Position = new Vector2(_x - ActorW / 2f, FloorY - ActorH);
        UpdateCamera();
        UpdateProximity();
    }

    public string DebugState() => $"player={_x:F0}/{_levelW:F0} cam={_camX:F0}";

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Active || _near == null) return;
        if (@event is InputEventKey { Pressed: true, Echo: false } key &&
            (key.PhysicalKeycode == Key.E || key.Keycode == Key.Space))
        {
            Interacted?.Invoke(_near);
            GetViewport().SetInputAsHandled();
        }
    }
}
