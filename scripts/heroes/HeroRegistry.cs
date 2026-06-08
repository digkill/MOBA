using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AetherSurge.Core;
using AetherSurge.Heroes.Definitions;

namespace AetherSurge.Heroes;

public static class HeroRegistry
{
    const string CatalogPath = "res://data/heroes/catalog.json";

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    static readonly Dictionary<string, HeroDefinition> Heroes = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> HeroJsonPaths = new(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;
    static string _defaultHeroId = "mountain_dwarf_troll";
    static string _defaultPlayerHeroId = "magma_lord";

    public static string DefaultHeroId
    {
        get
        {
            EnsureLoaded();
            return _defaultHeroId;
        }
    }

    public static string DefaultPlayerHeroId
    {
        get
        {
            EnsureLoaded();
            return _defaultPlayerHeroId;
        }
    }

    public static IReadOnlyCollection<HeroDefinition> GetAll()
    {
        EnsureLoaded();
        return Heroes.Values.ToArray();
    }

    public static HeroDefinition GetOrFallback(string? heroId, bool preferPlayerDefault = false)
    {
        EnsureLoaded();

        if (!string.IsNullOrWhiteSpace(heroId) && Heroes.TryGetValue(heroId, out var found))
            return found;

        string preferredId = preferPlayerDefault ? _defaultPlayerHeroId : _defaultHeroId;
        if (Heroes.TryGetValue(preferredId, out var preferred))
            return preferred;

        return Heroes.Values.First();
    }

    public static string? GetJsonPath(string heroId)
    {
        EnsureLoaded();
        return HeroJsonPaths.GetValueOrDefault(heroId);
    }

    public static void Reload()
    {
        _loaded = false;
        Heroes.Clear();
        HeroJsonPaths.Clear();
        EnsureLoaded();
    }

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;

        _loaded = true;
        Heroes.Clear();
        HeroJsonPaths.Clear();

        if (!TryLoadCatalog())
            LoadBuiltInFallbacks();

        if (Heroes.Count == 0)
            LoadBuiltInFallbacks();
    }

    static bool TryLoadCatalog()
    {
        if (!Godot.FileAccess.FileExists(CatalogPath))
        {
            GD.PushWarning($"Hero catalog not found at {CatalogPath}. Falling back to built-in heroes.");
            return false;
        }

        var catalog = DeserializeJson<HeroCatalogDto>(CatalogPath);
        if (catalog == null || catalog.Heroes.Count == 0)
        {
            GD.PushWarning($"Hero catalog at {CatalogPath} is empty. Falling back to built-in heroes.");
            return false;
        }

        _defaultHeroId = string.IsNullOrWhiteSpace(catalog.DefaultHeroId) ? _defaultHeroId : catalog.DefaultHeroId;
        _defaultPlayerHeroId = string.IsNullOrWhiteSpace(catalog.PlayerHeroId) ? _defaultPlayerHeroId : catalog.PlayerHeroId;

        foreach (string heroPath in catalog.Heroes)
        {
            if (string.IsNullOrWhiteSpace(heroPath))
                continue;

            var hero = LoadHeroDefinition(heroPath);
            if (hero == null)
                continue;

            Heroes[hero.HeroId] = hero;
            HeroJsonPaths[hero.HeroId] = heroPath;
        }

        if (Heroes.Count == 0)
            return false;

        if (!Heroes.ContainsKey(_defaultHeroId))
            _defaultHeroId = Heroes.Keys.First();
        if (!Heroes.ContainsKey(_defaultPlayerHeroId))
            _defaultPlayerHeroId = _defaultHeroId;

        return true;
    }

    static void LoadBuiltInFallbacks()
    {
        RegisterFallback(MountainDwarfTrollDef.Create());
        RegisterFallback(NightArcherDef.Create());
        RegisterFallback(MagmaLordDef.Create());
    }

    static void RegisterFallback(HeroDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.HeroId))
            return;

        Heroes[definition.HeroId] = definition;
    }

    static HeroDefinition? LoadHeroDefinition(string path)
    {
        if (!Godot.FileAccess.FileExists(path))
        {
            GD.PushWarning($"Hero definition file not found: {path}");
            return null;
        }

        var dto = DeserializeJson<HeroDefinitionDto>(path);
        if (dto == null)
            return null;

        string heroId = dto.Identity.HeroId.Trim();
        if (string.IsNullOrWhiteSpace(heroId))
        {
            GD.PushWarning($"Hero definition at {path} is missing identity.heroId.");
            return null;
        }

        var definition = new HeroDefinition
        {
            HeroId = heroId,
            DisplayName = string.IsNullOrWhiteSpace(dto.Identity.DisplayName) ? heroId : dto.Identity.DisplayName,
            Title = dto.Identity.Title ?? "",
            Description = dto.Identity.Description ?? "",
            Roles = ParseRoles(dto.Identity.Roles),
            IconPath = dto.Visuals.IconPath ?? "",
            ModelPath = dto.Visuals.ModelPath ?? "",
            ModelScale = dto.Visuals.ModelScale <= 0f ? 1f : dto.Visuals.ModelScale,
            ModelOffset = dto.Visuals.ModelOffset.ToVector3(),
            ModelRotationDegrees = dto.Visuals.ModelRotationDegrees.ToVector3(),
            CollisionRadius = dto.Visuals.CollisionRadius <= 0f ? 0.5f : dto.Visuals.CollisionRadius,
            CollisionHeight = dto.Visuals.CollisionHeight <= 0f ? 1.8f : dto.Visuals.CollisionHeight,
            SpawnOffset = dto.Visuals.SpawnOffset.ToVector3(),
            AttackProjectileScenePath = dto.Visuals.AttackProjectile.ScenePath ?? "",
            AttackProjectileScale = dto.Visuals.AttackProjectile.Scale <= 0f ? 1f : dto.Visuals.AttackProjectile.Scale,
            AttackProjectileSpeed = dto.Visuals.AttackProjectile.Speed <= 0f ? 34f : dto.Visuals.AttackProjectile.Speed,
            AttackProjectileLaunchHeight = dto.Visuals.AttackProjectile.LaunchHeight <= 0f ? 1.5f : dto.Visuals.AttackProjectile.LaunchHeight,
            PrimaryAttribute = ParseEnum(dto.Combat.PrimaryAttribute, HeroAttribute.Strength),
            AttackType = ParseEnum(dto.Combat.AttackType, AttackType.Melee),
            DefenseType = ParseEnum(dto.Combat.DefenseType, DefenseType.Hero),
            CanFly = dto.Combat.CanFly,
            TurnRate = dto.Combat.TurnRate <= 0f ? 0.5f : dto.Combat.TurnRate,
            AttackRange = dto.Combat.AttackRange <= 0f ? 2.5f : dto.Combat.AttackRange,
            AttackRadius = Math.Max(0f, dto.Combat.AttackRadius),
            BaseStrength = dto.Stats.BaseStrength,
            BaseAgility = dto.Stats.BaseAgility,
            BaseIntelligence = dto.Stats.BaseIntelligence,
            StrengthGain = dto.Stats.StrengthGain,
            AgilityGain = dto.Stats.AgilityGain,
            IntelligenceGain = dto.Stats.IntelligenceGain,
            BaseHealth = dto.Stats.BaseHealth <= 0f ? 200f : dto.Stats.BaseHealth,
            BaseMana = Math.Max(0f, dto.Stats.BaseMana),
            BaseMoveSpeed = dto.Stats.BaseMoveSpeed <= 0f ? 8f : dto.Stats.BaseMoveSpeed,
            BaseAttackDamage = dto.Stats.BaseAttackDamage,
            BaseAttackSpeed = dto.Stats.BaseAttackSpeed <= 0f ? 1.7f : dto.Stats.BaseAttackSpeed,
            BaseArmor = dto.Stats.BaseArmor,
            BaseHpRegen = dto.Stats.BaseHpRegen,
            BaseManaRegen = dto.Stats.BaseManaRegen,
            AbilityIds = dto.Abilities.Ids?.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray() ?? Array.Empty<string>(),
            IdleAnimations = dto.Animations.Idle?.ToArray() ?? Array.Empty<string>(),
            RunAnimations = dto.Animations.Run?.ToArray() ?? Array.Empty<string>(),
            JumpAnimations = dto.Animations.Jump?.ToArray() ?? Array.Empty<string>(),
            LandingAnimations = dto.Animations.Landing?.ToArray() ?? Array.Empty<string>(),
            AttackAnimations = dto.Animations.Attack?.ToArray() ?? Array.Empty<string>(),
            DeathAnimation = dto.Animations.Death ?? "",
            Skill1Animations = dto.Animations.Skill1?.ToArray() ?? Array.Empty<string>(),
            Skill2Animations = dto.Animations.Skill2?.ToArray() ?? Array.Empty<string>(),
            Skill3Animations = dto.Animations.Skill3?.ToArray() ?? Array.Empty<string>(),
            UltimateAnimations = dto.Animations.Ultimate?.ToArray() ?? Array.Empty<string>(),
            SpawnAnimation = dto.Animations.Spawn ?? "",
            RecallAnimation = dto.Animations.Recall ?? "",
            StunAnimation = dto.Animations.Stun ?? "",
            TauntAnimation = dto.Animations.Taunt ?? "",
            AttackSounds = dto.Audio.Attack?.ToArray() ?? Array.Empty<string>(),
            FootstepSounds = dto.Audio.Footsteps?.ToArray() ?? Array.Empty<string>(),
            Skill1Sounds = dto.Audio.Skill1?.ToArray() ?? Array.Empty<string>(),
            Skill2Sounds = dto.Audio.Skill2?.ToArray() ?? Array.Empty<string>(),
            Skill3Sounds = dto.Audio.Skill3?.ToArray() ?? Array.Empty<string>(),
            UltimateSounds = dto.Audio.Ultimate?.ToArray() ?? Array.Empty<string>(),
            DeathSounds = dto.Audio.Death?.ToArray() ?? Array.Empty<string>(),
            SpawnSounds = dto.Audio.Spawn?.ToArray() ?? Array.Empty<string>(),
            TauntSounds = dto.Audio.Taunt?.ToArray() ?? Array.Empty<string>(),
            PortraitSettings = new HeroDefinition.HeroPortraitSettings
            {
                UseLivePortrait = dto.Portrait.UseLivePortrait,
                TexturePath = dto.Portrait.TexturePath ?? "",
                ModelOffset = dto.Portrait.ModelOffset.ToVector3(),
                ModelRotationDegrees = dto.Portrait.ModelRotationDegrees.ToVector3(),
                ModelScaleMultiplier = dto.Portrait.ModelScaleMultiplier > 0f ? dto.Portrait.ModelScaleMultiplier : 0.92f,
                CameraOffset = dto.Portrait.CameraOffset.ToVector3(),
                LookAtOffset = dto.Portrait.LookAtOffset.ToVector3(),
                CameraFov = dto.Portrait.CameraFov
            }
        };

        definition.Portrait = LoadTexture(dto.Portrait.TexturePath);
        definition.MinimapIcon = LoadTexture(string.IsNullOrWhiteSpace(dto.Visuals.MinimapIconPath) ? dto.Visuals.IconPath : dto.Visuals.MinimapIconPath);
        return definition;
    }

    static T? DeserializeJson<T>(string path) where T : class
    {
        try
        {
            using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (file == null)
                return null;

            string json = file.GetAsText();
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Failed to parse JSON at {path}: {ex.Message}");
            return null;
        }
    }

    static Texture2D? LoadTexture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        return GD.Load<Texture2D>(path);
    }

    static HeroRole[] ParseRoles(List<string>? roles)
    {
        if (roles == null || roles.Count == 0)
            return new[] { HeroRole.Carry };

        var parsed = new List<HeroRole>();
        foreach (string role in roles)
        {
            if (Enum.TryParse<HeroRole>(role, true, out var result))
                parsed.Add(result);
        }

        return parsed.Count > 0 ? parsed.ToArray() : new[] { HeroRole.Carry };
    }

    static TEnum ParseEnum<TEnum>(string? value, TEnum fallback) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return Enum.TryParse<TEnum>(value, true, out var result) ? result : fallback;
    }

    sealed class HeroCatalogDto
    {
        public string DefaultHeroId { get; set; } = "";
        public string PlayerHeroId { get; set; } = "";
        public List<string> Heroes { get; set; } = new();
    }

    sealed class HeroDefinitionDto
    {
        public HeroIdentityDto Identity { get; set; } = new();
        public HeroVisualsDto Visuals { get; set; } = new();
        public HeroCombatDto Combat { get; set; } = new();
        public HeroStatsDto Stats { get; set; } = new();
        public HeroAbilitiesDto Abilities { get; set; } = new();
        public HeroPortraitDto Portrait { get; set; } = new();
        public HeroAnimationsDto Animations { get; set; } = new();
        public HeroAudioDto Audio { get; set; } = new();
    }

    sealed class HeroIdentityDto
    {
        public string HeroId { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Roles { get; set; } = new();
    }

    sealed class HeroVisualsDto
    {
        public string IconPath { get; set; } = "";
        public string MinimapIconPath { get; set; } = "";
        public string ModelPath { get; set; } = "";
        public float ModelScale { get; set; } = 1f;
        public Vector3Dto ModelOffset { get; set; } = new();
        public Vector3Dto ModelRotationDegrees { get; set; } = new();
        public Vector3Dto SpawnOffset { get; set; } = new();
        public float CollisionRadius { get; set; } = 0.5f;
        public float CollisionHeight { get; set; } = 1.8f;
        public ProjectileVisualDto AttackProjectile { get; set; } = new();
    }

    sealed class ProjectileVisualDto
    {
        public string ScenePath { get; set; } = "";
        public float Scale { get; set; } = 1f;
        public float Speed { get; set; } = 34f;
        public float LaunchHeight { get; set; } = 1.5f;
    }

    sealed class HeroCombatDto
    {
        public string PrimaryAttribute { get; set; } = "Strength";
        public string AttackType { get; set; } = "Melee";
        public string DefenseType { get; set; } = "Hero";
        public bool CanFly { get; set; }
        public float TurnRate { get; set; } = 0.5f;
        public float AttackRange { get; set; } = 2.5f;
        public float AttackRadius { get; set; }
    }

    sealed class HeroStatsDto
    {
        public float BaseStrength { get; set; } = 20f;
        public float BaseAgility { get; set; } = 20f;
        public float BaseIntelligence { get; set; } = 20f;
        public float StrengthGain { get; set; } = 2.5f;
        public float AgilityGain { get; set; } = 2.0f;
        public float IntelligenceGain { get; set; } = 1.8f;
        public float BaseHealth { get; set; } = 200f;
        public float BaseMana { get; set; } = 75f;
        public float BaseMoveSpeed { get; set; } = 8f;
        public float BaseAttackDamage { get; set; } = 30f;
        public float BaseAttackSpeed { get; set; } = 1.7f;
        public float BaseArmor { get; set; }
        public float BaseHpRegen { get; set; } = 1f;
        public float BaseManaRegen { get; set; } = 0.5f;
    }

    sealed class HeroAbilitiesDto
    {
        public List<string>? Ids { get; set; } = new();
    }

    sealed class HeroPortraitDto
    {
        public bool UseLivePortrait { get; set; } = true;
        public string TexturePath { get; set; } = "";
        public Vector3Dto ModelOffset { get; set; } = new();
        public Vector3Dto ModelRotationDegrees { get; set; } = new();
        public float ModelScaleMultiplier { get; set; } = 0.92f;
        public Vector3Dto CameraOffset { get; set; } = new();
        public Vector3Dto LookAtOffset { get; set; } = new();
        public float CameraFov { get; set; }
    }

    sealed class HeroAnimationsDto
    {
        public List<string>? Idle { get; set; } = new();
        public List<string>? Run { get; set; } = new();
        public List<string>? Jump { get; set; } = new();
        public List<string>? Landing { get; set; } = new();
        public List<string>? Attack { get; set; } = new();
        public string Death { get; set; } = "";
        public List<string>? Skill1 { get; set; } = new();
        public List<string>? Skill2 { get; set; } = new();
        public List<string>? Skill3 { get; set; } = new();
        public List<string>? Ultimate { get; set; } = new();
        public string Spawn { get; set; } = "";
        public string Recall { get; set; } = "";
        public string Stun { get; set; } = "";
        public string Taunt { get; set; } = "";
    }

    sealed class HeroAudioDto
    {
        public List<string>? Attack { get; set; } = new();
        public List<string>? Footsteps { get; set; } = new();
        public List<string>? Skill1 { get; set; } = new();
        public List<string>? Skill2 { get; set; } = new();
        public List<string>? Skill3 { get; set; } = new();
        public List<string>? Ultimate { get; set; } = new();
        public List<string>? Death { get; set; } = new();
        public List<string>? Spawn { get; set; } = new();
        public List<string>? Taunt { get; set; } = new();
    }

    sealed class Vector3Dto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public Vector3 ToVector3() => new(X, Y, Z);
    }
}
