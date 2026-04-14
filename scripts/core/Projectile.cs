using Godot;
using System;

namespace AetherSurge.Core;

/// <summary>
/// Generic projectile that travels toward a target and calls back on hit.
/// </summary>
public partial class Projectile : Node3D
{
    public float Speed { get; set; } = 20f;
    public float Damage { get; set; }
    public DamageType DamageType { get; set; } = DamageType.Physical;
    public CombatEntity? Source { get; set; }
    public CombatEntity? TargetEntity { get; set; }
    public Vector3 TargetPosition { get; set; }
    public bool IsHoming { get; set; } = true;
    public float MaxLifetime { get; set; } = 5f;
    public Vector3 LaunchOffset { get; set; } = Vector3.Up * 1.5f;
    public Vector3 ImpactOffset { get; set; } = Vector3.Up;
    public PackedScene? VisualScene { get; set; }
    public float VisualScale { get; set; } = 1f;
    public Vector3 VisualRotationDegrees { get; set; } = Vector3.Zero;
    public Action<Projectile>? HitCallback { get; set; }
    public bool ApplyDefaultHitDamage { get; set; } = true;

    float _lifetime;
    bool _visualAttached;

    public override void _Process(double delta)
    {
        _lifetime += (float)delta;
        if (_lifetime > MaxLifetime)
        {
            QueueFree();
            return;
        }

        Vector3 target;
        if (IsHoming && TargetEntity != null && IsInstanceValid(TargetEntity) && TargetEntity.IsAlive)
            target = TargetEntity.GlobalPosition + ImpactOffset;
        else
            target = TargetPosition;

        Vector3 direction = (target - GlobalPosition).Normalized();
        float dist = GlobalPosition.DistanceTo(target);
        float step = Speed * (float)delta;

        if (step >= dist)
        {
            GlobalPosition = target;
            OnHit();
            QueueFree();
        }
        else
        {
            GlobalPosition += direction * step;
            if (direction.LengthSquared() > 0.01f && IsInsideTree())
                LookAt(GlobalPosition + direction, Vector3.Up);
        }
    }

    void OnHit()
    {
        if (ApplyDefaultHitDamage && TargetEntity != null && IsInstanceValid(TargetEntity) && TargetEntity.IsAlive)
        {
            TargetEntity.TakeDamage(Damage, DamageType, Source);
        }

        HitCallback?.Invoke(this);
    }

    public static Projectile Create(CombatEntity source, CombatEntity target,
        float damage, DamageType damageType, float speed = 25f)
    {
        var proj = new Projectile();
        proj.Source = source;
        proj.TargetEntity = target;
        proj.Damage = damage;
        proj.DamageType = damageType;
        proj.Speed = speed;
        proj.AttachVisual();

        source.GetTree().Root.AddChild(proj);
        proj.GlobalPosition = source.GlobalPosition + proj.LaunchOffset;
        return proj;
    }

    public void AttachVisual()
    {
        if (_visualAttached)
            return;

        _visualAttached = true;

        AddCoreVisual();

        if (VisualScene != null)
        {
            var visualInstance = VisualScene.Instantiate();
            var visualRoot = new Node3D();
            visualRoot.Name = "ProjectileVisualRoot";
            visualRoot.Scale = Vector3.One * VisualScale;
            visualRoot.RotationDegrees = VisualRotationDegrees;
            AddChild(visualRoot);
            visualRoot.AddChild(visualInstance);
            ForceVisualVisible(visualInstance);
            AddGlow(new Color(0.52f, 0.86f, 1f, 0.9f), Mathf.Clamp(VisualScale * 0.03f, 0.45f, 1.4f));
            return;
        }

        var mesh = new MeshInstance3D();
        var sphere = new SphereMesh();
        sphere.Radius = 0.15f;
        sphere.Height = 0.3f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(1, 0.8f, 0.2f, 1);
        mat.Emission = new Color(1, 0.8f, 0.2f);
        mat.EmissionEnabled = true;
        sphere.Material = mat;
        mesh.Mesh = sphere;
        AddChild(mesh);
        AddGlow(new Color(1f, 0.8f, 0.2f, 0.9f), 0.45f);
    }

    void AddCoreVisual()
    {
        var core = new MeshInstance3D();
        var sphere = new SphereMesh();
        float radius = Mathf.Clamp(VisualScale * 0.03f, 0.22f, 0.6f);
        sphere.Radius = radius;
        sphere.Height = radius * 2f;

        var material = new StandardMaterial3D();
        material.AlbedoColor = new Color(0.82f, 0.96f, 1f, 0.92f);
        material.Emission = new Color(0.52f, 0.88f, 1f, 1f);
        material.EmissionEnabled = true;
        material.EmissionEnergyMultiplier = 2.4f;
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        sphere.Material = material;

        core.Mesh = sphere;
        AddChild(core);
    }

    void AddGlow(Color color, float radius)
    {
        var glow = new OmniLight3D();
        glow.LightColor = color;
        glow.LightEnergy = 1.8f;
        glow.OmniRange = Mathf.Max(3f, radius * 6f);
        AddChild(glow);
    }

    static void ForceVisualVisible(Node node)
    {
        if (node is Node3D node3D)
            node3D.Visible = true;

        foreach (Node child in node.GetChildren())
            ForceVisualVisible(child);
    }
}
