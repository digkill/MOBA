using Godot;
using AetherSurge.Core;

namespace AetherSurge.UI;

/// <summary>
/// Simple fog of war that darkens areas far from allied units.
/// Uses a SubViewport to render a fog texture.
/// </summary>
public partial class FogOfWarOverlay : Node3D
{
    [Export] public float VisionRange { get; set; } = 30f;
    [Export] public float MapSize { get; set; } = GameConfig.MapSize;

    MeshInstance3D? _fogMesh;
    ShaderMaterial? _fogMaterial;
    Team _playerTeam = Team.Radiant;

    public override void _Ready()
    {
        CreateFogPlane();
    }

    public void SetTeam(Team team)
    {
        _playerTeam = team;
    }

    void CreateFogPlane()
    {
        _fogMesh = new MeshInstance3D();
        var plane = new PlaneMesh();
        plane.Size = new Vector2(MapSize, MapSize);
        _fogMesh.Mesh = plane;
        _fogMesh.Position = new Vector3(0, 20, 0);

        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(0, 0, 0, 0.6f);
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        plane.Material = mat;

        AddChild(_fogMesh);
    }
}
