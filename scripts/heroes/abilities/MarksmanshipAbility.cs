using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// R — Marksmanship: passive precision bonus while enemies are far away.
/// </summary>
public partial class MarksmanshipAbility : AbilityBase
{
    [Export] public float BonusDamagePerLevel { get; set; } = 16f;
    [Export] public float BonusAttackSpeedPerLevel { get; set; } = 0.18f;
    [Export] public float BonusRangePerLevel { get; set; } = 1.5f;
    [Export] public float BreakRadius { get; set; } = 7f;

    bool _buffActive;
    float _appliedDamageBonus;
    float _appliedAttackSpeedBonus;
    float _appliedRangeBonus;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Marksmanship";
        Description = "Selene's aim becomes flawless while enemies keep their distance, granting bonus range and damage.";
        TargetType = AbilityTargetType.Passive;
        Behavior = AbilityBehavior.Passive;
        ManaCost = 0f;
        Cooldown = 0f;
        Damage = 0f;
        MaxLevel = 3;
        Icon = HudIconFactory.CreateAbilityIcon("mark");
    }

    public override bool CanCast() => false;

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (Owner == null)
            return;

        bool shouldBeActive = IsLearned && !HasNearbyEnemyHero();
        if (shouldBeActive)
            EnsureBuffApplied();
        else
            RemoveBuff();
    }

    bool HasNearbyEnemyHero()
    {
        if (Owner == null || GameManager.Instance == null)
            return false;

        foreach (var enemy in GameManager.Instance.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, BreakRadius))
        {
            if (enemy is HeroController)
                return true;
        }

        return false;
    }

    void EnsureBuffApplied()
    {
        if (Owner == null)
            return;

        float targetDamage = BonusDamagePerLevel * CurrentLevel;
        float targetAttackSpeed = BonusAttackSpeedPerLevel * CurrentLevel;
        float targetRange = BonusRangePerLevel * CurrentLevel;

        if (_buffActive &&
            Mathf.IsEqualApprox(_appliedDamageBonus, targetDamage) &&
            Mathf.IsEqualApprox(_appliedAttackSpeedBonus, targetAttackSpeed) &&
            Mathf.IsEqualApprox(_appliedRangeBonus, targetRange))
        {
            return;
        }

        RemoveBuff();

        Owner.AttackDamage += targetDamage;
        Owner.AttackSpeed += targetAttackSpeed;
        Owner.AttackRange += targetRange;

        _appliedDamageBonus = targetDamage;
        _appliedAttackSpeedBonus = targetAttackSpeed;
        _appliedRangeBonus = targetRange;
        _buffActive = true;
        Owner.SetPersistentVisibleStatusEffect(
            "night_archer_marksmanship",
            "MARKSMANSHIP",
            new Color(0.98f, 0.88f, 0.42f, 1f),
            false);
    }

    void RemoveBuff()
    {
        if (!_buffActive || Owner == null)
            return;

        Owner.AttackDamage -= _appliedDamageBonus;
        Owner.AttackSpeed -= _appliedAttackSpeedBonus;
        Owner.AttackRange -= _appliedRangeBonus;
        _appliedDamageBonus = 0f;
        _appliedAttackSpeedBonus = 0f;
        _appliedRangeBonus = 0f;
        _buffActive = false;
        Owner.RemoveVisibleStatusEffect("night_archer_marksmanship");
    }

    public override void _ExitTree()
    {
        RemoveBuff();
    }
}
