using Godot;
using AetherSurge.Core;

namespace AetherSurge.Structures;

public partial class BarracksController : CombatEntity
{
    [Export] public Lane Lane { get; set; }
    [Export] public bool IsMeleeBarracks { get; set; } = true;

    public bool IsDestroyed { get; private set; }

    [Signal] public delegate void BarracksDestroyedEventHandler(int lane, bool isMelee, int team);

    protected override void OnReady()
    {
        MaxHealth = GameConfig.BarracksHp;
        CurrentHealth = MaxHealth;
        Armor = 10f;
        MoveSpeed = 0;
        GameManager.Instance?.RegisterEntity(this);
    }

    protected override void OnDeath(CombatEntity? killer)
    {
        IsDestroyed = true;
        EmitSignal(SignalName.BarracksDestroyed, (int)Lane, IsMeleeBarracks, (int)Team);
        Visible = false;
        SetPhysicsProcess(false);
    }
}
