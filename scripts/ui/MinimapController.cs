using Godot;
using System.Collections.Generic;
using AetherSurge.Core;
using AetherSurge.Camera;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

/// <summary>
/// Live minimap in bottom-left corner.
///
/// Features:
///   • Renders the actual map from a top-down camera via SubViewport
///   • Hero icons: team-colored circles with white outline for player hero
///   • Towers: small squares, team-colored
///   • Creeps: tiny dots
///   • Ancients: diamond markers
///   • Camera frustum outline matching visible ground area
///   • Left-click / drag: moves camera to that world position
///   • Right-click: issues move command to hero at that position
///   • Alt+click: ping (visual marker)
///
/// Positioned: bottom-left, above the HUD bottom bar.
/// </summary>
public partial class MinimapController : Control
{
    [Export] public new int Size { get; set; } = 260;
    [Export] public float WorldSize { get; set; } = GameConfig.MapSize;
    [Export(PropertyHint.Range, "0,1,0.01")] public float MapOpacity { get; set; } = 0.55f;

    GameCamera? _camera;
    HeroController? _playerHero;
    SubViewport? _mapViewport;
    Camera3D? _mapCamera;

    bool _isDraggingCamera;
    readonly List<EntityDot> _dots = new();
    readonly List<PingMarker> _pings = new();

    static readonly Color BorderColor   = new(0.08f, 0.08f, 0.06f);
    static readonly Color FrustumColor  = new(1f, 1f, 1f, 0.55f);

    static readonly Color RadiantHero   = new(0.15f, 0.90f, 0.25f);
    static readonly Color DireHero      = new(0.95f, 0.18f, 0.18f);
    static readonly Color RadiantTower  = new(0.25f, 0.70f, 0.30f);
    static readonly Color DireTower     = new(0.75f, 0.25f, 0.25f);
    static readonly Color RadiantCreep  = new(0.30f, 0.55f, 0.30f);
    static readonly Color DireCreep     = new(0.55f, 0.30f, 0.30f);
    static readonly Color RadiantAncient = new(0.20f, 0.80f, 0.35f);
    static readonly Color DireAncient   = new(0.85f, 0.20f, 0.20f);
    static readonly Color PlayerMarker  = new(1f, 1f, 1f);
    static readonly Color PingColor     = new(1f, 0.85f, 0.15f);

    [Signal] public delegate void MinimapRightClickEventHandler(Vector3 worldPos);

    struct EntityDot
    {
        public Vector3 WorldPos;
        public Color Col;
        public float Radius;
        public bool IsSquare;  // towers
        public bool IsDiamond; // ancients
        public bool IsPlayerHero;
    }

    struct PingMarker
    {
        public Vector2 Pos;
        public float Life;
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(Size, Size);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Arrow;
        SetupTopDownViewport();
        UpdateTopDownViewportSize();
        Resized += UpdateTopDownViewportSize;
    }

    public void Setup(GameCamera camera, HeroController? playerHero = null)
    {
        _camera = camera;
        _playerHero = playerHero;
    }

    /// <summary>
    /// Returns the global screen-space rect of this minimap (for edge pan blocking).
    /// </summary>
    public Rect2 GetScreenRect() => GetGlobalRect();

    public override void _Process(double delta)
    {
        CollectEntities();
        UpdatePings((float)delta);
        QueueRedraw();
    }

    // ── Drawing ──

    public override void _Draw()
    {
        DrawLiveMap();
        DrawEntities();
        DrawCameraFrustum();
        DrawPings();
        DrawBorder();
    }

    void DrawLiveMap()
    {
        DrawRect(new Rect2(0, 0, Size, Size), new Color(0.03f, 0.04f, 0.035f, 1f));

        var texture = _mapViewport?.GetTexture();
        if (texture != null)
        {
            DrawTextureRect(
                texture,
                new Rect2(0, 0, Size, Size),
                false,
                new Color(1f, 1f, 1f, MapOpacity)
            );
            return;
        }

        DrawRect(new Rect2(0, 0, Size, Size), new Color(0.05f, 0.07f, 0.06f));
    }

    void DrawEntities()
    {
        // Draw in order: creeps → towers → ancients → heroes (heroes on top)
        foreach (var dot in _dots)
        {
            if (dot.IsPlayerHero || dot.IsDiamond) continue;
            if (!dot.IsSquare) continue;
            DrawEntityDot(dot);
        }
        foreach (var dot in _dots)
        {
            if (dot.IsPlayerHero || dot.IsDiamond || dot.IsSquare) continue;
            DrawEntityDot(dot);
        }
        foreach (var dot in _dots)
        {
            if (!dot.IsDiamond) continue;
            DrawEntityDot(dot);
        }
        foreach (var dot in _dots)
        {
            if (!dot.IsPlayerHero && dot.Radius <= 4.5f) continue;
            if (dot.IsDiamond || dot.IsSquare) continue;
            DrawEntityDot(dot);
        }
    }

    void DrawEntityDot(EntityDot dot)
    {
        Vector2 pos = WorldToMinimap(dot.WorldPos);

        if (dot.IsSquare)
        {
            float half = dot.Radius;
            DrawRect(new Rect2(pos.X - half, pos.Y - half, half * 2, half * 2), dot.Col);
        }
        else if (dot.IsDiamond)
        {
            float r = dot.Radius;
            var pts = new Vector2[]
            {
                pos + new Vector2(0, -r),
                pos + new Vector2(r, 0),
                pos + new Vector2(0, r),
                pos + new Vector2(-r, 0)
            };
            DrawColoredPolygon(pts, dot.Col);
            DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] },
                dot.Col.Lightened(0.3f), 1.5f);
        }
        else
        {
            // Circle
            if (dot.IsPlayerHero)
            {
                DrawCircle(pos, dot.Radius + 2f, PlayerMarker);
                DrawCircle(pos, dot.Radius, dot.Col);

                // Small direction arrow
                DrawLine(pos, pos + new Vector2(0, -dot.Radius - 3), PlayerMarker, 2f);
            }
            else
            {
                DrawCircle(pos, dot.Radius, dot.Col);
            }
        }
    }

    void DrawCameraFrustum()
    {
        if (_camera == null) return;

        Rect2 groundRect = _camera.GetVisibleGroundRect();

        Vector2 tl = WorldToMinimap(new Vector3(groundRect.Position.X, 0, groundRect.Position.Y));
        Vector2 tr = WorldToMinimap(new Vector3(groundRect.End.X, 0, groundRect.Position.Y));
        Vector2 bl = WorldToMinimap(new Vector3(groundRect.Position.X, 0, groundRect.End.Y));
        Vector2 br = WorldToMinimap(new Vector3(groundRect.End.X, 0, groundRect.End.Y));

        var pts = new[] { tl, tr, br, bl, tl };
        DrawPolyline(pts, FrustumColor, 1.5f);
    }

    void DrawPings()
    {
        foreach (var ping in _pings)
        {
            float alpha = Mathf.Clamp(ping.Life / 2f, 0, 1);
            float r = 8f + (2f - ping.Life) * 6f;
            var col = new Color(PingColor.R, PingColor.G, PingColor.B, alpha);
            DrawCircle(ping.Pos, r, new Color(col.R, col.G, col.B, alpha * 0.3f));
            DrawArc(ping.Pos, r, 0, Mathf.Tau, 24, col, 2f);
        }
    }

    void DrawBorder()
    {
        // Thick dark border like Dota 2
        float bw = 3f;
        DrawRect(new Rect2(0, 0, Size, Size), BorderColor, false, bw);
        // Inner thin bright line
        DrawRect(new Rect2(bw / 2, bw / 2, Size - bw, Size - bw),
            new Color(0.3f, 0.3f, 0.25f, 0.5f), false, 1f);
    }

    void SetupTopDownViewport()
    {
        if (_mapViewport != null)
            return;

        _mapViewport = new SubViewport();
        _mapViewport.Name = "MinimapViewport";
        _mapViewport.TransparentBg = false;
        _mapViewport.HandleInputLocally = false;
        _mapViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        AddChild(_mapViewport);

        _mapCamera = new Camera3D();
        _mapCamera.Name = "MinimapCamera";
        _mapCamera.Projection = Camera3D.ProjectionType.Orthogonal;
        _mapCamera.Size = WorldSize * 1.02f;
        _mapCamera.Position = new Vector3(0, Mathf.Max(WorldSize, 320f), 0);
        _mapCamera.RotationDegrees = new Vector3(-90f, 180f, 0f);
        _mapCamera.Near = 0.05f;
        _mapCamera.Far = Mathf.Max(2000f, WorldSize * 8f);
        _mapCamera.Current = true;
        _mapViewport.AddChild(_mapCamera);

        CallDeferred(nameof(RefreshViewportWorld));
    }

    void RefreshViewportWorld()
    {
        if (_mapViewport == null)
            return;

        _mapViewport.World3D = GetViewport().World3D;
    }

    void UpdateTopDownViewportSize()
    {
        if (_mapViewport == null)
            return;

        Vector2 controlSize = base.Size;
        int drawSize = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(controlSize.X, controlSize.Y)));
        if (drawSize <= 1)
            drawSize = Size;

        _mapViewport.Size = new Vector2I(drawSize, drawSize);
    }

    // ── Entity collection ──

    void CollectEntities()
    {
        _dots.Clear();
        var gm = GameManager.Instance;
        if (gm == null) return;

        foreach (var entity in gm.GetEntities())
        {
            if (!entity.IsAlive) continue;
            var pos = entity.GlobalPosition;

            if (entity is HeroController hero)
            {
                bool isPlayer = hero == _playerHero;
                _dots.Add(new EntityDot
                {
                    WorldPos = pos,
                    Col = entity.Team == Team.Radiant ? RadiantHero : DireHero,
                    Radius = isPlayer ? 5.5f : 4.5f,
                    IsPlayerHero = isPlayer
                });
            }
            else if (entity is Structures.TowerController)
            {
                _dots.Add(new EntityDot
                {
                    WorldPos = pos,
                    Col = entity.Team == Team.Radiant ? RadiantTower : DireTower,
                    Radius = 3.5f,
                    IsSquare = true
                });
            }
            else if (entity is Structures.AncientController)
            {
                _dots.Add(new EntityDot
                {
                    WorldPos = pos,
                    Col = entity.Team == Team.Radiant ? RadiantAncient : DireAncient,
                    Radius = 6f,
                    IsDiamond = true
                });
            }
            else // creeps and other
            {
                _dots.Add(new EntityDot
                {
                    WorldPos = pos,
                    Col = entity.Team == Team.Radiant ? RadiantCreep : DireCreep,
                    Radius = 1.8f
                });
            }
        }
    }

    void UpdatePings(float dt)
    {
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            var p = _pings[i];
            p.Life -= dt;
            _pings[i] = p;
            if (p.Life <= 0) _pings.RemoveAt(i);
        }
    }

    // ── Input ──

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                _isDraggingCamera = mb.Pressed;
                if (mb.Pressed)
                {
                    JumpCamera(mb.Position);
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                // Right-click on minimap → move hero command
                Vector3 worldPos = MinimapToWorld(mb.Position);
                EmitSignal(SignalName.MinimapRightClick, worldPos);
                AddPing(mb.Position);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion mm && _isDraggingCamera)
        {
            JumpCamera(mm.Position);
            GetViewport().SetInputAsHandled();
        }
    }

    void JumpCamera(Vector2 localPos)
    {
        _camera?.JumpTo(MinimapToWorld(localPos));
    }

    void AddPing(Vector2 localPos)
    {
        _pings.Add(new PingMarker { Pos = localPos, Life = 3f });
    }

    // ── Coordinate transforms ──

    Vector2 WorldToMinimap(Vector3 world)
    {
        float half = WorldSize / 2f;
        float x = Size - ((world.X + half) / WorldSize * Size);
        float y = Size - ((world.Z + half) / WorldSize * Size);
        return new Vector2(Mathf.Clamp(x, 0, Size), Mathf.Clamp(y, 0, Size));
    }

    Vector3 MinimapToWorld(Vector2 local)
    {
        float half = WorldSize / 2f;
        return new Vector3(
            (1f - (local.X / Size)) * WorldSize - half,
            0,
            (1f - (local.Y / Size)) * WorldSize - half
        );
    }
}
