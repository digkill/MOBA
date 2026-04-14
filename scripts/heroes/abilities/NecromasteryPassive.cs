using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Hidden passive that exposes soul count through the hero controller.
/// </summary>
public partial class NecromasteryPassive : Node
{
    HeroController? _owner;

    public override void _Ready()
    {
        _owner = GetParent<Node>()?.GetParent<HeroController>();
    }

    public override void _Process(double delta)
    {
        if (_owner == null)
            return;

        if (_owner.SoulCount > 0)
        {
            _owner.SetPersistentVisibleStatusEffect(
                "magma_lord_necromastery",
                $"SOULS {_owner.SoulCount}",
                new Color(1f, 0.58f, 0.22f, 1f),
                false);
        }
        else
        {
            _owner.RemoveVisibleStatusEffect("magma_lord_necromastery");
        }
    }
}
