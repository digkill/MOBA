using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

public partial class RotAbility : AbilityBase
{
    [Export] public float TickInterval { get; set; } = 0.5f;
    [Export] public float SelfDamageFactor { get; set; } = 0.45f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Rot";
        Description = "Releases a cloud of toxic decay around the Butcher, harming nearby enemies and himself.";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Magical;
        ManaCost = 0f;
        Cooldown = 10f;
        Damage = 12f;
        Radius = 4.5f;
        Duration = 4f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("rot");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        SpawnRotFx();

        int tickCount = Mathf.Max(1, Mathf.CeilToInt(Duration / TickInterval));
        for (int tick = 0; tick < tickCount; tick++)
        {
            GetTree().CreateTimer(TickInterval * (tick + 1)).Timeout += () =>
            {
                if (Owner == null || !IsInstanceValid(Owner) || !Owner.IsAlive)
                    return;

                var gm = GameManager.Instance;
                if (gm == null)
                    return;

                float tickDamage = Damage * CurrentLevel;
                foreach (CombatEntity enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, Radius))
                    enemy.TakeDamage(tickDamage, DamageType, Owner);

                Owner.TakeDamage(tickDamage * SelfDamageFactor, DamageType.Magical, null);
            };
        }
    }

    void SpawnRotFx()
    {
        if (Owner == null)
            return;

        var gas = new GpuParticles3D();
        gas.Amount = 48;
        gas.Lifetime = 0.85f;
        gas.OneShot = false;
        gas.Explosiveness = 0.2f;
        gas.Position = Vector3.Up * 0.9f;

        var material = new ParticleProcessMaterial
        {
            Direction = Vector3.Up * 0.2f,
            Spread = 180f,
            InitialVelocityMin = 0.4f,
            InitialVelocityMax = 1.6f,
            Gravity = new Vector3(0f, 0.7f, 0f),
            ScaleMin = 0.8f,
            ScaleMax = 1.6f,
            Color = new Color(0.42f, 0.88f, 0.22f, 0.68f)
        };
        gas.ProcessMaterial = material;
        gas.DrawPass1 = new SphereMesh { Radius = 0.14f, Height = 0.28f };

        Owner.AddChild(gas);
        GetTree().CreateTimer(Duration).Timeout += () =>
        {
            if (IsInstanceValid(gas))
                gas.QueueFree();
        };
    }
}
