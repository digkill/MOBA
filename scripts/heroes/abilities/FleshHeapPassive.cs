using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

public partial class FleshHeapPassive : AbilityBase
{
    [Export] public float StackBonus { get; set; } = 0.3f;

    int _stacks;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Flesh Heap";
        Description = "Passive: permanently gains Strength whenever the Butcher secures a kill.";
        TargetType = AbilityTargetType.Passive;
        Behavior = AbilityBehavior.Passive;
        ManaCost = 0f;
        Cooldown = 0f;
        Damage = 0f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("flesh");

        if (Owner != null)
            Owner.EnemyKilled += OnEnemyKilled;
    }

    public override void _ExitTree()
    {
        if (Owner != null)
            Owner.EnemyKilled -= OnEnemyKilled;
    }

    public override bool CanCast() => false;

    void OnEnemyKilled(CombatEntity victim)
    {
        if (Owner == null || !IsLearned)
            return;

        _stacks++;
        float bonus = StackBonus * Mathf.Max(1, CurrentLevel);
        Owner.AddPermanentStrength(bonus);
        Owner.SetPersistentVisibleStatusEffect(
            "butcher_flesh_heap",
            $"HEAP {_stacks}",
            new Color(0.88f, 0.38f, 0.24f, 1f),
            false);
    }
}
