using AetherSurge.Core;

namespace AetherSurge.Heroes.Definitions;

/// <summary>
/// Mountain Dwarf Troll — a ferocious Strength melee carry
/// who grows stronger with each swing of his mighty axe.
/// </summary>
public static class MountainDwarfTrollDef
{
    public static HeroDefinition Create()
    {
        var def = new HeroDefinition();

        // ── Identity ──
        def.HeroId = "mountain_dwarf_troll";
        def.DisplayName = "Gorrak";
        def.Title = "The Mountain Dwarf Troll";
        def.Lore =
            "Deep beneath the Ironspine Mountains, where magma rivers carve through ancient stone, " +
            "the Dwarf-Troll clans have waged war for a thousand years. Gorrak was born between worlds — " +
            "half dwarf, half mountain troll — cast out by both kin. Raised by the forge-fires alone, " +
            "he shaped his rage into an axe of living ore that grows heavier with every foe it fells.\n\n" +
            "When the Aether Surge tore the veil between realms, Gorrak saw his chance: " +
            "not to belong, but to conquer. Each battlefield is a crucible, and Gorrak " +
            "emerges harder, fiercer, unstoppable. They called him monster. " +
            "He made it a title.\n\n" +
            "\"I don't need a clan. I need a battlefield.\" — Gorrak";
        def.Roles = new[] { HeroRole.Carry, HeroRole.Offlaner };

        // ── 3D Model ──
        def.ModelPath = "res://assets/units/heroes/Mountain Dwarf Troll/Mountain Dwarf Troll.glb";
        def.ModelScale = 2.4f;
        def.ModelYOffset = 0f;
        def.ModelRotationY = 180f;
        def.CollisionRadius = 1.0f;
        def.CollisionHeight = 3.6f;
        def.AbilityIds = new[] { "raging_cleave", "stone_skin", "ground_slam", "berserkers_fury" };

        // ── Animation Mapping ──
        const string P = "aulus_warrior_of_ferocity_in_game_";

        def.IdleAnimations = new[] { P + "fight_idle", P + "fight_idle2", P + "fight_idle3" };
        def.RunAnimations = new[] { P + "run", P + "run2" };
        def.LandingAnimations = new[] { P + "landing" };
        def.AttackAnimations = new[] {
            P + "attack1", P + "attack2", P + "attack3",
            P + "attack4", P + "attack5", P + "attack6"
        };
        def.DeathAnimation = P + "dead";
        def.Skill1Animations = new[] { P + "skill1_1", P + "skill1_2", P + "skill1_3" };
        def.Skill2Animations = new[] { P + "skill2", P + "skill2_1" };
        def.Skill3Animations = new[] { P + "skill3", P + "skill3_1" };
        def.UltimateAnimations = new[] { P + "skill3", P + "skill3_1" };
        def.SpawnAnimation = P + "landing";
        def.RecallAnimation = P + "recall";
        def.StunAnimation = P + "verigo";
        def.TauntAnimation = P + "taunt01";

        // ── Base Stats ──
        def.PrimaryAttribute = HeroAttribute.Strength;
        def.AttackType = AttackType.Melee;
        def.AttackRange = 5f;
        def.BaseStrength = 25f;
        def.BaseAgility = 14f;
        def.BaseIntelligence = 12f;
        def.StrengthGain = 3.4f;
        def.AgilityGain = 1.4f;
        def.IntelligenceGain = 1.0f;
        def.BaseHealth = 200f;
        def.BaseMana = 75f;
        def.BaseMoveSpeed = 8.5f;
        def.BaseAttackDamage = 38f;
        def.BaseAttackSpeed = 1.7f;
        def.BaseArmor = 3f;

        return def;
    }
}
