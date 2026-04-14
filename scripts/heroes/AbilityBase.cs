using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes;

public partial class AbilityBase : Node
{
    [Export] public string AbilityName { get; set; } = "Ability";
    [Export] public string Description { get; set; } = "";
    [Export] public AbilityTargetType TargetType { get; set; } = AbilityTargetType.NoTarget;
    [Export] public AbilityBehavior Behavior { get; set; } = AbilityBehavior.Instant;
    [Export] public DamageType DamageType { get; set; } = DamageType.Magical;
    [Export] public float ManaCost { get; set; } = 100f;
    [Export] public float Cooldown { get; set; } = 10f;
    [Export] public float CastRange { get; set; } = 20f;
    [Export] public float CastPoint { get; set; } = 0.3f;
    [Export] public float Damage { get; set; } = 100f;
    [Export] public float Duration { get; set; }
    [Export] public float Radius { get; set; }
    [Export] public int MaxLevel { get; set; } = 4;
    [Export] public Texture2D? Icon { get; set; }

    public int CurrentLevel { get; set; }
    public float CooldownRemaining { get; set; }
    public bool IsOnCooldown => CooldownRemaining > 0;
    public bool IsLearned => CurrentLevel > 0;

    protected new HeroController? Owner;

    [Signal] public delegate void AbilityCastEventHandler(AbilityBase ability, Vector3 target);
    [Signal] public delegate void CooldownChangedEventHandler(float remaining, float total);
    [Signal] public delegate void LevelChangedEventHandler(int level);

    public override void _Ready()
    {
        Owner = GetParent<Node>()?.GetParent<HeroController>();
    }

    public override void _Process(double delta)
    {
        if (CooldownRemaining > 0)
        {
            CooldownRemaining -= (float)delta;
            if (CooldownRemaining < 0) CooldownRemaining = 0;
            EmitSignal(SignalName.CooldownChanged, CooldownRemaining, Cooldown);
        }
    }

    public virtual bool CanCast()
    {
        if (!IsLearned) return false;
        if (IsOnCooldown) return false;
        if (Owner == null) return false;
        if (Owner.IsSilenced) return false;
        if (!Owner.HasMana(GetManaCost())) return false;
        return true;
    }

    public virtual void LevelUp()
    {
        if (CurrentLevel < MaxLevel)
        {
            CurrentLevel++;
            EmitSignal(SignalName.LevelChanged, CurrentLevel);
        }
    }

    public float GetManaCost() => ManaCost;
    public float GetCooldown() => Cooldown;
    public float GetDamage() => Damage * CurrentLevel;
    public float GetDuration() => Duration;

    public virtual void Cast(Vector3 targetPosition, CombatEntity? targetEntity = null)
    {
        if (!CanCast()) return;

        Owner?.SpendMana(GetManaCost());
        CooldownRemaining = GetCooldown();
        EmitSignal(SignalName.AbilityCast, this, targetPosition);

        ExecuteAbility(targetPosition, targetEntity);
    }

    protected virtual void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        // Override in derived classes
    }

    public virtual void CancelCast()
    {
        // Override for channeled abilities
    }
}
