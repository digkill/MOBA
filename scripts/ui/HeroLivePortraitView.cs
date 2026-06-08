using Godot;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

/// <summary>
/// Renders a hero GLB model inside a SubViewport for UI portrait slots.
/// </summary>
public partial class HeroLivePortraitView : Control
{
    [Export] public int ViewportPixelSize { get; set; } = 256;
    [Export] public bool SpinEnabled { get; set; }
    [Export] public float SpinSpeedDegrees { get; set; } = 18f;

    SubViewport? _viewport;
    TextureRect? _textureRect;
    Label? _fallbackLabel;
    Node3D? _sceneRoot;
    Camera3D? _camera;
    Node3D? _modelRoot;
    string _modelKey = "";
    float _spinAngle;
    HeroDefinition? _hero;

    public override void _Ready()
    {
        ClipContents = true;
        BuildViewport();
        if (_hero != null)
            ApplyHero(_hero);
    }

    public override void _Process(double delta)
    {
        if (!SpinEnabled || _modelRoot == null || !IsInstanceValid(_modelRoot) || _hero == null)
            return;

        _spinAngle += SpinSpeedDegrees * (float)delta;
        var portrait = _hero.PortraitSettings;
        Vector3 baseRotation = _hero.ModelRotationDegrees + portrait.ModelRotationDegrees;
        _modelRoot.RotationDegrees = new Vector3(
            baseRotation.X,
            baseRotation.Y + _spinAngle,
            baseRotation.Z);
    }

    public void SetHero(HeroDefinition? hero)
    {
        _hero = hero;
        if (IsNodeReady())
            ApplyHero(hero);
    }

    void BuildViewport()
    {
        var background = new ColorRect
        {
            Color = new Color(0.06f, 0.07f, 0.10f, 1f)
        };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        _textureRect = new TextureRect
        {
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize
        };
        _textureRect.SetAnchorsPreset(LayoutPreset.FullRect);
        _textureRect.Visible = false;
        AddChild(_textureRect);

        _fallbackLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _fallbackLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        _fallbackLabel.AddThemeFontSizeOverride("font_size", 42);
        _fallbackLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.82f, 0.55f, 1f));
        AddChild(_fallbackLabel);

        _viewport = new SubViewport
        {
            Name = "HeroPortraitViewport",
            Size = new Vector2I(ViewportPixelSize, ViewportPixelSize),
            TransparentBg = true,
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(_viewport);

        _sceneRoot = new Node3D { Name = "PortraitSceneRoot" };
        _viewport.AddChild(_sceneRoot);

        _camera = new Camera3D
        {
            Name = "PortraitCamera",
            Current = true,
            Fov = 22f
        };
        _sceneRoot.AddChild(_camera);

        var keyLight = new DirectionalLight3D
        {
            LightEnergy = 2.2f,
            RotationDegrees = new Vector3(-28f, 30f, 0f)
        };
        _sceneRoot.AddChild(keyLight);

        var fillLight = new OmniLight3D
        {
            LightEnergy = 0.9f,
            LightColor = new Color(0.62f, 0.74f, 1f, 1f),
            Position = new Vector3(-1.8f, 1.4f, 2.4f),
            OmniRange = 8f
        };
        _sceneRoot.AddChild(fillLight);

        var rimLight = new OmniLight3D
        {
            LightEnergy = 0.55f,
            LightColor = new Color(1f, 0.72f, 0.42f, 1f),
            Position = new Vector3(1.6f, 1.2f, -2.2f),
            OmniRange = 8f
        };
        _sceneRoot.AddChild(rimLight);

        if (_textureRect != null)
            _textureRect.Texture = _viewport.GetTexture();
    }

    void ApplyHero(HeroDefinition? hero)
    {
        if (_fallbackLabel != null)
        {
            _fallbackLabel.Text = string.IsNullOrWhiteSpace(hero?.DisplayName)
                ? "?"
                : hero!.DisplayName[..1].ToUpperInvariant();
        }

        if (hero == null || !hero.PortraitSettings.UseLivePortrait || string.IsNullOrWhiteSpace(hero.ModelPath))
        {
            ClearModel();
            ShowFallback(hero?.Portrait);
            return;
        }

        string portraitKey = BuildPortraitKey(hero);
        if (_modelRoot != null && _modelKey == portraitKey && IsInstanceValid(_modelRoot))
        {
            ShowLiveTexture();
            return;
        }

        ClearModel();

        if (_sceneRoot == null)
            return;

        _modelRoot = HeroPortraitRig.SpawnModel(hero, _sceneRoot);
        if (_modelRoot == null)
        {
            ShowFallback(hero.Portrait);
            return;
        }

        HeroPortraitRig.FitCamera(_camera!, hero, _modelRoot);
        _modelKey = portraitKey;
        _spinAngle = 0f;
        ShowLiveTexture();
    }

    static string BuildPortraitKey(HeroDefinition hero)
    {
        var portrait = hero.PortraitSettings;
        return $"{hero.HeroId}:{hero.ModelPath}:{portrait.ModelOffset}:{portrait.ModelRotationDegrees}:{portrait.ModelScaleMultiplier}:{portrait.CameraOffset}:{portrait.LookAtOffset}:{portrait.CameraFov}";
    }

    void ShowLiveTexture()
    {
        if (_textureRect != null)
        {
            _textureRect.Texture = _viewport?.GetTexture();
            _textureRect.Visible = _textureRect.Texture != null;
        }

        if (_fallbackLabel != null)
            _fallbackLabel.Visible = !(_textureRect?.Visible ?? false);
    }

    void ShowFallback(Texture2D? staticPortrait)
    {
        if (_textureRect != null)
        {
            _textureRect.Texture = staticPortrait;
            _textureRect.Visible = staticPortrait != null;
        }

        if (_fallbackLabel != null)
            _fallbackLabel.Visible = !(_textureRect?.Visible ?? false);
    }

    void ClearModel()
    {
        if (_modelRoot != null && IsInstanceValid(_modelRoot))
            _modelRoot.QueueFree();

        _modelRoot = null;
        _modelKey = "";
        _spinAngle = 0f;
    }
}
