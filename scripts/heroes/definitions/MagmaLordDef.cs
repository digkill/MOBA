using AetherSurge.Core;

namespace AetherSurge.Heroes.Definitions;

/// <summary>
/// Magma Lord — fiery ranged nuker using a Shadow Fiend-style spell kit.
/// </summary>
public static class MagmaLordDef
{
    public static HeroDefinition Create()
    {
        var def = new HeroDefinition();

        def.HeroId = "magma_lord";
        def.DisplayName = "Magma Lord";
        def.Title = "The Ember Tyrant";
        def.Lore =
            "Born from a furnace-heart beneath a dead volcano, the Magma Lord walks like a living eruption. " +
            "His body is plated in cooled obsidian, but every crack in that armor glows with a world-ending heat. " +
            "Where he treads, stone softens, ash rises, and fear arrives first.\n\n" +
            "He fights as a classic ranged soul-flayer archetype: three razes at different distances and a devastating " +
            "area requiem, all wrapped in a body of fire and basalt.";
        def.Roles = new[] { HeroRole.Carry, HeroRole.Midlaner };

        def.ModelPath = "res://assets/units/heroes/Magma Lord/magm lord.glb";
        def.ModelScale = 3.4f;
        def.ModelYOffset = 0f;
        def.ModelRotationY = 180f;
        def.CollisionRadius = 0.9f;
        def.CollisionHeight = 2.8f;
        def.AttackProjectileScenePath = "res://assets/units/heroes/Night Archer/arrow.glb";
        def.AttackProjectileScale = 2.2f;
        def.AttackProjectileSpeed = 46f;
        def.AttackProjectileLaunchHeight = 1.7f;
        def.AbilityIds = new[]
        {
            "necromastery",
            "presence_of_the_dark_lord",
            "shadowraze_near",
            "shadowraze_mid",
            "shadowraze_far",
            "requiem_of_souls"
        };

        def.IdleAnimations = new[]
        {
            "Armature_Stand_full",
            "Armature_Stand 01_full",
            "Armature_Stand Alternate_full",
            "Armature_Stand Alternate 01_full",
            "Armature_Stand Alternate 02_full",
            "Armature_GLstand B_full"
        };
        def.RunAnimations = new[]
        {
            "Armature_Stand Ready_full",
            "Armature_Stand Ready Start S_full",
            "Armature_Stand Start S_full"
        };
        def.LandingAnimations = new[] { "Armature_Stand Ready_full" };
        def.AttackAnimations = new[]
        {
            "Armature_Attack_full",
            "Armature_Attack 01_full",
            "Armature_Attack 02_full"
        };
        def.DeathAnimation = "";
        def.Skill1Animations = new[] { "Armature_Spell A_full", "Armature_Spell Q_full" };
        def.Skill2Animations = new[] { "Armature_Spell K_full", "Armature_Spell M_full" };
        def.Skill3Animations = new[] { "Armature_Spell N_full", "Armature_Spell O_full" };
        def.UltimateAnimations = new[] { "Armature_Channel_full", "Armature_Spell O_full" };
        def.SpawnAnimation = "Armature_Stand Start S_full";
        def.RecallAnimation = "Armature_Channel Hearth_full";
        def.StunAnimation = "Armature_Stand Ready_full";
        def.TauntAnimation = "Armature_Taunt_full";

        def.PrimaryAttribute = HeroAttribute.Agility;
        def.AttackType = AttackType.Ranged;
        def.AttackRange = 21f;
        def.BaseStrength = 19f;
        def.BaseAgility = 25f;
        def.BaseIntelligence = 18f;
        def.StrengthGain = 2.3f;
        def.AgilityGain = 3.5f;
        def.IntelligenceGain = 2.0f;
        def.BaseHealth = 200f;
        def.BaseMana = 75f;
        def.BaseMoveSpeed = 9.1f;
        def.BaseAttackDamage = 36f;
        def.BaseAttackSpeed = 1.7f;
        def.BaseArmor = 2.2f;

        return def;
    }
}
