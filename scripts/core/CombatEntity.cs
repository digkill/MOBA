using Godot;
using System.Collections.Generic;
using System.Text;
using AetherSurge.Vfx;

namespace AetherSurge.Core;

public partial class CombatEntity : CharacterBody3D
{
    [Export] public Team Team { get; set; } = Team.Neutral;
    [Export] public float MaxHealth { get; set; } = 100f;
    [Export] public float MaxMana { get; set; }
    [Export] public float AttackDamage { get; set; } = 10f;
    [Export] public float AttackRange { get; set; } = 2f;
    [Export] public float AttackSpeed { get; set; } = 1.0f;
    [Export] public float Armor { get; set; }
    [Export] public float MagicResistance { get; set; } = 0.25f;
    [Export] public float MoveSpeed { get; set; } = 6f;
    [Export] public AttackType AttackType { get; set; } = AttackType.Melee;

    public float CurrentHealth { get; set; }
    public float CurrentMana { get; set; }
    public bool IsAlive => CurrentHealth > 0;
    public float AttackCooldown { get; set; }

    protected CombatEntity? CurrentTarget;
    protected NavigationAgent3D? NavAgent;

    bool _physicsSlideConsumed;
    float _physicsDelta;
    Vector3 _navAvoidanceMoveFacing = Vector3.Zero;
    readonly Dictionary<string, SpeedModifier> _speedModifiers = new();
    readonly Dictionary<string, VisibleStatusEffectState> _visibleStatusEffects = new();
    readonly Dictionary<string, Node3D> _statusEffectVisuals = new();
    int _speedModifierVersion;
    static readonly Dictionary<string, PackedScene?> StatusEffectSceneCache = new();
    const string FrostStatusVisualPath = "res://assets/projectile/ice_projectile.glb";

    sealed class SpeedModifier
    {
        public float MoveMultiplier { get; init; } = 1f;
        public float AttackMultiplier { get; init; } = 1f;
        public int Version { get; init; }
    }

    sealed class VisibleStatusEffectState
    {
        public string Label { get; init; } = "";
        public Color Color { get; init; } = Colors.White;
        public bool IsDebuff { get; init; }
        public double ExpiresAt { get; init; }
    }

    public readonly struct VisibleStatusEffect
    {
        public string Id { get; }
        public string Label { get; }
        public Color Color { get; }
        public bool IsDebuff { get; }
        public float RemainingTime { get; }

        public VisibleStatusEffect(string id, string label, Color color, bool isDebuff, float remainingTime)
        {
            Id = id;
            Label = label;
            Color = color;
            IsDebuff = isDebuff;
            RemainingTime = remainingTime;
        }
    }

    public float EffectiveMoveSpeed => MoveSpeed * GetMoveSpeedMultiplier();
    public float EffectiveAttackSpeed => AttackSpeed * GetAttackSpeedMultiplier();

    [Signal] public delegate void HealthChangedEventHandler(float current, float max);
    [Signal] public delegate void ManaChangedEventHandler(float current, float max);
    [Signal] public delegate void DiedEventHandler(CombatEntity entity);
    [Signal] public delegate void DamageTakenEventHandler(float amount, DamageType type, CombatEntity? source);
    [Signal] public delegate void StatusEffectsChangedEventHandler();

    public override void _Ready()
    {
        CurrentHealth = MaxHealth;
        CurrentMana = MaxMana;
        NavAgent = GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");
        // PathDesiredDistance / TargetDesiredDistance are set by GameScene / CreepSpawner per unit
        ConfigureCharacterBodyForTerrain();
        OnReady();
        ConnectNavigationAvoidance();
    }

    /// <summary>
    /// Stairs and uneven mesh: snap down steps, tolerate slopes; safe margin reduces edge snagging on trimesh.
    /// </summary>
    protected virtual void ConfigureCharacterBodyForTerrain()
    {
        MotionMode = MotionModeEnum.Grounded;
        UpDirection = Vector3.Up;
        FloorSnapLength = 1.05f;
        FloorMaxAngle = Mathf.DegToRad(55f);
        FloorBlockOnWall = false;
        FloorConstantSpeed = true;
        SafeMargin = 0.08f;
        MaxSlides = 10;
    }

    protected virtual void OnReady() { }

    void ConnectNavigationAvoidance()
    {
        if (NavAgent == null || !NavAgent.AvoidanceEnabled)
            return;
        NavAgent.VelocityComputed += OnNavigationVelocityComputed;
    }

    void OnNavigationVelocityComputed(Vector3 safeVelocity)
    {
        float dt = _physicsDelta;
        Vector3 v = Velocity;
        v += GetGravity() * dt;

        // RVO can return ~0 near walls/crowds — blend in desired direction so units don't freeze
        Vector3 horiz = new Vector3(safeVelocity.X, 0f, safeVelocity.Z);
        if (_navAvoidanceMoveFacing.LengthSquared() > 1e-6f && horiz.LengthSquared() < 0.36f)
        {
            Vector3 desiredHoriz = new Vector3(
                _navAvoidanceMoveFacing.X * EffectiveMoveSpeed,
                0f,
                _navAvoidanceMoveFacing.Z * EffectiveMoveSpeed);
            horiz = horiz.Lerp(desiredHoriz, 0.72f);
        }

        v.X = horiz.X;
        v.Z = horiz.Z;
        if (IsOnFloor() && v.Y < 0f)
            v.Y = 0f;
        Velocity = v;
        MoveAndSlide();

        if (_navAvoidanceMoveFacing.LengthSquared() > 1e-6f && IsInsideTree())
            LookAt(GlobalPosition + _navAvoidanceMoveFacing, Vector3.Up);

        if (NavAgent != null && NavAgent.IsNavigationFinished())
        {
            v = Velocity;
            v.X = 0f;
            v.Z = 0f;
            Velocity = v;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;

        AttackCooldown -= (float)delta;
        _physicsDelta = (float)delta;

        _physicsSlideConsumed = false;
        OnPhysicsUpdate(delta);
        if (!_physicsSlideConsumed)
            IdlePhysicsStep(delta);
    }

    /// <summary>Gravity + slide when <see cref="MoveAlongNavigation"/> was not used this frame (idle, attacking, etc.).</summary>
    void IdlePhysicsStep(double delta)
    {
        float dt = (float)delta;

        if (NavAgent != null && NavAgent.AvoidanceEnabled)
        {
            Vector3 v = Velocity;
            v += GetGravity() * dt;
            if (IsOnFloor() && v.Y < 0f)
                v.Y = 0f;
            NavAgent.SetVelocity(new Vector3(0f, v.Y, 0f));
            _navAvoidanceMoveFacing = Vector3.Zero;
            _physicsSlideConsumed = true;
            return;
        }

        Vector3 v2 = Velocity;
        v2 += GetGravity() * dt;
        if (IsOnFloor() && v2.Y < 0f)
            v2.Y = 0f;
        Velocity = v2;
        MoveAndSlide();
    }

    protected virtual void OnPhysicsUpdate(double delta) { }

    public virtual void TakeDamage(float rawDamage, DamageType damageType, CombatEntity? source = null)
    {
        if (!IsAlive) return;

        float finalDamage = DamageSystem.CalculateDamage(rawDamage, damageType, this);
        CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);

        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        if (source != null)
            EmitSignal(SignalName.DamageTaken, finalDamage, (int)damageType, source);

        if (CurrentHealth <= 0)
            Die(source);
    }

    public virtual void Heal(float amount)
    {
        if (!IsAlive) return;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }

    public virtual void RestoreMana(float amount)
    {
        CurrentMana = Mathf.Min(MaxMana, CurrentMana + amount);
        EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
    }

    public virtual void SpendMana(float amount)
    {
        CurrentMana = Mathf.Max(0, CurrentMana - amount);
        EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
    }

    public void ApplyTimedSpeedDebuff(string sourceKey, float moveSlowPercent, float attackSlowPercent, float duration)
    {
        float moveMultiplier = 1f - Mathf.Clamp(moveSlowPercent, 0f, 0.95f);
        float attackMultiplier = 1f - Mathf.Clamp(attackSlowPercent, 0f, 0.95f);
        ApplyTimedSpeedModifier(sourceKey, moveMultiplier, attackMultiplier, duration);
    }

    public void ApplyTimedSpeedModifier(string sourceKey, float moveMultiplier, float attackMultiplier, float duration)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || duration <= 0f)
            return;

        int version = ++_speedModifierVersion;
        _speedModifiers[sourceKey] = new SpeedModifier
        {
            MoveMultiplier = Mathf.Clamp(moveMultiplier, 0.05f, 10f),
            AttackMultiplier = Mathf.Clamp(attackMultiplier, 0.05f, 10f),
            Version = version
        };

        bool isDebuff = moveMultiplier < 0.999f || attackMultiplier < 0.999f;
        if (isDebuff)
        {
            SetVisibleStatusEffect(
                sourceKey,
                ResolveStatusEffectLabel(sourceKey),
                ResolveStatusEffectColor(sourceKey),
                true,
                duration);
        }

        var tree = GetTree();
        if (tree == null)
            return;

        tree.CreateTimer(duration).Timeout += () =>
        {
            if (!_speedModifiers.TryGetValue(sourceKey, out var modifier))
                return;

            if (modifier.Version == version)
            {
                _speedModifiers.Remove(sourceKey);
                ClearVisibleStatusEffect(sourceKey);
            }
        };
    }

    public VisibleStatusEffect[] GetVisibleStatusEffects(bool debuffsOnly = false)
    {
        if (_visibleStatusEffects.Count == 0)
            return System.Array.Empty<VisibleStatusEffect>();

        double now = Time.GetTicksMsec() / 1000.0;
        var effects = new List<VisibleStatusEffect>(_visibleStatusEffects.Count);
        foreach (var pair in _visibleStatusEffects)
        {
            var state = pair.Value;
            if (debuffsOnly && !state.IsDebuff)
                continue;

            float remaining = Mathf.Max(0f, (float)(state.ExpiresAt - now));
            effects.Add(new VisibleStatusEffect(pair.Key, state.Label, state.Color, state.IsDebuff, remaining));
        }

        effects.Sort((a, b) => b.RemainingTime.CompareTo(a.RemainingTime));
        return effects.ToArray();
    }

    public void ApplyTimedVisibleStatusEffect(string id, string label, Color color, bool isDebuff, float duration)
    {
        if (duration <= 0f)
            return;

        SetVisibleStatusEffect(id, label, color, isDebuff, duration);
        var tree = GetTree();
        if (tree == null)
            return;

        tree.CreateTimer(duration).Timeout += () => ClearVisibleStatusEffect(id);
    }

    public void SetPersistentVisibleStatusEffect(string id, string label, Color color, bool isDebuff)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        _visibleStatusEffects[id] = new VisibleStatusEffectState
        {
            Label = label,
            Color = color,
            IsDebuff = isDebuff,
            ExpiresAt = double.PositiveInfinity
        };
        EnsureStatusEffectVisual(id);
        EmitSignal(SignalName.StatusEffectsChanged);
    }

    public void RemoveVisibleStatusEffect(string id)
    {
        ClearVisibleStatusEffect(id);
    }

    public bool HasMana(float amount) => CurrentMana >= amount;

    protected virtual void Die(CombatEntity? killer = null)
    {
        if (_visibleStatusEffects.Count > 0)
        {
            _visibleStatusEffects.Clear();
            EmitSignal(SignalName.StatusEffectsChanged);
        }

        foreach (var visual in _statusEffectVisuals.Values)
        {
            if (IsInstanceValid(visual))
                visual.QueueFree();
        }
        _statusEffectVisuals.Clear();

        EmitSignal(SignalName.Died, this);
        OnDeath(killer);
    }

    protected virtual void OnDeath(CombatEntity? killer) { }

    public void SetTarget(CombatEntity? target) => CurrentTarget = target;

    public bool IsEnemy(CombatEntity other)
    {
        if (Team == Team.Neutral || other.Team == Team.Neutral) return true;
        return Team != other.Team;
    }

    public float DistanceTo(CombatEntity other) =>
        GlobalPosition.DistanceTo(other.GlobalPosition);

    public bool IsInAttackRange(CombatEntity other) =>
        DistanceTo(other) <= AttackRange;

    protected void NavigateTo(Vector3 target)
    {
        if (NavAgent == null) return;

        // New order: drop horizontal momentum so stuck physics / old path don't fight the new target.
        float vy = Velocity.Y;
        Velocity = new Vector3(0f, vy, 0f);

        var map = NavAgent.GetNavigationMap();
        const float minPlanarDist = 0.45f;
        const float minPlanarDistSq = minPlanarDist * minPlanarDist;

        // Snap to navmesh; if the closest point is still under our feet (common when stuck / off-mesh),
        // nudge outward so the agent doesn't report "finished" immediately with no movement.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (map.IsValid)
                target = NavigationServer3D.MapGetClosestPoint(map, target);

            Vector3 planar = target - GlobalPosition;
            planar.Y = 0f;
            if (planar.LengthSquared() >= minPlanarDistSq)
                break;

            if (planar.LengthSquared() < 1e-8f)
                return;

            target = GlobalPosition + planar.Normalized() * minPlanarDist;
        }

        NavAgent.TargetPosition = target;
    }

    protected Vector3 GetNavigationDirection()
    {
        if (NavAgent == null || NavAgent.IsNavigationFinished())
            return Vector3.Zero;

        Vector3 nextPos = NavAgent.GetNextPathPosition();
        // Nav mesh is a flat XZ plane at Y=0 while terrain has height — full 3D normalize kills horizontal
        // movement on stairs/ramps (character "pushes" into step faces). Move only on the ground plane.
        Vector3 delta = nextPos - GlobalPosition;
        delta.Y = 0f;

        const float minSegSq = 0.01f; // 0.1 m
        if (delta.LengthSquared() >= minSegSq)
            return delta.Normalized();

        // Next waypoint is underfoot on XZ — without a fallback the unit stalls forever while path isn't finished.
        // Only blend toward the final target when still far; near the goal we let the agent finish (no corner-cutting).
        Vector3 toGoal = NavAgent.TargetPosition - GlobalPosition;
        toGoal.Y = 0f;
        const float goalBlendSq = 2.25f; // 1.5 m
        if (toGoal.LengthSquared() > goalBlendSq)
            return toGoal.Normalized();

        return Vector3.Zero;
    }

    protected void MoveAlongNavigation(float speed, double delta)
    {
        _physicsSlideConsumed = true;

        Vector3 direction = GetNavigationDirection();
        float dt = (float)delta;
        float adjustedSpeed = speed * GetMoveSpeedMultiplier();

        if (NavAgent != null && NavAgent.AvoidanceEnabled)
        {
            Vector3 v = Velocity;
            v += GetGravity() * dt;
            if (IsOnFloor() && v.Y < 0f)
                v.Y = 0f;

            Vector3 desired;
            if (direction == Vector3.Zero)
            {
                desired = new Vector3(0f, v.Y, 0f);
                _navAvoidanceMoveFacing = Vector3.Zero;
            }
            else
            {
                desired = new Vector3(direction.X * adjustedSpeed, v.Y, direction.Z * adjustedSpeed);
                _navAvoidanceMoveFacing = direction;
            }

            NavAgent.SetVelocity(desired);
            return;
        }

        Vector3 v2 = Velocity;
        v2 += GetGravity() * dt;

        if (direction == Vector3.Zero)
        {
            v2.X = 0f;
            v2.Z = 0f;
        }
        else
        {
            v2.X = direction.X * adjustedSpeed;
            v2.Z = direction.Z * adjustedSpeed;
        }

        if (IsOnFloor() && v2.Y < 0f)
            v2.Y = 0f;

        Velocity = v2;
        MoveAndSlide();

        if (direction != Vector3.Zero && IsInsideTree())
            LookAt(GlobalPosition + direction, Vector3.Up);

        if (NavAgent != null && NavAgent.IsNavigationFinished())
        {
            v2 = Velocity;
            v2.X = 0f;
            v2.Z = 0f;
            Velocity = v2;
        }
    }

    protected void StopMovementImmediately()
    {
        if (NavAgent != null && NavAgent.AvoidanceEnabled)
            NavAgent.SetVelocity(Vector3.Zero);

        if (IsOnFloor())
            Velocity = Vector3.Zero;
        else
            Velocity = new Vector3(0f, Velocity.Y, 0f);
    }

    float GetMoveSpeedMultiplier()
    {
        float multiplier = 1f;
        foreach (var modifier in _speedModifiers.Values)
            multiplier *= modifier.MoveMultiplier;
        return Mathf.Max(0.05f, multiplier);
    }

    float GetAttackSpeedMultiplier()
    {
        float multiplier = 1f;
        foreach (var modifier in _speedModifiers.Values)
            multiplier *= modifier.AttackMultiplier;
        return Mathf.Max(0.05f, multiplier);
    }

    protected void SetVisibleStatusEffect(string id, string label, Color color, bool isDebuff, float duration)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        _visibleStatusEffects[id] = new VisibleStatusEffectState
        {
            Label = label,
            Color = color,
            IsDebuff = isDebuff,
            ExpiresAt = (Time.GetTicksMsec() / 1000.0) + duration
        };
        EnsureStatusEffectVisual(id);
        EmitSignal(SignalName.StatusEffectsChanged);
    }

    protected void ClearVisibleStatusEffect(string id)
    {
        bool changed = _visibleStatusEffects.Remove(id);
        if (_statusEffectVisuals.Remove(id, out var visual) && IsInstanceValid(visual))
        {
            visual.QueueFree();
            changed = true;
        }

        if (changed)
            EmitSignal(SignalName.StatusEffectsChanged);
    }

    static string ResolveStatusEffectLabel(string sourceKey)
    {
        string key = sourceKey.ToLowerInvariant();
        if (key.Contains("frost"))
            return "FROST";
        if (key.Contains("gust"))
            return "GUST";
        if (key.Contains("slow"))
            return "SLOW";

        var compact = new StringBuilder(sourceKey.Length);
        foreach (char ch in sourceKey)
        {
            if (char.IsLetterOrDigit(ch))
                compact.Append(char.ToUpperInvariant(ch));
        }

        return compact.Length > 10
            ? compact.ToString(0, 10)
            : compact.ToString();
    }

    static Color ResolveStatusEffectColor(string sourceKey)
    {
        string key = sourceKey.ToLowerInvariant();
        if (key.Contains("frost"))
            return new Color(0.48f, 0.80f, 1f, 1f);
        if (key.Contains("gust"))
            return new Color(0.72f, 0.90f, 1f, 1f);
        if (key.Contains("silence"))
            return new Color(0.82f, 0.52f, 1f, 1f);
        return new Color(0.92f, 0.62f, 0.30f, 1f);
    }

    void EnsureStatusEffectVisual(string id)
    {
        if (_statusEffectVisuals.ContainsKey(id))
            return;

        string key = id.ToLowerInvariant();
        if (!key.Contains("frost"))
            return;

        var scene = LoadStatusEffectScene(FrostStatusVisualPath);
        if (scene == null)
            return;

        var effect = new FrostDebuffEffect3D
        {
            Name = $"StatusFx_{id}",
            VisualScene = scene,
            OrbitRadius = GetApproximateBodyRadius() * 3.75f,
            Height = GetApproximateBodyHeight() * 0.42f,
            VisualScale = Mathf.Clamp(GetApproximateBodyRadius() * 0.42f, 0.33f, 0.66f),
            ShardCount = 5,
            RotationSpeedDegrees = 110f,
            BobAmplitude = 0.18f
        };

        AddChild(effect);
        _statusEffectVisuals[id] = effect;
    }

    static PackedScene? LoadStatusEffectScene(string path)
    {
        if (!StatusEffectSceneCache.TryGetValue(path, out var scene))
        {
            scene = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
            StatusEffectSceneCache[path] = scene;
        }

        return scene;
    }

    float GetApproximateBodyRadius()
    {
        foreach (Node child in GetChildren())
        {
            if (child is not CollisionShape3D collision || collision.Shape == null)
                continue;

            return collision.Shape switch
            {
                CapsuleShape3D capsule => capsule.Radius,
                CylinderShape3D cylinder => cylinder.Radius,
                SphereShape3D sphere => sphere.Radius,
                BoxShape3D box => Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
                _ => 0.9f
            };
        }

        return 0.9f;
    }

    float GetApproximateBodyHeight()
    {
        foreach (Node child in GetChildren())
        {
            if (child is not CollisionShape3D collision || collision.Shape == null)
                continue;

            return collision.Shape switch
            {
                CapsuleShape3D capsule => capsule.Height + capsule.Radius * 2f,
                CylinderShape3D cylinder => cylinder.Height,
                SphereShape3D sphere => sphere.Radius * 2f,
                BoxShape3D box => box.Size.Y,
                _ => 2.0f
            };
        }

        return 2.0f;
    }
}
