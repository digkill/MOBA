using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// W — Stone Skin: Gorrak hardens his troll hide into living rock,
/// gaining bonus armor and HP regen for a duration.
/// Uses skill2 animations (skill2, skill2_1).
/// </summary>
public partial class StoneSkinAbility : AbilityBase
{
    [Export] public float BonusArmor { get; set; } = 8f;
    [Export] public float BonusHpRegen { get; set; } = 15f;
    [Export] public float BuffDuration { get; set; } = 6f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Stone Skin";
        Description = "Gorrak's troll blood surges through his veins, turning his hide to living stone. " +
                      "Grants massive armor and health regeneration.";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Physical;
        ManaCost = 80f;
        Cooldown = 18f;
        Damage = 0f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("stone");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null) return;

        float armorBonus = BonusArmor * CurrentLevel;
        float regenBonus = BonusHpRegen * CurrentLevel;

        Owner.Armor += armorBonus;
        Owner.ApplyTimedVisibleStatusEffect(
            "gorrak_stone_skin",
            "STONE SKIN",
            new Color(0.74f, 0.66f, 0.52f, 1f),
            false,
            BuffDuration);
        float prevRegen = 0;
        if (Owner is HeroController hero)
        {
            prevRegen = hero.HpRegen;
            // Temporary regen boost through healing ticks
        }

        SpawnStoneEffect();

        float duration = BuffDuration;
        float elapsed = 0;
        float tickInterval = 0.5f;

        var timer = new Godot.Timer();
        timer.WaitTime = tickInterval;
        timer.Autostart = true;
        Owner.AddChild(timer);

        timer.Timeout += () =>
        {
            elapsed += tickInterval;
            if (!IsInstanceValid(Owner)) { timer.QueueFree(); return; }

            Owner.Heal(regenBonus * tickInterval);

            if (elapsed >= duration)
            {
                Owner.Armor -= armorBonus;
                timer.QueueFree();
            }
        };
    }

    void SpawnStoneEffect()
    {
        if (Owner == null) return;

        var particles = new GpuParticles3D();
        var mat = new ParticleProcessMaterial();
        mat.Direction = new Vector3(0, 1, 0);
        mat.Spread = 60;
        mat.InitialVelocityMin = 1;
        mat.InitialVelocityMax = 3;
        mat.Gravity = new Vector3(0, -1, 0);
        mat.Color = new Color(0.6f, 0.55f, 0.45f, 0.8f);
        mat.ScaleMin = 0.5f;
        mat.ScaleMax = 1.5f;
        particles.ProcessMaterial = mat;

        var mesh = new BoxMesh();
        mesh.Size = new Vector3(0.12f, 0.12f, 0.12f);
        var meshMat = new StandardMaterial3D();
        meshMat.AlbedoColor = new Color(0.5f, 0.45f, 0.35f, 0.9f);
        meshMat.Emission = new Color(0.4f, 0.35f, 0.25f, 1);
        meshMat.EmissionEnabled = true;
        meshMat.EmissionEnergyMultiplier = 0.5f;
        mesh.Material = meshMat;
        particles.DrawPass1 = mesh;

        particles.Amount = 15;
        particles.Lifetime = 1.2f;
        particles.OneShot = true;
        particles.Explosiveness = 0.3f;

        Owner.AddChild(particles);
        particles.Position = Vector3.Up * 0.5f;

        GetTree().CreateTimer(2.0).Timeout += () =>
        {
            if (IsInstanceValid(particles)) particles.QueueFree();
        };
    }
}
