using Godot;
using System.Collections.Generic;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Hidden passive aura for Magma Lord, modeled after Presence of the Dark Lord.
/// </summary>
public partial class PresenceOfTheDarkLordPassive : Node
{
    [Export] public float AuraRadius { get; set; } = 36f;
    static readonly float[] ArmorReductionByLevel = { -3f, -4f, -5f, -6f };

    HeroController? _owner;

    public override void _Ready()
    {
        _owner = GetParent<Node>()?.GetParent<HeroController>();
    }

    public override void _Process(double delta)
    {
        if (_owner == null || !_owner.IsAlive || GameManager.Instance == null)
            return;

        int razeLevel = 0;
        foreach (var ability in _owner.GetAbilities())
        {
            if (ability is ShadowrazeAbility)
            {
                razeLevel = Mathf.Max(razeLevel, ability.CurrentLevel);
            }
        }

        if (razeLevel <= 0)
            return;

        float armorReduction = ArmorReductionByLevel[Mathf.Clamp(razeLevel - 1, 0, ArmorReductionByLevel.Length - 1)];
        foreach (var enemy in GameManager.Instance.GetEnemiesInRange(_owner.GlobalPosition, _owner.Team, AuraRadius))
        {
            enemy.ApplyTimedArmorModifier(
                "magma_lord_presence",
                armorReduction,
                0.4f,
                "PRESENCE",
                new Color(0.92f, 0.62f, 0.28f, 1f));
        }
    }
}
