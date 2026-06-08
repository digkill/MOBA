using Godot;
using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using AetherSurge.Heroes;
using AetherSurge.UI;

namespace AetherSurge.Dev;

/// <summary>
/// Editor scene for tuning hero portrait transforms. Open scenes/dev/HeroPortraitEditor.tscn,
/// select PortraitTuning and rotate/move it with the 3D gizmo, then click Save To Hero Json.
/// </summary>
[Tool]
public partial class HeroPortraitEditor : Node3D
{
    const string PortraitTuningPath = "PortraitTuning";
    const string PortraitCameraPath = "PortraitCamera";

    [Export] public string HeroId { get; set; } = "butcher";

    [ExportGroup("Portrait Model")]
    [Export] public Vector3 ModelOffset { get; set; }
    [Export] public Vector3 ModelRotationDegrees { get; set; }
    [Export] public float ModelScaleMultiplier { get; set; } = 0.92f;

    [ExportGroup("Portrait Camera")]
    [Export] public Vector3 CameraOffset { get; set; }
    [Export] public Vector3 LookAtOffset { get; set; }
    [Export] public float CameraFov { get; set; }

    [ExportGroup("Actions")]
    [Export] public bool LoadFromHeroJson { get; set; }
    [Export] public bool SaveToHeroJson { get; set; }

    Node3D? _portraitTuning;
    Camera3D? _camera;
    Node3D? _modelRoot;
    string _loadedHeroKey = "";
    Vector3 _lastTuningPosition;
    Vector3 _lastTuningRotation;
    bool _syncingFromInspector;

    public override void _Ready()
    {
        _portraitTuning = GetNodeOrNull<Node3D>(PortraitTuningPath);
        _camera = GetNodeOrNull<Camera3D>(PortraitCameraPath);
        RefreshHero();
    }

    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
            return;

        if (LoadFromHeroJson)
        {
            LoadFromHeroJson = false;
            LoadFromHero();
        }

        if (SaveToHeroJson)
        {
            SaveToHeroJson = false;
            SaveToHero();
        }

        SyncFromTuningNode();
    }

    void SyncFromTuningNode()
    {
        if (_syncingFromInspector || _portraitTuning == null)
            return;

        if (_portraitTuning.Position == _lastTuningPosition &&
            _portraitTuning.RotationDegrees == _lastTuningRotation)
            return;

        ModelOffset = _portraitTuning.Position;
        ModelRotationDegrees = _portraitTuning.RotationDegrees;
        _lastTuningPosition = _portraitTuning.Position;
        _lastTuningRotation = _portraitTuning.RotationDegrees;
        ApplyPreview();
    }

    void SyncToTuningNode()
    {
        if (_portraitTuning == null)
            return;

        _syncingFromInspector = true;
        _portraitTuning.Position = ModelOffset;
        _portraitTuning.RotationDegrees = ModelRotationDegrees;
        _lastTuningPosition = _portraitTuning.Position;
        _lastTuningRotation = _portraitTuning.RotationDegrees;
        _syncingFromInspector = false;
    }

    void RefreshHero()
    {
        HeroRegistry.EnsureLoaded();
        HeroDefinition? hero = HeroRegistry.GetOrFallback(HeroId);
        if (hero == null || _portraitTuning == null)
            return;

        string heroKey = $"{hero.HeroId}:{hero.ModelPath}";
        if (_loadedHeroKey != heroKey)
        {
            ClearModel();
            _modelRoot = HeroPortraitRig.SpawnModel(hero, _portraitTuning, BuildBasePortraitSettings());
            _loadedHeroKey = heroKey;
        }

        ApplyPreview();
        SyncToTuningNode();
    }

    void ApplyPreview()
    {
        HeroDefinition hero = HeroRegistry.GetOrFallback(HeroId);

        if (_modelRoot != null && IsInstanceValid(_modelRoot))
            HeroPortraitRig.ApplyTransform(_modelRoot, hero, BuildBasePortraitSettings());

        if (_camera != null && _modelRoot != null && IsInstanceValid(_modelRoot))
            HeroPortraitRig.FitCamera(_camera, hero, _modelRoot, BuildPortraitOverrides());
    }

    HeroDefinition.HeroPortraitSettings BuildBasePortraitSettings()
    {
        var portrait = BuildPortraitOverrides();
        portrait.ModelOffset = Vector3.Zero;
        portrait.ModelRotationDegrees = Vector3.Zero;
        return portrait;
    }

    HeroDefinition.HeroPortraitSettings BuildPortraitOverrides() => new()
    {
        UseLivePortrait = true,
        ModelOffset = ModelOffset,
        ModelRotationDegrees = ModelRotationDegrees,
        ModelScaleMultiplier = ModelScaleMultiplier,
        CameraOffset = CameraOffset,
        LookAtOffset = LookAtOffset,
        CameraFov = CameraFov
    };

    void LoadFromHero()
    {
        HeroRegistry.EnsureLoaded();
        HeroDefinition hero = HeroRegistry.GetOrFallback(HeroId);
        var portrait = hero.PortraitSettings;

        ModelOffset = portrait.ModelOffset;
        ModelRotationDegrees = portrait.ModelRotationDegrees;
        ModelScaleMultiplier = portrait.ModelScaleMultiplier > 0f ? portrait.ModelScaleMultiplier : 0.92f;
        CameraOffset = portrait.CameraOffset;
        LookAtOffset = portrait.LookAtOffset;
        CameraFov = portrait.CameraFov;

        _loadedHeroKey = "";
        RefreshHero();
    }

    void SaveToHero()
    {
        string? jsonPath = HeroRegistry.GetJsonPath(HeroId);
        if (string.IsNullOrWhiteSpace(jsonPath))
        {
            GD.PushError($"Hero JSON path not found for '{HeroId}'.");
            return;
        }

        HeroDefinition hero = HeroRegistry.GetOrFallback(HeroId);
        var settings = BuildPortraitOverrides();
        settings.UseLivePortrait = hero.PortraitSettings.UseLivePortrait;
        settings.TexturePath = hero.PortraitSettings.TexturePath;

        if (!HeroPortraitStorage.SavePortraitSettings(jsonPath, settings))
        {
            GD.PushError($"Failed to save portrait settings to {jsonPath}.");
            return;
        }

        HeroRegistry.Reload();
        GD.Print($"Saved portrait settings for '{HeroId}' to {jsonPath}.");
    }

    void ClearModel()
    {
        if (_modelRoot != null && IsInstanceValid(_modelRoot))
            _modelRoot.QueueFree();

        _modelRoot = null;
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        base._ValidateProperty(property);
        if (!Engine.IsEditorHint())
            return;

        string name = property["name"].AsString();
        switch (name)
        {
            case nameof(HeroId):
            case nameof(ModelOffset):
            case nameof(ModelRotationDegrees):
            case nameof(ModelScaleMultiplier):
            case nameof(CameraOffset):
            case nameof(LookAtOffset):
            case nameof(CameraFov):
                CallDeferred(MethodName.RefreshHero);
                break;
        }
    }
}

internal static class HeroPortraitStorage
{
    static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true
    };

    public static bool SavePortraitSettings(string jsonPath, HeroDefinition.HeroPortraitSettings settings)
    {
        try
        {
            using var readFile = Godot.FileAccess.Open(jsonPath, Godot.FileAccess.ModeFlags.Read);
            if (readFile == null)
                return false;

            JsonObject? root = JsonNode.Parse(readFile.GetAsText())?.AsObject();
            if (root == null)
                return false;

            root["portrait"] = new JsonObject
            {
                ["useLivePortrait"] = settings.UseLivePortrait,
                ["texturePath"] = settings.TexturePath,
                ["modelOffset"] = ToJsonVector(settings.ModelOffset),
                ["modelRotationDegrees"] = ToJsonVector(settings.ModelRotationDegrees),
                ["modelScaleMultiplier"] = settings.ModelScaleMultiplier,
                ["cameraOffset"] = ToJsonVector(settings.CameraOffset),
                ["lookAtOffset"] = ToJsonVector(settings.LookAtOffset),
                ["cameraFov"] = settings.CameraFov
            };

            using var writeFile = Godot.FileAccess.Open(jsonPath, Godot.FileAccess.ModeFlags.Write);
            if (writeFile == null)
                return false;

            writeFile.StoreString(root.ToJsonString(JsonWriteOptions));
            return true;
        }
        catch (Exception ex)
        {
            GD.PushError($"HeroPortraitStorage failed: {ex.Message}");
            return false;
        }
    }

    static JsonObject ToJsonVector(Vector3 value) => new()
    {
        ["x"] = value.X,
        ["y"] = value.Y,
        ["z"] = value.Z
    };
}
