using Godot;
using AetherSurge.Core;

namespace AetherSurge.Creeps;

public partial class CreepController : CombatEntity
{
    [Export] public CreepType CreepType { get; set; } = CreepType.Melee;
    [Export] public Lane Lane { get; set; }
    [Export] public float BountyGold { get; set; } = 40f;
    [Export] public float BountyXp { get; set; } = 57f;

    Vector3[] _waypoints = System.Array.Empty<Vector3>();
    int _currentWaypointIndex;
    float _aggroRange = 12f;
    float _chaseRange = 15f;
    float _attackTimer;
    CombatEntity? _aggroTarget;
    float _aggroResetTimer;

    protected override void OnReady()
    {
        ApplyCreepStats();
        GameManager.Instance?.RegisterEntity(this);
    }

    void ApplyCreepStats()
    {
        switch (CreepType)
        {
            case CreepType.Melee:
                MaxHealth = GameConfig.MeleeCreepHp;
                AttackDamage = GameConfig.MeleeCreepDamage;
                Armor = GameConfig.MeleeCreepArmor;
                MoveSpeed = GameConfig.MeleeCreepSpeed;
                AttackRange = 2f;
                BountyGold = GameConfig.MeleeCreepBounty;
                BountyXp = GameConfig.MeleeCreepXp;
                break;
            case CreepType.Ranged:
                MaxHealth = GameConfig.RangedCreepHp;
                AttackDamage = GameConfig.RangedCreepDamage;
                Armor = GameConfig.RangedCreepArmor;
                MoveSpeed = GameConfig.RangedCreepSpeed;
                AttackRange = GameConfig.RangedCreepAttackRange;
                BountyGold = GameConfig.RangedCreepBounty;
                BountyXp = GameConfig.RangedCreepXp;
                AttackType = AttackType.Ranged;
                break;
            case CreepType.Siege:
                MaxHealth = 800f;
                AttackDamage = 40f;
                Armor = 0f;
                MoveSpeed = 5f;
                AttackRange = 15f;
                BountyGold = 70f;
                BountyXp = 88f;
                AttackType = AttackType.Ranged;
                break;
            case CreepType.Super:
                MaxHealth = GameConfig.MeleeCreepHp * GameConfig.SuperCreepHpMultiplier;
                AttackDamage = GameConfig.MeleeCreepDamage * 1.5f;
                Armor = 5f;
                MoveSpeed = GameConfig.MeleeCreepSpeed;
                AttackRange = 2f;
                BountyGold = GameConfig.MeleeCreepBounty * 1.5f;
                BountyXp = GameConfig.MeleeCreepXp * 1.5f;
                break;
        }
        CurrentHealth = MaxHealth;
    }

    public void SetWaypoints(Vector3[] waypoints)
    {
        _waypoints = waypoints;
        _currentWaypointIndex = 0;
    }

    protected override void OnPhysicsUpdate(double delta)
    {
        _attackTimer -= (float)delta;

        if (IsFeared)
        {
            Vector3 fearTarget = GlobalPosition + GetFearDirection(GlobalPosition) * 5f;
            NavigateTo(fearTarget);
            MoveAlongNavigation(MoveSpeed * 1.1f, delta);
            return;
        }

        if (_aggroTarget != null)
        {
            HandleCombat(delta);
            _aggroResetTimer -= (float)delta;
            if (_aggroResetTimer <= 0)
                _aggroTarget = null;
        }
        else
        {
            ScanForEnemies();
            MoveAlongLane(delta);
        }
    }

    void ScanForEnemies()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        var nearest = gm.GetNearestEnemy(GlobalPosition, Team, _aggroRange);
        if (nearest != null)
        {
            _aggroTarget = nearest;
            _aggroResetTimer = 5f;
        }
    }

    void HandleCombat(double delta)
    {
        if (_aggroTarget == null || !IsInstanceValid(_aggroTarget) || !_aggroTarget.IsAlive)
        {
            _aggroTarget = null;
            return;
        }

        float dist = DistanceTo(_aggroTarget);

        if (dist > _chaseRange)
        {
            _aggroTarget = null;
            return;
        }

        if (dist <= AttackRange)
        {
            if (_attackTimer <= 0)
            {
                _aggroTarget.TakeDamage(AttackDamage, DamageType.Physical, this);
                _attackTimer = 1.0f / Mathf.Max(0.1f, EffectiveAttackSpeed);
            }
        }
        else
        {
            NavigateTo(_aggroTarget.GlobalPosition);
            MoveAlongNavigation(MoveSpeed, delta);
        }
    }

    void MoveAlongLane(double delta)
    {
        if (_waypoints.Length == 0 || _currentWaypointIndex >= _waypoints.Length) return;

        Vector3 target = _waypoints[_currentWaypointIndex];
        float dist = GlobalPosition.DistanceTo(target);

        if (dist < 3f)
        {
            _currentWaypointIndex++;
            if (_currentWaypointIndex >= _waypoints.Length) return;
            target = _waypoints[_currentWaypointIndex];
        }

        NavigateTo(target);
        MoveAlongNavigation(MoveSpeed, delta);
    }

    protected override void OnDeath(CombatEntity? killer)
    {
        // Award bounty
        if (killer is Heroes.HeroController hero)
        {
            hero.NotifyEnemyKilled(this);
            if (hero.Definition?.HeroId == "magma_lord")
                hero.AddSouls(1);
            hero.AddGold(BountyGold);
            hero.AddXp(BountyXp);
        }

        GameManager.Instance?.UnregisterEntity(this);
        QueueFree();
    }
}
