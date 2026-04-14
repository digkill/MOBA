using Godot;
using AetherSurge.Core;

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
    CombatEntity? _entity;
    float _displayedHealth = 1f;

    public void Setup(CombatEntity entity)
    {
        _entity = entity;
        _entity.HealthChanged += OnHealthChanged;
        _entity.ManaChanged += OnManaChanged;
        _entity.Died += OnDied;

        CreateMeshes();
        UpdateTeamColor();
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

    void OnDied(CombatEntity entity)
    {
        Visible = false;
    }
}
