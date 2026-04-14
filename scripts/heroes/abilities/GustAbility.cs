using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// W — Gust: cone blast that damages, pushes, and silences heroes.
/// </summary>
public partial class GustAbility : AbilityBase
{
    [Export] public float GustRadius { get; set; } = 12f;
    [Export] public float ConeAngle { get; set; } = 70f;
    [Export] public float SilenceDuration { get; set; } = 3f;
    [Export] public float KnockbackDistance { get; set; } = 4f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Gust";
        Description = "Releases a freezing gale, dealing damage and silencing enemies caught in the cone.";
        TargetType = AbilityTargetType.Directional;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Magical;
        ManaCost = 90f;
        Cooldown = 16f;
        Damage = 70f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("gust");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        var gm = GameManager.Instance;
        if (gm == null)
            return;

        Vector3 forward = (targetPosition - Owner.GlobalPosition).Normalized();
        forward.Y = 0f;
        if (forward.LengthSquared() < 0.001f)
            forward = -Owner.Transform.Basis.Z.Normalized();

        float halfAngle = Mathf.DegToRad(ConeAngle * 0.5f);
        foreach (var enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, GustRadius))
        {
            Vector3 offset = enemy.GlobalPosition - Owner.GlobalPosition;
            offset.Y = 0f;
            if (offset.LengthSquared() < 0.001f)
                continue;

            float angle = Mathf.Acos(Mathf.Clamp(forward.Dot(offset.Normalized()), -1f, 1f));
            if (angle > halfAngle)
                continue;

            enemy.TakeDamage(GetDamage(), DamageType, Owner);
            enemy.ApplyTimedSpeedDebuff("night_archer_gust", 0.35f, 0.25f, 1.5f + CurrentLevel * 0.2f);
            if (enemy is HeroController heroEnemy)
                heroEnemy.ApplyTimedSilence("night_archer_gust", SilenceDuration + CurrentLevel * 0.3f);

            Vector3 push = offset.Normalized() * (KnockbackDistance + CurrentLevel * 0.4f);
            enemy.GlobalPosition += push;
        }

        SpawnGustFx(forward);
    }

    void SpawnGustFx(Vector3 forward)
    {
        if (Owner == null)
            return;

        var particles = new GpuParticles3D();
        var mat = new ParticleProcessMaterial();
        mat.Direction = new Vector3(forward.X, 0.1f, forward.Z);
        mat.Spread = ConeAngle * 0.5f;
        mat.InitialVelocityMin = 10f;
        mat.InitialVelocityMax = 16f;
        mat.Gravity = new Vector3(0f, -1f, 0f);
        mat.Color = new Color(0.78f, 0.92f, 1f, 0.9f);
        particles.ProcessMaterial = mat;

        var mesh = new SphereMesh();
        mesh.Radius = 0.08f;
        mesh.Height = 0.16f;
        particles.DrawPass1 = mesh;
        particles.Amount = 36;
        particles.Lifetime = 0.45f;
        particles.OneShot = true;
        particles.Explosiveness = 0.85f;

        Owner.GetTree().Root.AddChild(particles);
        particles.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 1.6f + forward * 0.7f;

        GetTree().CreateTimer(1.0f).Timeout += () =>
        {
            if (IsInstanceValid(particles))
                particles.QueueFree();
        };
    }
}
