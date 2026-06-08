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
    public sealed class HeroPortraitSettings
    {
        public bool UseLivePortrait { get; set; } = true;
        public string TexturePath { get; set; } = "";
        public Vector3 ModelOffset { get; set; } = Vector3.Zero;
        public Vector3 ModelRotationDegrees { get; set; } = Vector3.Zero;
        public float ModelScaleMultiplier { get; set; } = 0.92f;
        public Vector3 CameraOffset { get; set; } = Vector3.Zero;
        public Vector3 LookAtOffset { get; set; } = Vector3.Zero;
        public float CameraFov { get; set; }
    }

    // ── Identity ──
    [Export] public string HeroId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "Unknown Hero";
    [Export] public string Title { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public Texture2D? Portrait { get; set; }
    [Export] public Texture2D? MinimapIcon { get; set; }
    [Export] public string IconPath { get; set; } = "";
    public HeroRole[] Roles { get; set; } = { HeroRole.Carry };

    // ── 3D Model ──
    [Export] public string ModelPath { get; set; } = "";
    [Export] public float ModelScale { get; set; } = 1f;
    [Export] public Vector3 ModelOffset { get; set; } = Vector3.Zero;
    [Export] public Vector3 ModelRotationDegrees { get; set; } = Vector3.Zero;
    [Export] public float CollisionRadius { get; set; } = 0.5f;
    [Export] public float CollisionHeight { get; set; } = 1.8f;
    [Export] public string AttackProjectileScenePath { get; set; } = "";
    [Export] public float AttackProjectileScale { get; set; } = 1f;
    [Export] public float AttackProjectileSpeed { get; set; } = 34f;
    [Export] public float AttackProjectileLaunchHeight { get; set; } = 1.5f;
    [Export] public Vector3 SpawnOffset { get; set; } = Vector3.Zero;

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
    [Export] public Core.DefenseType DefenseType { get; set; } = Core.DefenseType.Hero;
    [Export] public bool CanFly { get; set; }
    [Export] public float TurnRate { get; set; } = 0.5f;
    [Export] public float AttackRange { get; set; } = 2.5f;
    [Export] public float AttackRadius { get; set; } = 0f;
    [Export] public float BaseStrength { get; set; } = 22f;
    [Export] public float BaseAgility { get; set; } = 18f;
    [Export] public float BaseIntelligence { get; set; } = 16f;
    [Export] public float StrengthGain { get; set; } = 3.0f;
    [Export] public float AgilityGain { get; set; } = 1.5f;
    [Export] public float IntelligenceGain { get; set; } = 1.2f;
    [Export] public float BaseHealth { get; set; } = 200f;
    [Export] public float BaseMana { get; set; } = 75f;
    [Export] public float BaseMoveSpeed { get; set; } = 8f;
    [Export] public float BaseAttackDamage { get; set; } = 35f;
    [Export] public float BaseAttackSpeed { get; set; } = 1.7f;
    [Export] public float BaseArmor { get; set; } = 2f;
    [Export] public float BaseHpRegen { get; set; } = 1f;
    [Export] public float BaseManaRegen { get; set; } = 0.5f;

    public string[] AbilityIds { get; set; } = System.Array.Empty<string>();
    public HeroPortraitSettings PortraitSettings { get; set; } = new();

    public string Lore
    {
        get => Description;
        set => Description = value;
    }

    public float ModelYOffset
    {
        get => ModelOffset.Y;
        set => ModelOffset = new Vector3(ModelOffset.X, value, ModelOffset.Z);
    }

    public float ModelRotationY
    {
        get => ModelRotationDegrees.Y;
        set => ModelRotationDegrees = new Vector3(ModelRotationDegrees.X, value, ModelRotationDegrees.Z);
    }

    public HeroData ToHeroData()
    {
        var data = new HeroData();
        data.HeroId = HeroId;
        data.HeroName = DisplayName;
        data.PrimaryAttribute = PrimaryAttribute;
        data.AttackType = AttackType;
        data.DefenseType = DefenseType;
        data.AttackRange = AttackRange;
        data.AttackRadius = AttackRadius;
        data.CanFly = CanFly;
        data.TurnRate = TurnRate;
        data.BaseStrength = BaseStrength;
        data.BaseAgility = BaseAgility;
        data.BaseIntelligence = BaseIntelligence;
        data.StrengthGain = StrengthGain;
        data.AgilityGain = AgilityGain;
        data.IntelligenceGain = IntelligenceGain;
        data.BaseHealth = BaseHealth;
        data.BaseMana = BaseMana;
        data.BaseMoveSpeed = BaseMoveSpeed;
        data.BaseAttackDamage = BaseAttackDamage;
        data.BaseAttackSpeed = BaseAttackSpeed;
        data.BaseArmor = BaseArmor;
        data.BaseHpRegen = BaseHpRegen;
        data.BaseManaRegen = BaseManaRegen;
        data.ProjectileSpeed = AttackProjectileSpeed;
        return data;
    }
}
