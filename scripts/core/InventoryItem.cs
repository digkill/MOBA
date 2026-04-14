using Godot;

namespace AetherSurge.Core;

public sealed record InventoryItem(
    string Id,
    string Name,
    string ShortLabel,
    int Cost,
    int StrengthBonus = 0,
    int AgilityBonus = 0,
    int IntelligenceBonus = 0,
    int DamageBonus = 0,
    float ArmorBonus = 0f,
    float MoveSpeedBonus = 0f,
    int RestoreHealth = 0,
    int RestoreMana = 0,
    string Description = "",
    ItemSlot? PreferredSlot = null,
    float Cooldown = 0f,
    bool ConsumeOnUse = false,
    float ActiveMoveSpeedBonus = 0f,
    float ActiveMoveSpeedDuration = 0f,
    bool TeleportToFountain = false,
    Texture2D? Icon = null
);
