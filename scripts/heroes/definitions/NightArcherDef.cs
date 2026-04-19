using AetherSurge.Core;

namespace AetherSurge.Heroes.Definitions;

/// <summary>
/// Night Archer — agility ranged carry inspired by Drow Ranger.
/// </summary>
public static class NightArcherDef
{
    public static HeroDefinition Create()
    {
        var def = new HeroDefinition();

        def.HeroId = "night_archer";
        def.DisplayName = "Selene";
        def.Title = "The Night Archer";
        def.Lore =
            "When moonlight cuts sharper than steel, Selene answers. Raised in the cold silence of the " +
            "nightwoods, she learned to kill with breathless patience: one arrow for the stride, one for " +
            "the voice, one for the heart. Her quarry never hears the second shot.\n\n" +
            "Where others wage war with noise, Selene wins with distance, discipline, and the chill of " +
            "inevitable death. Every gust is her warning. Every volley, a sentence.";
        def.Roles = new[] { HeroRole.Carry, HeroRole.Midlaner };

        def.ModelPath = "res://assets/units/heroes/Night Archer/Moon_night_archer.glb";
        def.ModelScale = 4.0f;
        def.ModelYOffset = 0f;
        def.ModelRotationY = 180f;
        def.CollisionRadius = 0.75f;
        def.CollisionHeight = 2.3f;
        def.AttackProjectileScenePath = "res://assets/units/heroes/Night Archer/arrow.glb";
        def.AttackProjectileScale = 2.2f;
        def.AttackProjectileSpeed = 46f;
        def.AttackProjectileLaunchHeight = 1.55f;
        def.AbilityIds = new[] { "frost_arrows", "gust", "multishot", "marksmanship" };

        const string P = "miya_moonlight_archer_in_game_";

        def.IdleAnimations = new[] { P + "fight_idle", P + "fight_idle2" };
        def.RunAnimations = new[] { P + "run", P + "run2", P + "fastrun" };
        def.LandingAnimations = new[] { P + "landing" };
        def.AttackAnimations = new[] { P + "attack1", P + "attack3" };
        def.DeathAnimation = P + "dead";
        def.Skill1Animations = new[] { P + "skill2" };
        def.Skill2Animations = new[] { P + "skill2" };
        def.Skill3Animations = new[] { P + "attack1", P + "attack3" };
        def.UltimateAnimations = new[] { P + "skill2" };
        def.SpawnAnimation = P + "landing";
        def.RecallAnimation = P + "recall";
        def.StunAnimation = P + "verigo";
        def.TauntAnimation = P + "taunt01";

        def.PrimaryAttribute = HeroAttribute.Agility;
        def.AttackType = AttackType.Ranged;
        def.AttackRange = 20f;
        def.BaseStrength = 18f;
        def.BaseAgility = 24f;
        def.BaseIntelligence = 17f;
        def.StrengthGain = 2.0f;
        def.AgilityGain = 3.2f;
        def.IntelligenceGain = 1.9f;
        def.BaseHealth = 200f;
        def.BaseMana = 75f;
        def.BaseMoveSpeed = 8.9f;
        def.BaseAttackDamage = 34f;
        def.BaseAttackSpeed = 1.7f;
        def.BaseArmor = 1.8f;

        return def;
    }
}
