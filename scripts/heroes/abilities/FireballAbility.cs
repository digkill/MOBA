using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Point-target fireball that damages enemies in an area on impact.
/// </summary>
public partial class FireballAbility : AbilityBase
{
    [Export] public float ProjectileSpeed { get; set; } = 30f;
    [Export] public float ImpactRadius { get; set; } = 5f;
    [Export] public PackedScene? ProjectileScene { get; set; }

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Fireball";
        Description = "Hurls a fireball that explodes on impact, dealing area damage.";
        TargetType = AbilityTargetType.PointTarget;
        ManaCost = 90f;
        Cooldown = 8f;
        Damage = 80f;
        CastRange = 30f;
        MaxLevel = 4;
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        // Spawn projectile
        var projectile = new Node3D();
        projectile.Name = "Fireball";

        var mesh = new MeshInstance3D();
        var sphere = new SphereMesh();
        sphere.Radius = 0.5f;
        sphere.Height = 1f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(1, 0.3f, 0, 1);
        mat.Emission = new Color(1, 0.5f, 0, 1);
        mat.EmissionEnabled = true;
        mat.EmissionEnergyMultiplier = 3f;
        sphere.Material = mat;
        mesh.Mesh = sphere;
        projectile.AddChild(mesh);

        var light = new OmniLight3D();
        light.LightColor = new Color(1, 0.5f, 0, 1);
        light.LightEnergy = 2f;
        light.OmniRange = 5f;
        projectile.AddChild(light);

        GetTree().Root.AddChild(projectile);
        projectile.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 1.5f;

        var tween = GetTree().CreateTween();
        float dist = projectile.GlobalPosition.DistanceTo(targetPosition);
        float time = dist / ProjectileSpeed;

        tween.TweenProperty(projectile, "global_position", targetPosition + Vector3.Up, time);
        tween.TweenCallback(Callable.From(() =>
        {
            DealAreaDamage(targetPosition);
            SpawnExplosion(targetPosition);
            projectile.QueueFree();
        }));
    }

    void DealAreaDamage(Vector3 position)
    {
        if (Owner == null) return;

        var gm = GameManager.Instance;
        if (gm == null) return;

        float damage = GetDamage();
        foreach (var enemy in gm.GetEnemiesInRange(position, Owner.Team, ImpactRadius))
        {
            enemy.TakeDamage(damage, DamageType, Owner);
        }
    }

    void SpawnExplosion(Vector3 position)
    {
        var particles = new GpuParticles3D();
        var material = new ParticleProcessMaterial();
        material.Direction = new Vector3(0, 1, 0);
        material.Spread = 180;
        material.InitialVelocityMin = 3;
        material.InitialVelocityMax = 8;
        material.Gravity = new Vector3(0, -5, 0);
        material.Color = new Color(1, 0.4f, 0, 1);
        particles.ProcessMaterial = material;

        var meshDraw = new SphereMesh();
        meshDraw.Radius = 0.1f;
        meshDraw.Height = 0.2f;
        particles.DrawPass1 = meshDraw;

        particles.Amount = 30;
        particles.Lifetime = 0.5f;
        particles.OneShot = true;
        particles.Explosiveness = 1f;
        particles.GlobalPosition = position;

        GetTree().Root.AddChild(particles);
        GetTree().CreateTimer(1.0).Timeout += () => particles.QueueFree();
    }
}
