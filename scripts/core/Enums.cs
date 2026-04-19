namespace AetherSurge.Core;

public enum Team
{
    Radiant = 0,
    Dire = 1,
    Neutral = 2
}

public enum Lane
{
    Top,
    Mid,
    Bot
}

public enum GamePhase
{
    MainMenu,
    HeroSelect,
    PreGame,
    Playing,
    PostGame
}

public enum DamageType
{
    Physical,
    Magical,
    Pure
}

public enum AttackType
{
    Melee,
    Ranged
}

public enum DefenseType
{
    None,
    Light,
    Medium,
    Heavy,
    Hero,
    Structure,
    Fortified
}

public enum HeroAttribute
{
    Strength,
    Agility,
    Intelligence
}

public enum AbilityTargetType
{
    NoTarget,
    PointTarget,
    UnitTarget,
    PointOrUnitTarget,
    Passive,
    Toggle,
    Directional
}

public enum AbilityBehavior
{
    Instant,
    Channeled,
    Passive,
    Toggle
}

public enum StructureType
{
    TowerT1,
    TowerT2,
    TowerT3,
    TowerT4,
    MeleeBarracks,
    RangedBarracks,
    Ancient
}

public enum CreepType
{
    Melee,
    Ranged,
    Siege,
    Super
}

public enum ItemSlot
{
    Slot1, Slot2, Slot3,
    Slot4, Slot5, Slot6,
    TPSlot, NeutralSlot, Backpack1,
    Backpack2, Backpack3
}
