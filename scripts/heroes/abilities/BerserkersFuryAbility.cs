using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// R (Ultimate) — Berserker's Fury: Gorrak enters a berserk rage,
/// gaining massive attack damage and attack speed. Each attack during
/// the fury heals Gorrak for a portion of the damage dealt.
/// Uses skill3 animations for the activation cast.
/// </summary>
public partial class BerserkersFuryAbility : AbilityBase
{
    [Export] public float BonusDamagePercent { get; set; } = 0.5f;
    [Export] public float BonusAttackSpeed { get; set; } = 0.6f;
    [Export] public float LifestealPercent { get; set; } = 0.25f;
    [Export] public float FuryDuration { get; set; } = 8f;

    bool _furyActive;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Berserker's Fury";
        Description = "Gorrak unleashes his primal rage. For a short time he strikes with unmatched " +
                      "ferocity — every blow hits harder, lands faster, and feeds his regeneration. " +
                      "\"They called him monster. He made it a title.\"";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Physical;
        ManaCost = 150f;
        Cooldown = 80f;
        Damage = 0f;
        MaxLevel = 3;
        Icon = HudIconFactory.CreateAbilityIcon("fury");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null || _furyActive) return;
        _furyActive = true;

        float damageBonus = Owner.AttackDamage * BonusDamagePercent * CurrentLevel;
        float speedBonus = BonusAttackSpeed * CurrentLevel;
        float lifesteal = LifestealPercent + CurrentLevel * 0.05f;

        Owner.AttackDamage += damageBonus;
        Owner.AttackSpeed += speedBonus;
        Owner.ApplyTimedVisibleStatusEffect(
            "gorrak_berserkers_fury",
            "BERSERK",
            new Color(1f, 0.38f, 0.18f, 1f),
            false,
            FuryDuration);

        SpawnFuryAura();

        float elapsed = 0;
        float tickInterval = 0.25f;

        var timer = new Godot.Timer();
        timer.WaitTime = tickInterval;
        timer.Autostart = true;
        Owner.AddChild(timer);

        timer.Timeout += () =>
        {
            elapsed += tickInterval;
            if (!IsInstanceValid(Owner)) { _furyActive = false; timer.QueueFree(); return; }

            // Lifesteal is passive during fury — heal based on current damage output
            if (Owner.AttackCooldown <= 0)
                Owner.Heal(Owner.AttackDamage * lifesteal * tickInterval);

            if (elapsed >= FuryDuration)
            {
                Owner.AttackDamage -= damageBonus;
                Owner.AttackSpeed -= speedBonus;
                _furyActive = false;
                timer.QueueFree();
            }
        };
    }

    void SpawnFuryAura()
    {
        if (Owner == null) return;

        // Red pulsing aura
        var aura = new OmniLight3D();
        aura.LightColor = new Color(1, 0.15f, 0.05f, 1);
        aura.LightEnergy = 3f;
        aura.OmniRange = 5f;
        aura.Position = Vector3.Up * 1.5f;
        Owner.AddChild(aura);

        // Red particles surrounding hero
        var particles = new GpuParticles3D();
        var mat = new ParticleProcessMaterial();
        mat.Direction = new Vector3(0, 1, 0);
        mat.Spread = 180;
        mat.InitialVelocityMin = 1;
        mat.InitialVelocityMax = 3;
        mat.Gravity = new Vector3(0, 2, 0);
        mat.Color = new Color(1, 0.2f, 0.05f, 0.9f);
        mat.ScaleMin = 0.3f;
        mat.ScaleMax = 0.8f;
        particles.ProcessMaterial = mat;

        var pmesh = new SphereMesh();
        pmesh.Radius = 0.06f;
        pmesh.Height = 0.12f;
        var pmeshMat = new StandardMaterial3D();
        pmeshMat.AlbedoColor = new Color(1, 0.3f, 0.1f, 1);
        pmeshMat.Emission = new Color(1, 0.2f, 0, 1);
        pmeshMat.EmissionEnabled = true;
        pmeshMat.EmissionEnergyMultiplier = 4f;
        pmesh.Material = pmeshMat;
        particles.DrawPass1 = pmesh;

        particles.Amount = 30;
        particles.Lifetime = 0.8f;
        particles.Preprocess = 0.5f;
        Owner.AddChild(particles);
        particles.Position = Vector3.Up * 1f;

        GetTree().CreateTimer(FuryDuration).Timeout += () =>
        {
            if (IsInstanceValid(aura)) aura.QueueFree();
            if (IsInstanceValid(particles)) particles.QueueFree();
        };
    }
}
