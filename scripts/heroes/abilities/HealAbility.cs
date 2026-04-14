using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// No-target instant heal that restores health to the hero.
/// </summary>
public partial class HealAbility : AbilityBase
{
    [Export] public float HealAmount { get; set; } = 80f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Inner Vitality";
        Description = "Restores health instantly.";
        TargetType = AbilityTargetType.NoTarget;
        ManaCost = 80f;
        Cooldown = 15f;
        MaxLevel = 4;
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        float heal = HealAmount * CurrentLevel;
        Owner.Heal(heal);

        // Visual heal effect
        var particles = new GpuParticles3D();
        var material = new ParticleProcessMaterial();
        material.Direction = new Vector3(0, 1, 0);
        material.Spread = 45;
        material.InitialVelocityMin = 2;
        material.InitialVelocityMax = 5;
        material.Gravity = new Vector3(0, 1, 0);
        material.Color = new Color(0, 1, 0.3f, 1);
        particles.ProcessMaterial = material;

        var mesh = new SphereMesh();
        mesh.Radius = 0.08f;
        mesh.Height = 0.16f;
        particles.DrawPass1 = mesh;

        particles.Amount = 20;
        particles.Lifetime = 0.8f;
        particles.OneShot = true;
        particles.Explosiveness = 0.5f;

        Owner.AddChild(particles);
        particles.Position = Vector3.Up;

        GetTree().CreateTimer(1.5).Timeout += () =>
        {
            if (IsInstanceValid(particles))
                particles.QueueFree();
        };
    }
}
