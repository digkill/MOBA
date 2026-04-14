using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Powerful ultimate: large area damage + slow in radius around hero.
/// </summary>
public partial class UltimateAbility : AbilityBase
{
    [Export] public float UltimateRadius { get; set; } = 15f;
    [Export] public float SlowPercent { get; set; } = 0.5f;
    [Export] public float SlowDuration { get; set; } = 3f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Aether Surge";
        Description = "Unleashes a massive surge of energy, damaging and slowing all nearby enemies.";
        TargetType = AbilityTargetType.NoTarget;
        ManaCost = 200f;
        Cooldown = 100f;
        Damage = 200f;
        MaxLevel = 3;
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        var gm = GameManager.Instance;
        if (gm == null) return;

        float damage = GetDamage();
        var enemies = gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, UltimateRadius);

        foreach (var enemy in enemies)
        {
            enemy.TakeDamage(damage, DamageType.Magical, Owner);
            ApplySlow(enemy);
        }

        SpawnUltimateEffect();
    }

    void ApplySlow(CombatEntity target)
    {
        float originalSpeed = target.MoveSpeed;
        target.MoveSpeed *= (1f - SlowPercent);

        GetTree().CreateTimer(SlowDuration).Timeout += () =>
        {
            if (IsInstanceValid(target))
                target.MoveSpeed = originalSpeed;
        };
    }

    void SpawnUltimateEffect()
    {
        if (Owner == null) return;

        // Expanding ring
        var ring = new MeshInstance3D();
        var torusMesh = new TorusMesh();
        torusMesh.InnerRadius = 0.1f;
        torusMesh.OuterRadius = 0.3f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(0.3f, 0.5f, 1f, 0.7f);
        mat.Emission = new Color(0.3f, 0.5f, 1f, 1f);
        mat.EmissionEnabled = true;
        mat.EmissionEnergyMultiplier = 5f;
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        torusMesh.Material = mat;
        ring.Mesh = torusMesh;
        ring.Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);

        Owner.AddChild(ring);
        ring.Position = Vector3.Up * 0.2f;

        var tween = GetTree().CreateTween();
        tween.TweenProperty(ring, "scale", Vector3.One * UltimateRadius, 0.5f)
            .From(Vector3.One * 0.1f);
        tween.Parallel().TweenProperty(mat, "albedo_color:a", 0f, 1f);
        tween.TweenCallback(Callable.From(() => ring.QueueFree()));

        // Shockwave particles
        var particles = new GpuParticles3D();
        var pmat = new ParticleProcessMaterial();
        pmat.Direction = new Vector3(0, 0.5f, 0);
        pmat.Spread = 180;
        pmat.InitialVelocityMin = 10;
        pmat.InitialVelocityMax = 20;
        pmat.Gravity = new Vector3(0, -2, 0);
        pmat.Color = new Color(0.3f, 0.5f, 1f, 1);
        particles.ProcessMaterial = pmat;

        var pmesh = new SphereMesh();
        pmesh.Radius = 0.15f;
        pmesh.Height = 0.3f;
        particles.DrawPass1 = pmesh;

        particles.Amount = 80;
        particles.Lifetime = 1f;
        particles.OneShot = true;
        particles.Explosiveness = 1f;

        Owner.AddChild(particles);
        particles.Position = Vector3.Up;

        GetTree().CreateTimer(2.0).Timeout += () =>
        {
            if (IsInstanceValid(particles))
                particles.QueueFree();
        };
    }
}
