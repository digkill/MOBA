using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Unit-target stun that damages and briefly stops the target.
/// </summary>
public partial class StunAbility : AbilityBase
{
    [Export] public float StunDuration { get; set; } = 1.5f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Storm Bolt";
        Description = "Stuns target enemy, dealing damage.";
        TargetType = AbilityTargetType.UnitTarget;
        ManaCost = 110f;
        Cooldown = 12f;
        Damage = 100f;
        CastRange = 20f;
        MaxLevel = 4;
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null || targetEntity == null) return;

        targetEntity.TakeDamage(GetDamage(), DamageType, Owner);

        // Visual stun indicator
        var indicator = new MeshInstance3D();
        var torusMesh = new TorusMesh();
        torusMesh.InnerRadius = 0.3f;
        torusMesh.OuterRadius = 0.6f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(1, 1, 0, 0.8f);
        mat.Emission = new Color(1, 1, 0, 1);
        mat.EmissionEnabled = true;
        torusMesh.Material = mat;
        indicator.Mesh = torusMesh;
        indicator.Position = Vector3.Up * 3f;

        targetEntity.AddChild(indicator);

        float stunTime = StunDuration + CurrentLevel * 0.3f;
        var prevSpeed = targetEntity.MoveSpeed;
        targetEntity.MoveSpeed = 0;

        GetTree().CreateTimer(stunTime).Timeout += () =>
        {
            if (IsInstanceValid(targetEntity))
                targetEntity.MoveSpeed = prevSpeed;
            if (IsInstanceValid(indicator))
                indicator.QueueFree();
        };
    }
}
