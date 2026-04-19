using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes;

[GlobalClass]
public partial class HeroData : Resource
{
    [Export] public string HeroId { get; set; } = "";
    [Export] public string HeroName { get; set; } = "Hero";
    [Export] public HeroAttribute PrimaryAttribute { get; set; } = HeroAttribute.Strength;
    [Export] public AttackType AttackType { get; set; } = AttackType.Melee;
    [Export] public DefenseType DefenseType { get; set; } = DefenseType.Hero;
    [Export] public float AttackRange { get; set; } = 2.5f;
    [Export] public float AttackRadius { get; set; } = 0f;
    [Export] public bool CanFly { get; set; }
    [Export] public float TurnRate { get; set; } = 0.5f;

    // Base stats
    [Export] public float BaseStrength { get; set; } = 20f;
    [Export] public float BaseAgility { get; set; } = 20f;
    [Export] public float BaseIntelligence { get; set; } = 20f;

    // Stat gain per level
    [Export] public float StrengthGain { get; set; } = 2.5f;
    [Export] public float AgilityGain { get; set; } = 2.0f;
    [Export] public float IntelligenceGain { get; set; } = 1.8f;

    // Base values
    [Export] public float BaseHealth { get; set; } = 200f;
    [Export] public float BaseMana { get; set; } = 75f;
    [Export] public float BaseArmor { get; set; } = 0f;
    [Export] public float BaseMoveSpeed { get; set; } = 8f;
    [Export] public float BaseAttackDamage { get; set; } = 30f;
    [Export] public float BaseAttackSpeed { get; set; } = 1.7f;
    [Export] public float BaseHpRegen { get; set; } = 1.0f;
    [Export] public float BaseManaRegen { get; set; } = 0.5f;
    [Export] public float ProjectileSpeed { get; set; } = 0f;

    // Dota 2 attribute formulas
    public float HealthPerStrength => 22f;
    public float HpRegenPerStrength => 0.1f;
    public float ArmorPerAgility => 1f / 6f;
    public float AttackSpeedPerAgility => 1f;
    public float ManaPerIntelligence => 12f;
    public float ManaRegenPerIntelligence => 0.05f;

    public float GetStrength(int level) => BaseStrength + StrengthGain * (level - 1);
    public float GetAgility(int level) => BaseAgility + AgilityGain * (level - 1);
    public float GetIntelligence(int level) => BaseIntelligence + IntelligenceGain * (level - 1);

    public float GetMaxHealth(int level) => BaseHealth + GetStrength(level) * HealthPerStrength;
    public float GetMaxMana(int level) => BaseMana + GetIntelligence(level) * ManaPerIntelligence;

    public float GetArmor(int level) => BaseArmor + GetAgility(level) * ArmorPerAgility;
    public float GetHpRegen(int level) => BaseHpRegen + GetStrength(level) * HpRegenPerStrength;
    public float GetManaRegen(int level) => BaseManaRegen + GetIntelligence(level) * ManaRegenPerIntelligence;

    public float GetAttackDamage(int level)
    {
        float primaryStat = PrimaryAttribute switch
        {
            HeroAttribute.Strength => GetStrength(level),
            HeroAttribute.Agility => GetAgility(level),
            HeroAttribute.Intelligence => GetIntelligence(level),
            _ => 0
        };
        return BaseAttackDamage + primaryStat;
    }
}
