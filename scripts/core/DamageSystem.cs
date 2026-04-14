using Godot;

namespace AetherSurge.Core;

public static class DamageSystem
{
    public static float CalculateDamage(float rawDamage, DamageType type, CombatEntity target)
    {
        return type switch
        {
            DamageType.Physical => CalculatePhysicalDamage(rawDamage, target.Armor),
            DamageType.Magical => CalculateMagicalDamage(rawDamage, target.MagicResistance),
            DamageType.Pure => rawDamage,
            _ => rawDamage
        };
    }

    static float CalculatePhysicalDamage(float damage, float armor)
    {
        // Dota 2 armor formula: multiplier = 1 - (0.06 * armor) / (1 + 0.06 * |armor|)
        float multiplier;
        if (armor >= 0)
            multiplier = 1f - (0.06f * armor) / (1f + 0.06f * armor);
        else
            multiplier = 1f + (0.06f * Mathf.Abs(armor)) / (1f + 0.06f * Mathf.Abs(armor));

        return Mathf.Max(0, damage * multiplier);
    }

    static float CalculateMagicalDamage(float damage, float magicResistance)
    {
        return Mathf.Max(0, damage * (1f - magicResistance));
    }

    public static float ArmorToReduction(float armor)
    {
        if (armor >= 0)
            return (0.06f * armor) / (1f + 0.06f * armor);
        return -(0.06f * Mathf.Abs(armor)) / (1f + 0.06f * Mathf.Abs(armor));
    }
}
