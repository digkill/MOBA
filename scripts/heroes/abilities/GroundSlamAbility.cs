using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// E — Ground Slam: Gorrak smashes the earth with his fists,
/// sending a shockwave that damages and slows all enemies in radius.
/// Uses skill3 animations (skill3, skill3_1).
/// </summary>
public partial class GroundSlamAbility : AbilityBase
{
    [Export] public float SlamRadius { get; set; } = 8f;
    [Export] public float SlowPercent { get; set; } = 0.4f;
    [Export] public float SlowDuration { get; set; } = 2.5f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Ground Slam";
        Description = "Gorrak drives his fists into the earth, unleashing a seismic shockwave. " +
                      "Enemies caught in the blast are damaged and slowed.";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Magical;
        ManaCost = 100f;
        Cooldown = 14f;
        Damage = 120f;
        CastRange = SlamRadius;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("slam");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        var gm = GameManager.Instance;
        if (gm == null) return;

        float damage = GetDamage();
        foreach (var enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, SlamRadius))
        {
            enemy.TakeDamage(damage, DamageType, Owner);
            ApplySlow(enemy);
        }

        SpawnSlamEffect();
    }

    void ApplySlow(CombatEntity target)
    {
        float originalSpeed = target.MoveSpeed;
        target.MoveSpeed *= (1f - SlowPercent);

        GetTree().CreateTimer(SlowDuration + CurrentLevel * 0.3f).Timeout += () =>
        {
            if (IsInstanceValid(target))
                target.MoveSpeed = originalSpeed;
        };
    }

    void SpawnSlamEffect()
    {
        if (Owner == null) return;

        // Expanding ground ring
        var ring = new MeshInstance3D();
        var torusMesh = new TorusMesh();
        torusMesh.InnerRadius = 0.15f;
        torusMesh.OuterRadius = 0.4f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(0.6f, 0.4f, 0.2f, 0.8f);
        mat.Emission = new Color(0.7f, 0.4f, 0.1f, 1);
        mat.EmissionEnabled = true;
        mat.EmissionEnergyMultiplier = 3f;
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        torusMesh.Material = mat;
        ring.Mesh = torusMesh;
        ring.Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);

        GetTree().Root.AddChild(ring);
        ring.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 0.1f;

        var tween = GetTree().CreateTween();
        tween.TweenProperty(ring, "scale", Vector3.One * SlamRadius, 0.4f)
            .From(Vector3.One * 0.2f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.Parallel().TweenProperty(mat, "albedo_color:a", 0f, 0.6f);
        tween.TweenCallback(Callable.From(() => ring.QueueFree()));

        // Dust particles
        var particles = new GpuParticles3D();
        var pmat = new ParticleProcessMaterial();
        pmat.Direction = new Vector3(0, 0.2f, 0);
        pmat.Spread = 180;
        pmat.InitialVelocityMin = 5;
        pmat.InitialVelocityMax = 12;
        pmat.Gravity = new Vector3(0, -8, 0);
        pmat.Color = new Color(0.5f, 0.35f, 0.2f, 0.8f);
        particles.ProcessMaterial = pmat;

        var pmesh = new SphereMesh();
        pmesh.Radius = 0.1f;
        pmesh.Height = 0.2f;
        particles.DrawPass1 = pmesh;
        particles.Amount = 40;
        particles.Lifetime = 0.6f;
        particles.OneShot = true;
        particles.Explosiveness = 1f;

        GetTree().Root.AddChild(particles);
        particles.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 0.3f;

        GetTree().CreateTimer(1.5).Timeout += () =>
        {
            if (IsInstanceValid(particles)) particles.QueueFree();
        };
    }
}
