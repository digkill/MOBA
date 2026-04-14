using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Q — Raging Cleave: Gorrak swings his axe in a devastating arc,
/// dealing physical damage to all enemies in a cone in front of him.
/// Uses skill1 animations (skill1_1, skill1_2, skill1_3).
/// </summary>
public partial class RagingCleaveAbility : AbilityBase
{
    [Export] public float CleaveAngle { get; set; } = 120f;
    [Export] public float CleaveRadius { get; set; } = 6f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Raging Cleave";
        Description = "Gorrak swings his living-ore axe in a vicious arc, cleaving all enemies before him. " +
                      "Each level widens the arc and deepens the wound.";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Physical;
        ManaCost = 60f;
        Cooldown = 7f;
        Damage = 90f;
        CastRange = CleaveRadius;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("cleave");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        var gm = GameManager.Instance;
        if (gm == null) return;

        float damage = GetDamage();
        Vector3 forward = -Owner.Transform.Basis.Z.Normalized();
        float halfAngleRad = Mathf.DegToRad(CleaveAngle * 0.5f);

        foreach (var enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, CleaveRadius))
        {
            Vector3 toEnemy = (enemy.GlobalPosition - Owner.GlobalPosition).Normalized();
            float angle = Mathf.Acos(forward.Dot(toEnemy));
            if (angle <= halfAngleRad)
                enemy.TakeDamage(damage, DamageType, Owner);
        }

        SpawnCleaveEffect(forward);
    }

    void SpawnCleaveEffect(Vector3 forward)
    {
        if (Owner == null) return;

        var particles = new GpuParticles3D();
        var mat = new ParticleProcessMaterial();
        mat.Direction = new Vector3(forward.X, 0.3f, forward.Z);
        mat.Spread = CleaveAngle * 0.5f;
        mat.InitialVelocityMin = 4;
        mat.InitialVelocityMax = 8;
        mat.Gravity = new Vector3(0, -3, 0);
        mat.Color = new Color(0.9f, 0.4f, 0.1f, 1);
        particles.ProcessMaterial = mat;

        var mesh = new SphereMesh();
        mesh.Radius = 0.08f;
        mesh.Height = 0.16f;
        var meshMat = new StandardMaterial3D();
        meshMat.AlbedoColor = new Color(1f, 0.6f, 0.2f, 1);
        meshMat.Emission = new Color(1f, 0.5f, 0.1f, 1);
        meshMat.EmissionEnabled = true;
        mesh.Material = meshMat;
        particles.DrawPass1 = mesh;

        particles.Amount = 25;
        particles.Lifetime = 0.4f;
        particles.OneShot = true;
        particles.Explosiveness = 0.9f;

        Owner.AddChild(particles);
        particles.Position = Vector3.Up * 1.2f;

        GetTree().CreateTimer(1.0).Timeout += () =>
        {
            if (IsInstanceValid(particles)) particles.QueueFree();
        };
    }
}
