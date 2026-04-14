using Godot;

namespace AetherSurge.Core;

public static class GameConfig
{
    /// <summary>World extent used for camera pan clamp, flat nav mesh, fog plane, minimap scale. Must cover authored spawns/bases (playground markers sit around ±180).</summary>
    public const float MapSize = 520f;
    public const float MapHalf = 260f;

    // Creep waves
    public const float CreepSpawnInterval = 30f;
    public const int MeleeCreepsPerWave = 4;
    public const int RangedCreepsPerWave = 1;
    public const float SiegeCreepInterval = 210f; // every 7th wave
    public const float SuperCreepHpMultiplier = 2f;

    // Creep stats
    public const float MeleeCreepHp = 550f;
    public const float MeleeCreepDamage = 21f;
    public const float MeleeCreepArmor = 2f;
    public const float MeleeCreepSpeed = 6f;
    public const float MeleeCreepBounty = 40f;
    public const float MeleeCreepXp = 57f;

    public const float RangedCreepHp = 300f;
    public const float RangedCreepDamage = 25f;
    public const float RangedCreepArmor = 0f;
    public const float RangedCreepSpeed = 6f;
    public const float RangedCreepBounty = 48f;
    public const float RangedCreepXp = 69f;
    public const float RangedCreepAttackRange = 12f;

    // Tower stats
    public const float TowerT1Hp = 1800f;
    public const float TowerT1Damage = 110f;
    public const float TowerT1Armor = 17f;
    public const float TowerAttackRange = 25f;
    public const float TowerAttackSpeed = 1f;

    // Ancient
    public const float AncientHp = 4250f;
    public const float AncientArmor = 15f;

    // Barracks
    public const float BarracksHp = 2200f;

    // Hero defaults
    public const float BaseHeroSpeed = 8f;
    public const float HeroRespawnTimePerLevel = 4f;
    public const float StartingGold = 600f;
    public const float PassiveGoldPerSecond = 1f;
    public const int MaxHeroLevel = 30;
    public const float XpPerLevel = 230f;
    public const float XpScaling = 1.15f;

    // Camera
    public const float CameraMoveSpeed = 40f;
    public const float CameraEdgeScrollZone = 30f;
    public const float CameraZoomSpeed = 2f;
    public const float CameraMinZoom = 15f;
    public const float CameraMaxZoom = 50f;
    public const float CameraDefaultZoom = 30f;
    public const float CameraAngleDeg = 60f;

    // Dota-like day/night cycle
    public const float DayDurationSeconds = 300f;
    public const float NightDurationSeconds = 300f;
    public const float DayNightTransitionSeconds = 10f;

    // Map layout — Y=0 plane. Minimap: +X right, +Z down (see MinimapController.WorldToMinimap).
    // Dota-like: Radiant (light) bottom-left, Dire (dark) top-right.
    public static readonly Vector3 RadiantFountain = new(-90, 0, 90);
    public static readonly Vector3 DireFountain = new(90, 0, -90);

    public static readonly Vector3 RadiantAncient = new(-80, 0, 80);
    public static readonly Vector3 DireAncient = new(80, 0, -80);

    // Tower positions per team per lane: [team][lane][tier index 0-2]
    public static readonly Vector3[][] RadiantTowers =
    {
        // Top lane
        new[] { new Vector3(-75, 0, -35), new Vector3(-75, 0, 5), new Vector3(-75, 0, 50) },
        // Mid lane
        new[] { new Vector3(-5, 0, 5), new Vector3(-30, 0, 30), new Vector3(-55, 0, 55) },
        // Bot lane
        new[] { new Vector3(35, 0, 75), new Vector3(-5, 0, 75), new Vector3(-50, 0, 75) }
    };

    public static readonly Vector3[][] DireTowers =
    {
        // Top lane
        new[] { new Vector3(-35, 0, -75), new Vector3(5, 0, -75), new Vector3(50, 0, -75) },
        // Mid lane
        new[] { new Vector3(5, 0, -5), new Vector3(30, 0, -30), new Vector3(55, 0, -55) },
        // Bot lane
        new[] { new Vector3(75, 0, 35), new Vector3(75, 0, -5), new Vector3(75, 0, -50) }
    };

    // Base tower positions (T4) — two towers guarding the ancient
    public static readonly Vector3[] RadiantBaseTowers =
    {
        new(-72, 0, 76), new(-76, 0, 72)
    };

    public static readonly Vector3[] DireBaseTowers =
    {
        new(72, 0, -76), new(76, 0, -72)
    };

    // Lane waypoints for creep pathing
    public static readonly Vector3[][] RadiantLaneWaypoints =
    {
        // Top: along west edge toward Dire
        new[] { new Vector3(-80, 0, 70), new Vector3(-80, 0, 0), new Vector3(-80, 0, -70), new Vector3(-40, 0, -80), new Vector3(0, 0, -80), new Vector3(80, 0, -80) },
        // Mid: diagonal through river
        new[] { new Vector3(-65, 0, 65), new Vector3(-35, 0, 35), new Vector3(0, 0, 0), new Vector3(35, 0, -35), new Vector3(65, 0, -65) },
        // Bot: along south edge toward Dire
        new[] { new Vector3(-70, 0, 80), new Vector3(0, 0, 80), new Vector3(70, 0, 80), new Vector3(80, 0, 40), new Vector3(80, 0, 0), new Vector3(80, 0, -80) }
    };

    public static readonly Vector3[][] DireLaneWaypoints =
    {
        // Top: toward Radiant (mirror of Radiant bot approach)
        new[] { new Vector3(80, 0, -70), new Vector3(80, 0, 0), new Vector3(80, 0, 70), new Vector3(40, 0, 80), new Vector3(0, 0, 80), new Vector3(-80, 0, 80) },
        // Mid
        new[] { new Vector3(65, 0, -65), new Vector3(35, 0, -35), new Vector3(0, 0, 0), new Vector3(-35, 0, 35), new Vector3(-65, 0, 65) },
        // Bot
        new[] { new Vector3(70, 0, -80), new Vector3(0, 0, -80), new Vector3(-70, 0, -80), new Vector3(-80, 0, -40), new Vector3(-80, 0, 0), new Vector3(-80, 0, 80) }
    };

    public static float GetXpForLevel(int level)
    {
        if (level <= 1) return 0;
        float total = 0;
        for (int i = 2; i <= level; i++)
            total += XpPerLevel * Mathf.Pow(XpScaling, i - 2);
        return total;
    }
}
