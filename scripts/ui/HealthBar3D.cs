using Godot;
using AetherSurge.Core;
using System.Collections.Generic;
using System.Text;

namespace AetherSurge.UI;

/// <summary>
/// 3D health bar that floats above combat entities and always faces the camera.
/// </summary>
public partial class HealthBar3D : Node3D
{
    [Export] public float BarWidth { get; set; } = 2f;
    [Export] public float BarHeight { get; set; } = 0.2f;
    [Export] public Vector3 Offset { get; set; } = new(0, 3f, 0);

    MeshInstance3D? _bgMesh;
    MeshInstance3D? _hpMesh;
    MeshInstance3D? _mpMesh;
    StandardMaterial3D? _hpMaterial;
    StandardMaterial3D? _mpMaterial;
    Node3D? _buffIconsRoot;
    Node3D? _debuffIconsRoot;
    CombatEntity? _entity;
    float _displayedHealth = 1f;
    string _statusEffectsSignature = "";

    public void Setup(CombatEntity entity)
    {
        _entity = entity;
        _entity.HealthChanged += OnHealthChanged;
        _entity.ManaChanged += OnManaChanged;
        _entity.StatusEffectsChanged += OnStatusEffectsChanged;
        _entity.Died += OnDied;

        CreateMeshes();
        UpdateTeamColor();
        RebuildStatusIcons();
    }

    void CreateMeshes()
    {
        Position = Offset;

        // Background (dark)
        _bgMesh = new MeshInstance3D();
        var bgQuad = new QuadMesh();
        bgQuad.Size = new Vector2(BarWidth, BarHeight);
        var bgMat = new StandardMaterial3D();
        bgMat.AlbedoColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
        bgMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        bgMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        bgMat.NoDepthTest = true;
        bgMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        bgQuad.Material = bgMat;
        _bgMesh.Mesh = bgQuad;
        AddChild(_bgMesh);

        // HP fill
        _hpMesh = new MeshInstance3D();
        var hpQuad = new QuadMesh();
        hpQuad.Size = new Vector2(BarWidth, BarHeight);
        _hpMaterial = new StandardMaterial3D();
        _hpMaterial.AlbedoColor = new Color(0.2f, 0.8f, 0.2f, 0.9f);
        _hpMaterial.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        _hpMaterial.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _hpMaterial.NoDepthTest = true;
        _hpMaterial.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        hpQuad.Material = _hpMaterial;
        _hpMesh.Mesh = hpQuad;
        _hpMesh.Position = new Vector3(0, 0, -0.001f);
        AddChild(_hpMesh);

        // Mana bar (below HP)
        _mpMesh = new MeshInstance3D();
        var mpQuad = new QuadMesh();
        mpQuad.Size = new Vector2(BarWidth, BarHeight * 0.5f);
        _mpMaterial = new StandardMaterial3D();
        _mpMaterial.AlbedoColor = new Color(0.2f, 0.3f, 0.9f, 0.8f);
        _mpMaterial.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        _mpMaterial.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _mpMaterial.NoDepthTest = true;
        _mpMaterial.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        mpQuad.Material = _mpMaterial;
        _mpMesh.Mesh = mpQuad;
        _mpMesh.Position = new Vector3(0, -(BarHeight * 0.5f + BarHeight * 0.25f), -0.001f);
        AddChild(_mpMesh);

        _buffIconsRoot = new Node3D();
        _buffIconsRoot.Name = "BuffIcons";
        _buffIconsRoot.Position = new Vector3(0, BarHeight * 1.9f, -0.002f);
        AddChild(_buffIconsRoot);

        _debuffIconsRoot = new Node3D();
        _debuffIconsRoot.Name = "DebuffIcons";
        _debuffIconsRoot.Position = new Vector3(0, BarHeight * 3.15f, -0.002f);
        AddChild(_debuffIconsRoot);
    }

    void UpdateTeamColor()
    {
        if (_entity == null || _hpMaterial == null) return;
        _hpMaterial.AlbedoColor = _entity.Team == Team.Radiant
            ? new Color(0.2f, 0.8f, 0.2f, 0.9f)
            : new Color(0.8f, 0.2f, 0.2f, 0.9f);
    }

    public override void _Process(double delta)
    {
        if (_entity == null || !IsInstanceValid(_entity)) return;

        float targetRatio = _entity.CurrentHealth / Mathf.Max(1, _entity.MaxHealth);
        _displayedHealth = Mathf.Lerp(_displayedHealth, targetRatio, (float)delta * 8f);

        if (_hpMesh != null)
        {
            _hpMesh.Scale = new Vector3(_displayedHealth, 1, 1);
            _hpMesh.Position = new Vector3(
                -(1f - _displayedHealth) * BarWidth * 0.5f,
                0, -0.001f
            );
        }

        if (_mpMesh != null && _entity.MaxMana > 0)
        {
            float manaRatio = _entity.CurrentMana / Mathf.Max(1, _entity.MaxMana);
            _mpMesh.Scale = new Vector3(manaRatio, 1, 1);
            _mpMesh.Position = new Vector3(
                -(1f - manaRatio) * BarWidth * 0.5f,
                -(BarHeight * 0.5f + BarHeight * 0.25f),
                -0.001f
            );
        }
    }

    void OnHealthChanged(float current, float max)
    {
        // Animated via _Process
    }

    void OnManaChanged(float current, float max)
    {
        // Animated via _Process
    }

    void OnStatusEffectsChanged()
    {
        RebuildStatusIcons();
    }

    void OnDied(CombatEntity entity)
    {
        Visible = false;
    }

    void RebuildStatusIcons()
    {
        if (_entity == null || _buffIconsRoot == null || _debuffIconsRoot == null)
            return;

        var effects = _entity.GetVisibleStatusEffects();
        var signatureBuilder = new StringBuilder();
        var buffs = new List<CombatEntity.VisibleStatusEffect>();
        var debuffs = new List<CombatEntity.VisibleStatusEffect>();
        foreach (var effect in effects)
        {
            signatureBuilder
                .Append(effect.IsDebuff ? 'D' : 'B')
                .Append(effect.Id)
                .Append('|');

            if (effect.IsDebuff)
                debuffs.Add(effect);
            else
                buffs.Add(effect);
        }

        string signature = signatureBuilder.ToString();
        if (signature == _statusEffectsSignature)
            return;

        _statusEffectsSignature = signature;
        RebuildStatusIconRow(_buffIconsRoot, buffs);
        RebuildStatusIconRow(_debuffIconsRoot, debuffs);
    }

    static void RebuildStatusIconRow(Node3D root, List<CombatEntity.VisibleStatusEffect> effects)
    {
        foreach (Node child in root.GetChildren())
        {
            root.RemoveChild(child);
            child.QueueFree();
        }

        root.Visible = effects.Count > 0;
        if (effects.Count == 0)
            return;

        const float iconSize = 0.62f;
        const float spacing = 0.70f;
        float startX = -((effects.Count - 1) * spacing) * 0.5f;

        for (int i = 0; i < effects.Count; i++)
        {
            var icon = CreateStatusIcon(effects[i], iconSize);
            icon.Position = new Vector3(startX + i * spacing, 0f, 0f);
            root.AddChild(icon);
        }
    }

    static Node3D CreateStatusIcon(CombatEntity.VisibleStatusEffect effect, float iconSize)
    {
        var root = new Node3D();
        root.Name = $"{(effect.IsDebuff ? "Debuff" : "Buff")}_{effect.Id}";

        var border = new MeshInstance3D();
        var borderQuad = new QuadMesh();
        borderQuad.Size = new Vector2(iconSize + 0.10f, iconSize + 0.10f);
        borderQuad.Material = CreateIconMaterial(new Color(0f, 0f, 0f, 0.75f), true);
        border.Mesh = borderQuad;
        root.AddChild(border);

        var fill = new MeshInstance3D();
        var fillQuad = new QuadMesh();
        fillQuad.Size = new Vector2(iconSize, iconSize);
        fillQuad.Material = CreateIconMaterial(effect, false);
        fill.Mesh = fillQuad;
        fill.Position = new Vector3(0f, 0f, -0.002f);
        root.AddChild(fill);

        return root;
    }

    static StandardMaterial3D CreateIconMaterial(CombatEntity.VisibleStatusEffect effect, bool isBorder)
    {
        var material = CreateIconMaterial(
            new Color(effect.Color.R * 0.9f, effect.Color.G * 0.9f, effect.Color.B * 0.9f, 0.98f),
            isBorder);
        material.AlbedoTexture = HudIconFactory.CreateStatusEffectIcon(effect.Label, effect.Color, effect.IsDebuff);
        material.TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest;
        return material;
    }

    static StandardMaterial3D CreateIconMaterial(Color color, bool isBorder)
    {
        var material = new StandardMaterial3D();
        material.AlbedoColor = color;
        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.NoDepthTest = true;
        material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        if (!isBorder)
            material.Emission = new Color(color.R, color.G, color.B, 1f);
        material.EmissionEnabled = !isBorder;
        material.EmissionEnergyMultiplier = isBorder ? 0f : 0.35f;
        return material;
    }
}
