using Godot;
using System.Collections.Generic;

namespace AetherSurge.Heroes;

public enum HeroRole { Carry, Support, Offlaner, Midlaner, Jungler }

/// <summary>
/// Full hero identity: lore, stats, model, animations, sounds, abilities.
/// </summary>
[GlobalClass]
public partial class HeroDefinition : Resource
{
    // ── Identity ──
    [Export] public string HeroId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "Unknown Hero";
    [Export] public string Title { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Lore { get; set; } = "";
    [Export] public Texture2D? Portrait { get; set; }
    [Export] public Texture2D? MinimapIcon { get; set; }
    public HeroRole[] Roles { get; set; } = { HeroRole.Carry };

    // ── 3D Model ──
    [Export] public string ModelPath { get; set; } = "";
    [Export] public float ModelScale { get; set; } = 1f;
    [Export] public float ModelYOffset { get; set; } = 0f;
    [Export] public float ModelRotationY { get; set; } = 0f;
    [Export] public float CollisionRadius { get; set; } = 0.5f;
    [Export] public float CollisionHeight { get; set; } = 1.8f;
    [Export] public string AttackProjectileScenePath { get; set; } = "";
    [Export] public float AttackProjectileScale { get; set; } = 1f;
    [Export] public float AttackProjectileSpeed { get; set; } = 34f;
    [Export] public float AttackProjectileLaunchHeight { get; set; } = 1.5f;

    // ── Animation mapping (game action → GLB animation name) ──
    [Export] public string[] IdleAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] RunAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] JumpAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] LandingAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] AttackAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string DeathAnimation { get; set; } = "";
    [Export] public string[] Skill1Animations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] Skill2Animations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] Skill3Animations { get; set; } = System.Array.Empty<string>();
    [Export] public string[] UltimateAnimations { get; set; } = System.Array.Empty<string>();
    [Export] public string SpawnAnimation { get; set; } = "";
    [Export] public string RecallAnimation { get; set; } = "";
    [Export] public string StunAnimation { get; set; } = "";
    [Export] public string TauntAnimation { get; set; } = "";

    // ── Sound paths ──
    [Export] public string[] AttackSounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] FootstepSounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] Skill1Sounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] Skill2Sounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] Skill3Sounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] UltimateSounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] DeathSounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] SpawnSounds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] TauntSounds { get; set; } = System.Array.Empty<string>();

    // ── Base Stats (Dota 2 style) ──
    [Export] public Core.HeroAttribute PrimaryAttribute { get; set; } = Core.HeroAttribute.Strength;
    [Export] public Core.AttackType AttackType { get; set; } = Core.AttackType.Melee;
    [Export] public float AttackRange { get; set; } = 2.5f;
    [Export] public float BaseStrength { get; set; } = 22f;
    [Export] public float BaseAgility { get; set; } = 18f;
    [Export] public float BaseIntelligence { get; set; } = 16f;
    [Export] public float StrengthGain { get; set; } = 3.0f;
    [Export] public float AgilityGain { get; set; } = 1.5f;
    [Export] public float IntelligenceGain { get; set; } = 1.2f;
    [Export] public float BaseMoveSpeed { get; set; } = 8f;
    [Export] public float BaseAttackDamage { get; set; } = 35f;
    [Export] public float BaseArmor { get; set; } = 2f;

    public HeroData ToHeroData()
    {
        var data = new HeroData();
        data.HeroName = DisplayName;
        data.PrimaryAttribute = PrimaryAttribute;
        data.AttackType = AttackType;
        data.AttackRange = AttackRange;
        data.BaseStrength = BaseStrength;
        data.BaseAgility = BaseAgility;
        data.BaseIntelligence = BaseIntelligence;
        data.StrengthGain = StrengthGain;
        data.AgilityGain = AgilityGain;
        data.IntelligenceGain = IntelligenceGain;
        data.BaseMoveSpeed = BaseMoveSpeed;
        data.BaseAttackDamage = BaseAttackDamage;
        data.BaseArmor = BaseArmor;
        return data;
    }
}
