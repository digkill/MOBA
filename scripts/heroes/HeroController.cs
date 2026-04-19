using Godot;
using System;
using System.Collections.Generic;
using AetherSurge.Core;

namespace AetherSurge.Heroes;

public partial class HeroController : CombatEntity
{
    [Export] public HeroData? Data { get; set; }
    [Export] public bool IsPlayerControlled { get; set; }

    public HeroDefinition? Definition { get; set; }
    public int Level { get; private set; } = 1;
    public float CurrentXp { get; private set; }
    public float Gold { get; private set; }
    public int AbilityPoints { get; private set; } = 1;
    public int SoulCount { get; private set; }
    public float HpRegen { get; private set; }
    public float ManaRegen { get; private set; }

    public float Strength { get; private set; }
    public float Agility { get; private set; }
    public float Intelligence { get; private set; }

    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public float BonusStrength { get; private set; }
    public float BonusAgility { get; private set; }
    public float BonusIntelligence { get; private set; }

    readonly List<AbilityBase> _abilities = new();
    readonly Dictionary<ItemSlot, InventoryItem?> _inventory = new();
    readonly Dictionary<ItemSlot, float> _itemCooldowns = new();
    readonly Dictionary<string, int> _silenceSources = new();
    float _respawnTimer;
    bool _isRespawning;

    // Animation & Sound
    HeroAnimationController? _animController;
    HeroSoundController? _soundController;
    Node3D? _modelRoot;
    bool _wasMoving;
    bool _attackMoveActive;
    Vector3 _attackMoveDestination;
    bool _hasMoveCommand;
    Vector3 _moveDestination;

    const float AttackMoveAcquireRange = 12f;
    const float AttackMoveLeashRange = 26f;
    const float MoveStuckTime = 0.5f;
    const float MoveStuckSpeedSq = 0.08f; // ~0.28 m/s horizontal
    const float DirectMoveStopDistance = 0.55f;
    const float ModelVisualScaleMultiplier = 1.25f;
    const float JumpVelocityPower = 8.6f;
    const float JumpFastFallAcceleration = 34f;
    const float JumpCooldown = 0.4f;
    const float MagmaBurrowJumpDistanceMoving = 3.25f;
    const float MagmaBurrowJumpDistanceStanding = 1.6f;
    const float MagmaBurrowJumpDuration = 0.36f;
    const string MagmaFloorVfxPath = "res://assets/units/heroes/Magma Lord/Magma Lava floor VFX - Animated.gltf";
    const string ButcherHookPath = "res://assets/units/heroes/Butcher of the Damned/meat_hook.glb";
    const string ButcherChainPath = "res://assets/units/heroes/Butcher of the Damned/tv_titans_chain.glb";

    float _moveStuckTimer;
    float _activeMoveSpeedBurst;
    float _activeMoveSpeedBurstRemaining;
    float _jumpCooldownRemaining;
    bool _jumpVisualActive;
    bool _wasGrounded = true;
    int _silenceVersion;
    bool _magmaBurrowJumpActive;
    static PackedScene? _magmaFloorVfxScene;

    static readonly Dictionary<string, PackedScene?> ProjectileSceneCache = new();
    static readonly Dictionary<string, PackedScene?> AccessorySceneCache = new();

    public bool IsSilenced => _silenceSources.Count > 0;

    public event Action<CombatEntity>? BasicAttackLanded;
    public event Action<CombatEntity>? EnemyKilled;

    [Signal] public delegate void LevelUpEventHandler(int newLevel);
    [Signal] public delegate void GoldChangedEventHandler(float gold);
    [Signal] public delegate void XpChangedEventHandler(float current, float required);
    [Signal] public delegate void RespawnTimerEventHandler(float remaining);
    [Signal] public delegate void InventoryChangedEventHandler();

    protected override void OnReady()
    {
        if (Data == null)
            Data = new HeroData();

        Gold = GameConfig.StartingGold;
        InitializeInventory();

        var abilitiesNode = GetNodeOrNull("Abilities");
        if (abilitiesNode != null)
        {
            foreach (var child in abilitiesNode.GetChildren())
            {
                if (child is AbilityBase ability)
                    _abilities.Add(ability);
            }
        }

        RecalculateStats();
        CurrentHealth = MaxHealth;
        CurrentMana = MaxMana;

        SetupModelAndAnimations();
        SetupSounds();

        GameManager.Instance?.RegisterEntity(this);
    }

    public void SetToMaxLevel()
    {
        if (Level >= GameConfig.MaxHeroLevel)
            return;

        AddXp(GameConfig.GetXpForLevel(GameConfig.MaxHeroLevel));
    }

    void SetupModelAndAnimations()
    {
        if (Definition == null || string.IsNullOrEmpty(Definition.ModelPath)) return;
        if (!ResourceLoader.Exists(Definition.ModelPath)) return;

        var scene = GD.Load<PackedScene>(Definition.ModelPath);
        if (scene == null) return;

        _modelRoot = scene.Instantiate<Node3D>();
        _modelRoot.Name = "HeroModel";
        _modelRoot.Scale = Vector3.One * (Definition.ModelScale * ModelVisualScaleMultiplier);
        _modelRoot.Position = Definition.ModelOffset;
        _modelRoot.RotationDegrees = Definition.ModelRotationDegrees;
        AddChild(_modelRoot);
        AttachHeroWeaponOverrides(_modelRoot);

        var healthBar = GetNodeOrNull<AetherSurge.UI.HealthBar3D>("HealthBar");
        if (healthBar != null)
        {
            var offset = healthBar.Offset;
            offset.Y *= ModelVisualScaleMultiplier;
            healthBar.Offset = offset;
            healthBar.Position = offset;
        }

        var animPlayer = FindAnimationPlayer(_modelRoot);
        if (animPlayer != null)
        {
            _animController = new HeroAnimationController();
            _animController.Name = "AnimController";
            AddChild(_animController);
            _animController.Setup(animPlayer, Definition);
        }
    }

    void SetupSounds()
    {
        if (Definition == null) return;

        _soundController = new HeroSoundController();
        _soundController.Name = "SoundController";
        AddChild(_soundController);
        _soundController.Setup(Definition, this);
    }

    static AnimationPlayer? FindAnimationPlayer(Node root)
    {
        if (root is AnimationPlayer ap) return ap;
        foreach (var child in root.GetChildren())
        {
            var found = FindAnimationPlayer(child);
            if (found != null) return found;
        }
        return null;
    }

    void AttachHeroWeaponOverrides(Node3D modelRoot)
    {
        if (Definition?.HeroId != "butcher")
            return;

        Skeleton3D? skeleton = FindSkeleton(modelRoot);
        if (skeleton == null)
            return;

        var attachment = new BoneAttachment3D
        {
            Name = "ButcherLeftHandHook",
            BoneName = "LeftHand",
            Position = new Vector3(-0.02f, 0.18f, 0.07f),
            RotationDegrees = new Vector3(16f, -34f, 98f),
            Scale = Vector3.One * 0.22f
        };
        skeleton.AddChild(attachment);
        AddButcherHookAccessory(attachment);
        AddButcherChainAccessory(attachment);
    }

    static Skeleton3D? FindSkeleton(Node root)
    {
        if (root is Skeleton3D skeleton)
            return skeleton;

        foreach (Node child in root.GetChildren())
        {
            Skeleton3D? found = FindSkeleton(child);
            if (found != null)
                return found;
        }

        return null;
    }

    static void AddButcherHookAccessory(Node3D attachment)
    {
        var hookScene = LoadAccessoryScene(ButcherHookPath);
        if (hookScene == null)
            return;

        var hookRoot = new Node3D
        {
            Name = "HookWeapon",
            Position = new Vector3(0.08f, 0.10f, 0.02f),
            RotationDegrees = new Vector3(8f, 76f, 96f),
            Scale = Vector3.One * 0.28f
        };
        hookRoot.AddChild(hookScene.Instantiate<Node3D>());
        attachment.AddChild(hookRoot);
    }

    static void AddButcherChainAccessory(Node3D attachment)
    {
        var chainScene = LoadAccessoryScene(ButcherChainPath);
        if (chainScene == null)
            return;

        var chainRoot = new Node3D
        {
            Name = "HookChain",
            Position = new Vector3(0.20f, 0.03f, 0.01f),
            RotationDegrees = new Vector3(0f, 86f, 88f),
            Scale = Vector3.One * 0.16f
        };
        chainRoot.AddChild(chainScene.Instantiate<Node3D>());
        attachment.AddChild(chainRoot);
    }

    static PackedScene? LoadAccessoryScene(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        if (!AccessorySceneCache.TryGetValue(path, out PackedScene? scene))
        {
            scene = GD.Load<PackedScene>(path);
            AccessorySceneCache[path] = scene;
        }

        return scene;
    }

    public override void _Process(double delta)
    {
        UpdateItemRuntime((float)delta);

        if (_isRespawning)
        {
            _respawnTimer = Mathf.Max(0f, _respawnTimer - (float)delta);
            EmitSignal(SignalName.RespawnTimer, _respawnTimer);
            if (_respawnTimer <= 0f)
                Respawn();
            return;
        }

        bool grounded = IsOnFloor();
        if (_jumpVisualActive && !_wasGrounded && grounded)
        {
            _jumpVisualActive = false;
            SpawnJumpDust(true);
            SpawnLandingShockwave();
            if (_animController?.CanPlay(HeroAnimState.Landing) == true)
                _animController.Play(HeroAnimState.Landing, true);
        }

        _wasGrounded = grounded;
    }

    public bool TryJump()
    {
        if (_isRespawning || !IsAlive)
            return false;
        if (_jumpCooldownRemaining > 0f)
            return false;
        if (!IsOnFloor())
            return false;
        if (_magmaBurrowJumpActive)
            return false;

        if (Definition?.HeroId == "magma_lord")
            return TryMagmaBurrowJump();

        Vector3 v = Velocity;
        v.Y = JumpVelocityPower;
        Velocity = v;
        _jumpCooldownRemaining = JumpCooldown;
        _jumpVisualActive = true;

        if (_animController?.CanPlay(HeroAnimState.Jump) == true)
            _animController.Play(HeroAnimState.Jump, true);
        SpawnJumpDust(false);
        return true;
    }

    public void AddSouls(int amount)
    {
        if (amount <= 0)
            return;

        int maxSouls = Definition?.HeroId == "magma_lord" ? 20 : 0;
        if (maxSouls <= 0)
            return;

        SoulCount = Mathf.Clamp(SoulCount + amount, 0, maxSouls);
        SetPersistentVisibleStatusEffect(
            "magma_lord_necromastery",
            $"SOULS {SoulCount}",
            new Color(1f, 0.58f, 0.22f, 1f),
            false);
    }

    public void LoseSoulsOnDeath()
    {
        if (SoulCount <= 0)
            return;

        SoulCount /= 2;
        if (SoulCount > 0)
        {
            SetPersistentVisibleStatusEffect(
                "magma_lord_necromastery",
                $"SOULS {SoulCount}",
                new Color(1f, 0.58f, 0.22f, 1f),
                false);
        }
        else
        {
            RemoveVisibleStatusEffect("magma_lord_necromastery");
        }
    }

    bool TryMagmaBurrowJump()
    {
        Vector3 direction = ResolveMagmaBurrowDirection();
        Vector3 destination = ResolveMagmaBurrowDestination(direction);

        _jumpCooldownRemaining = JumpCooldown;
        _magmaBurrowJumpActive = true;
        _jumpVisualActive = false;
        _attackMoveActive = false;
        _hasMoveCommand = false;
        CurrentTarget = null;
        Velocity = Vector3.Zero;
        if (NavAgent != null)
            NavAgent.TargetPosition = GlobalPosition;

        SpawnMagmaBurrowEffect(GlobalPosition, 0.028f, 0.42f);
        SetModelVisibility(false);

        GetTree().CreateTimer(MagmaBurrowJumpDuration).Timeout += () =>
        {
            if (!IsInstanceValid(this))
                return;
            if (!IsAlive || _isRespawning)
                return;

            GlobalPosition = destination;
            Velocity = Vector3.Zero;
            _magmaBurrowJumpActive = false;
            _wasGrounded = true;
            SetModelVisibility(true);
            SpawnMagmaBurrowEffect(GlobalPosition, 0.028f, 0.56f);
            SpawnLandingShockwave();
        };

        return true;
    }

    public void AddXp(float amount)
    {
        CurrentXp += amount;
        float required = GameConfig.GetXpForLevel(Level + 1);

        while (CurrentXp >= required && Level < GameConfig.MaxHeroLevel)
        {
            CurrentXp -= required;
            Level++;
            AbilityPoints++;
            RecalculateStats();
            CurrentHealth = MaxHealth;
            CurrentMana = MaxMana;
            EmitSignal(SignalName.LevelUp, Level);
            required = GameConfig.GetXpForLevel(Level + 1);
        }

        EmitSignal(SignalName.XpChanged, CurrentXp, required);
    }

    public void RecalculateStats()
    {
        if (Data == null) return;

        var bonuses = CalculateInventoryBonuses();

        Strength = Data.GetStrength(Level) + bonuses.Strength + BonusStrength;
        Agility = Data.GetAgility(Level) + bonuses.Agility + BonusAgility;
        Intelligence = Data.GetIntelligence(Level) + bonuses.Intelligence + BonusIntelligence;

        MaxHealth = Data.BaseHealth + Strength * Data.HealthPerStrength;
        MaxMana = Data.BaseMana + Intelligence * Data.ManaPerIntelligence;
        Armor = Data.BaseArmor + Agility * Data.ArmorPerAgility + bonuses.Armor;

        float primaryStat = Data.PrimaryAttribute switch
        {
            HeroAttribute.Strength => Strength,
            HeroAttribute.Agility => Agility,
            HeroAttribute.Intelligence => Intelligence,
            _ => 0f
        };

        AttackDamage = Data.BaseAttackDamage + primaryStat + bonuses.Damage;
        MoveSpeed = Data.BaseMoveSpeed + bonuses.MoveSpeed;
        AttackRange = Data.AttackRange;
        AttackSpeed = Data.BaseAttackSpeed;
        AttackType = Data.AttackType;
        HpRegen = Data.BaseHpRegen + Strength * Data.HpRegenPerStrength;
        ManaRegen = Data.BaseManaRegen + Intelligence * Data.ManaRegenPerIntelligence;
    }

    public void AddPermanentStrength(float amount)
    {
        if (amount <= 0f)
            return;

        float previousMaxHealth = MaxHealth;
        BonusStrength += amount;
        RecalculateStats();
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + Mathf.Max(0f, MaxHealth - previousMaxHealth));
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }

    public void AddPermanentAgility(float amount)
    {
        if (amount <= 0f)
            return;

        BonusAgility += amount;
        RecalculateStats();
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
    }

    public void AddPermanentIntelligence(float amount)
    {
        if (amount <= 0f)
            return;

        float previousMaxMana = MaxMana;
        BonusIntelligence += amount;
        RecalculateStats();
        CurrentMana = Mathf.Min(MaxMana, CurrentMana + Mathf.Max(0f, MaxMana - previousMaxMana));
        EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
    }

    public void NotifyEnemyKilled(CombatEntity victim)
    {
        EnemyKilled?.Invoke(victim);
    }

    protected override void OnPhysicsUpdate(double delta)
    {
        float dt = (float)delta;
        GamePhase phase = GameManager.Instance?.CurrentPhase ?? GamePhase.Playing;

        if (_jumpCooldownRemaining > 0f)
            _jumpCooldownRemaining = Mathf.Max(0f, _jumpCooldownRemaining - dt);

        if (_magmaBurrowJumpActive)
        {
            StopMovementImmediately();
            Regenerate(dt);
            PassiveGold(dt);
            UpdateAnimationState();
            return;
        }

        if (phase != GamePhase.Playing)
        {
            CurrentTarget = null;
            _attackMoveActive = false;
            _hasMoveCommand = false;
            if (NavAgent != null)
                NavAgent.TargetPosition = GlobalPosition;
            StopMovementImmediately();
            UpdateAnimationState();
            return;
        }

        if (IsFeared)
        {
            CurrentTarget = null;
            _attackMoveActive = false;
            _hasMoveCommand = false;
            MoveDirectlyToward(GlobalPosition + GetFearDirection(GlobalPosition) * 5f, delta);
            Regenerate(dt);
            PassiveGold(dt);
            UpdateAnimationState();
            return;
        }

        if (!IsOnFloor() && Velocity.Y <= 0f)
        {
            Vector3 fallVelocity = Velocity;
            fallVelocity.Y -= JumpFastFallAcceleration * dt;
            Velocity = fallVelocity;
        }

        Regenerate(dt);
        PassiveGold(dt);

        if (IsPlayerControlled)
            HandlePlayerMovement(delta);
        else
            HandleAIBehavior(delta);

        UpdateAnimationState();
    }

    void UpdateAnimationState()
    {
        Vector3 horizontalVelocity = Velocity;
        horizontalVelocity.Y = 0f;
        bool moving = IsOnFloor() && horizontalVelocity.LengthSquared() > 0.04f;

        if (_wasMoving != moving)
        {
            _wasMoving = moving;
            _soundController?.SetMoving(moving);
        }

        if (_animController == null || !IsOnFloor())
            return;

        if (_animController.CurrentState is HeroAnimState.Death
            or HeroAnimState.Spawn
            or HeroAnimState.Recall
            or HeroAnimState.Stun
            or HeroAnimState.Taunt
            or HeroAnimState.Jump
            or HeroAnimState.Landing)
        {
            return;
        }

        if (_animController.IsOneShot())
            return;

        _animController.Play(moving ? HeroAnimState.Run : HeroAnimState.Idle);
    }

    void Regenerate(float delta)
    {
        if (delta <= 0f)
            return;

        float previousHealth = CurrentHealth;
        float previousMana = CurrentMana;

        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + HpRegen * delta);
        CurrentMana = Mathf.Min(MaxMana, CurrentMana + ManaRegen * delta);

        if (!Mathf.IsEqualApprox(previousHealth, CurrentHealth))
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        if (!Mathf.IsEqualApprox(previousMana, CurrentMana))
            EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
    }

    void PassiveGold(float delta)
    {
        if (delta <= 0f)
            return;

        AddGold(GameConfig.PassiveGoldPerSecond * delta);
    }

    public void AddGold(float amount)
    {
        if (amount <= 0f)
            return;

        Gold += amount;
        EmitSignal(SignalName.GoldChanged, Gold);
    }

    public bool SpendGold(float amount)
    {
        if (amount <= 0f)
            return true;
        if (Gold + 0.001f < amount)
            return false;

        Gold = Mathf.Max(0f, Gold - amount);
        EmitSignal(SignalName.GoldChanged, Gold);
        return true;
    }

    void HandlePlayerMovement(double delta)
    {
        float fdt = (float)delta;
        if (!_hasMoveCommand && CurrentTarget == null)
            UpdateMoveStuckRecovery(fdt);

        if (CurrentTarget != null && IsInstanceValid(CurrentTarget) && CurrentTarget.IsAlive)
        {
            if (_attackMoveActive &&
                GlobalPosition.DistanceTo(CurrentTarget.GlobalPosition) > AttackMoveLeashRange)
            {
                CurrentTarget = null;
                ResumeAttackMove();
            }
            else
            {
                HandleCombat(delta);
                return;
            }
        }

        if (_attackMoveActive)
            AcquireAttackMoveTarget();

        if (CurrentTarget != null && IsInstanceValid(CurrentTarget) && CurrentTarget.IsAlive)
        {
            HandleCombat(delta);
            return;
        }

        if (_hasMoveCommand)
        {
            MoveDirectlyToDestination(delta);
            return;
        }

        if (NavAgent != null)
            NavAgent.TargetPosition = GlobalPosition;
        StopMovementImmediately();
    }

    void UpdateMoveStuckRecovery(float dt)
    {
        if (NavAgent == null || NavAgent.IsNavigationFinished())
        {
            _moveStuckTimer = 0f;
            return;
        }

        Vector3 h = Velocity;
        h.Y = 0f;
        if (h.LengthSquared() < MoveStuckSpeedSq)
            _moveStuckTimer += dt;
        else
            _moveStuckTimer = 0f;

        if (_moveStuckTimer < MoveStuckTime)
            return;

        _moveStuckTimer = 0f;
        NudgeOutOfStuckGeometry();
    }

    /// <summary>
    /// Trimesh edges and nav/agent mismatch can leave the body with ~0 horizontal velocity while the path stays active.
    /// Small upward nudge + target refresh breaks the deadlock without a full teleport.
    /// </summary>
    void NudgeOutOfStuckGeometry()
    {
        GlobalPosition += Vector3.Up * 0.42f;
        float vy = Velocity.Y;
        Velocity = new Vector3(0f, vy, 0f);

        if (NavAgent == null) return;
        Vector3 t = NavAgent.TargetPosition;
        NavAgent.TargetPosition = GlobalPosition;
        NavAgent.TargetPosition = t;
    }

    void HandleCombat(double delta)
    {
        if (CurrentTarget != null && IsInstanceValid(CurrentTarget) && CurrentTarget.IsAlive)
        {
            if (IsInAttackRange(CurrentTarget))
            {
                if (NavAgent != null)
                    NavAgent.TargetPosition = GlobalPosition;
                StopMovementImmediately();
                PerformAttack(CurrentTarget);
            }
            else
            {
                if (IsPlayerControlled)
                {
                    _hasMoveCommand = false;
                    MoveDirectlyToward(CurrentTarget.GlobalPosition, delta);
                }
                else
                {
                    NavigateTo(CurrentTarget.GlobalPosition);
                    MoveAlongNavigation(MoveSpeed, delta);
                }
            }
        }
    }

    void HandleAIBehavior(double delta)
    {
        var enemy = GameManager.Instance?.GetNearestEnemy(GlobalPosition, Team, 30f);
        if (enemy != null)
        {
            if (IsInAttackRange(enemy))
                PerformAttack(enemy);
            else
            {
                NavigateTo(enemy.GlobalPosition);
                MoveAlongNavigation(MoveSpeed, delta);
            }
        }
    }

    void PerformAttack(CombatEntity target)
    {
        if (AttackCooldown > 0) return;

        _animController?.Play(HeroAnimState.Attack);
        _soundController?.PlayAttackSound();
        AttackCooldown = 1f / EffectiveAttackSpeed;

        if (AttackType == AttackType.Ranged)
        {
            SpawnRangedAttackProjectile(target);
            return;
        }

        target.TakeDamage(AttackDamage, DamageType.Physical, this);
        BasicAttackLanded?.Invoke(target);
    }

    void SpawnRangedAttackProjectile(CombatEntity target)
    {
        var projectile = new Projectile
        {
            Name = $"HeroProjectile_{Name}",
            Source = this,
            TargetEntity = target,
            Damage = AttackDamage,
            DamageType = DamageType.Physical,
            Speed = Definition?.AttackProjectileSpeed ?? 36f,
            LaunchOffset = Vector3.Up * (Definition?.AttackProjectileLaunchHeight ?? 1.6f),
            VisualScene = GetAttackProjectileScene(),
            VisualScale = Definition?.AttackProjectileScale ?? 1f,
            ApplyDefaultHitDamage = true,
            HitCallback = _ => BasicAttackLanded?.Invoke(target)
        };

        projectile.AttachVisual();
        var projectileHost = GetTree().CurrentScene?.GetNodeOrNull<Node>("Projectiles") ?? GetTree().Root;
        projectileHost.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + projectile.LaunchOffset;
    }

    PackedScene? GetAttackProjectileScene()
    {
        string path = Definition?.AttackProjectileScenePath ?? "";
        if ((string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path)) &&
            (Definition?.HeroId == "night_archer" || Definition?.HeroId == "magma_lord"))
        {
            const string NightArcherArrowPath = "res://assets/units/heroes/Night Archer/arrow.glb";
            if (ResourceLoader.Exists(NightArcherArrowPath))
                path = NightArcherArrowPath;
        }

        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        if (!ProjectileSceneCache.TryGetValue(path, out var scene))
        {
            scene = GD.Load<PackedScene>(path);
            ProjectileSceneCache[path] = scene;
        }

        return scene;
    }

    public void CommandMoveTo(Vector3 position)
    {
        _attackMoveActive = false;
        CurrentTarget = null;
        _hasMoveCommand = true;
        _moveDestination = new Vector3(position.X, 0f, position.Z);
        _moveStuckTimer = 0f;
        if (NavAgent != null)
            NavAgent.TargetPosition = GlobalPosition;
    }

    public void CommandAttackMove(Vector3 position)
    {
        _attackMoveActive = true;
        _attackMoveDestination = position;
        _hasMoveCommand = true;
        _moveDestination = new Vector3(position.X, 0f, position.Z);
        CurrentTarget = null;
        if (NavAgent != null)
            NavAgent.TargetPosition = GlobalPosition;
    }

    public void CommandAttack(CombatEntity target)
    {
        _attackMoveActive = false;
        _hasMoveCommand = false;
        CurrentTarget = target;
    }

    public void CommandStop()
    {
        _attackMoveActive = false;
        _hasMoveCommand = false;
        CurrentTarget = null;
        if (NavAgent != null)
            NavAgent.TargetPosition = GlobalPosition;
        StopMovementImmediately();
        _animController?.Play(HeroAnimState.Idle, true);
    }

    public void CastAbility(int index, Vector3 targetPos, CombatEntity? targetEntity = null)
    {
        if (IsSilenced)
            return;
        if (index < 0 || index >= _abilities.Count) return;

        var ability = _abilities[index];

        var animState = index switch
        {
            0 => HeroAnimState.Skill1,
            1 => HeroAnimState.Skill2,
            2 => HeroAnimState.Skill3,
            3 => HeroAnimState.Ultimate,
            _ => HeroAnimState.Idle
        };
        _animController?.Play(animState);

        switch (index)
        {
            case 0: _soundController?.PlaySkill1Sound(); break;
            case 1: _soundController?.PlaySkill2Sound(); break;
            case 2: _soundController?.PlaySkill3Sound(); break;
            case 3: _soundController?.PlayUltimateSound(); break;
        }

        ability.Cast(targetPos, targetEntity);
    }

    public AbilityBase? GetAbility(int index)
    {
        if (index < 0 || index >= _abilities.Count) return null;
        return _abilities[index];
    }

    public InventoryItem? GetItem(ItemSlot slot) =>
        _inventory.TryGetValue(slot, out var item) ? item : null;

    public float GetItemCooldownRemaining(ItemSlot slot) =>
        _itemCooldowns.TryGetValue(slot, out var remaining) ? remaining : 0f;

    public float GetItemCooldownTotal(ItemSlot slot) =>
        _inventory.TryGetValue(slot, out var item) && item != null ? item.Cooldown : 0f;

    public bool TryAddItem(InventoryItem item, out ItemSlot assignedSlot)
    {
        foreach (var slot in EnumeratePreferredSlots(item))
        {
            if (_inventory[slot] != null)
                continue;

            float prevMaxHealth = MaxHealth;
            float prevMaxMana = MaxMana;

            _inventory[slot] = item;
            RecalculateStats();

            if (item.RestoreHealth > 0)
                CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + item.RestoreHealth);
            else if (MaxHealth > prevMaxHealth)
                CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + (MaxHealth - prevMaxHealth));

            if (item.RestoreMana > 0)
                CurrentMana = Mathf.Min(MaxMana, CurrentMana + item.RestoreMana);
            else if (MaxMana > prevMaxMana)
                CurrentMana = Mathf.Min(MaxMana, CurrentMana + (MaxMana - prevMaxMana));

            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
            EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);
            EmitSignal(SignalName.InventoryChanged);
            assignedSlot = slot;
            return true;
        }

        assignedSlot = default;
        return false;
    }

    public bool TryUseItem(ItemSlot slot, out string message)
    {
        if (!_inventory.TryGetValue(slot, out var item) || item == null)
        {
            message = $"Item slot {slot} is empty.";
            return false;
        }

        if (GetItemCooldownRemaining(slot) > 0f)
        {
            message = $"{item.Name} is on cooldown.";
            return false;
        }

        bool hasActiveUse = item.RestoreHealth > 0 || item.RestoreMana > 0;
        bool hasMovementBurst = item.ActiveMoveSpeedBonus > 0f && item.ActiveMoveSpeedDuration > 0f;
        bool hasTeleport = item.TeleportToFountain;
        if (!hasActiveUse && !hasMovementBurst && !hasTeleport)
        {
            message = $"{item.Name} has no active use yet.";
            return false;
        }

        if (item.RestoreHealth > 0)
            Heal(item.RestoreHealth);
        if (item.RestoreMana > 0)
            RestoreMana(item.RestoreMana);

        if (hasMovementBurst)
        {
            _activeMoveSpeedBurst = Mathf.Max(_activeMoveSpeedBurst, item.ActiveMoveSpeedBonus);
            _activeMoveSpeedBurstRemaining = Mathf.Max(_activeMoveSpeedBurstRemaining, item.ActiveMoveSpeedDuration);
        }

        if (hasTeleport)
        {
            var gm = GameManager.Instance;
            Vector3 fountain = Team == Team.Radiant
                ? (gm?.RadiantSpawnPosition ?? GameConfig.RadiantFountain)
                : (gm?.DireSpawnPosition ?? GameConfig.DireFountain);
            GlobalPosition = fountain;
            CommandStop();
        }

        if (item.Cooldown > 0f)
            _itemCooldowns[slot] = item.Cooldown;

        if (item.ConsumeOnUse)
            _inventory[slot] = null;

        RecalculateStats();
        EmitSignal(SignalName.InventoryChanged);

        message = $"Used {item.Name}.";
        return true;
    }

    public List<AbilityBase> GetAbilities() => _abilities;

    public void LevelUpAbility(int index)
    {
        if (AbilityPoints <= 0) return;
        var ability = GetAbility(index);
        if (ability == null || ability.CurrentLevel >= ability.MaxLevel) return;

        if (ability is AetherSurge.Heroes.Abilities.ShadowrazeAbility)
        {
            int targetLevel = ability.CurrentLevel + 1;
            bool leveledAny = false;

            foreach (var candidate in _abilities)
            {
                if (candidate is not AetherSurge.Heroes.Abilities.ShadowrazeAbility)
                    continue;
                if (candidate.CurrentLevel >= targetLevel)
                    continue;

                candidate.LevelUp();
                leveledAny = true;
            }

            if (leveledAny)
                AbilityPoints--;
            return;
        }

        ability.LevelUp();
        AbilityPoints--;
    }

    public void ApplyTimedSilence(string sourceKey, float duration)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || duration <= 0f)
            return;

        int version = ++_silenceVersion;
        _silenceSources[sourceKey] = version;
        SetVisibleStatusEffect($"{sourceKey}_silence", "SILENCE", new Color(0.84f, 0.56f, 1f, 1f), true, duration);

        var tree = GetTree();
        if (tree == null)
            return;

        tree.CreateTimer(duration).Timeout += () =>
        {
            if (_silenceSources.TryGetValue(sourceKey, out int storedVersion) && storedVersion == version)
            {
                _silenceSources.Remove(sourceKey);
                ClearVisibleStatusEffect($"{sourceKey}_silence");
            }
        };
    }

    protected override void OnDeath(CombatEntity? killer)
    {
        Deaths++;
        LoseSoulsOnDeath();
        _isRespawning = true;
        _respawnTimer = Level * GameConfig.HeroRespawnTimePerLevel;

        _animController?.Play(HeroAnimState.Death);
        _soundController?.PlayDeathSound();

        // Hide body after death animation (~2s)
        GetTree().CreateTimer(2.0).Timeout += () =>
        {
            if (IsInstanceValid(this)) Visible = false;
        };

        if (killer is HeroController heroKiller)
        {
            heroKiller.NotifyEnemyKilled(this);
            if (heroKiller.Definition?.HeroId == "magma_lord")
                heroKiller.AddSouls(1);

            heroKiller.Kills++;
            heroKiller.AddGold(200 + Level * 30);
            heroKiller.AddXp(100 + Level * 50);
            if (heroKiller.Team != Team.Neutral)
                GameManager.Instance?.ScoreKill(heroKiller.Team);
        }
    }

    void Respawn()
    {
        _isRespawning = false;
        Visible = true;
        _attackMoveActive = false;
        _hasMoveCommand = false;
        _jumpVisualActive = false;
        _magmaBurrowJumpActive = false;
        _jumpCooldownRemaining = 0f;
        _wasGrounded = true;
        CurrentTarget = null;
        SetModelVisibility(true);

        var gm = GameManager.Instance;
        Vector3 fountain = Team == Team.Radiant
            ? (gm?.RadiantSpawnPosition ?? GameConfig.RadiantFountain)
            : (gm?.DireSpawnPosition ?? GameConfig.DireFountain);
        GlobalPosition = fountain;

        CurrentHealth = MaxHealth;
        CurrentMana = MaxMana;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        EmitSignal(SignalName.ManaChanged, CurrentMana, MaxMana);

        _animController?.Play(HeroAnimState.Spawn, true);
        _soundController?.PlaySpawnSound();
    }

    void InitializeInventory()
    {
        foreach (ItemSlot slot in System.Enum.GetValues<ItemSlot>())
        {
            _inventory[slot] = null;
            _itemCooldowns[slot] = 0f;
        }
    }

    IEnumerable<ItemSlot> EnumeratePreferredSlots(InventoryItem item)
    {
        if (item.PreferredSlot.HasValue)
            yield return item.PreferredSlot.Value;

        if (item.PreferredSlot == ItemSlot.TPSlot || item.PreferredSlot == ItemSlot.NeutralSlot)
            yield break;

        yield return ItemSlot.Slot1;
        yield return ItemSlot.Slot2;
        yield return ItemSlot.Slot3;
        yield return ItemSlot.Slot4;
        yield return ItemSlot.Slot5;
        yield return ItemSlot.Slot6;
        yield return ItemSlot.Backpack1;
        yield return ItemSlot.Backpack2;
        yield return ItemSlot.Backpack3;
    }

    (int Strength, int Agility, int Intelligence, int Damage, float Armor, float MoveSpeed) CalculateInventoryBonuses()
    {
        int strength = 0;
        int agility = 0;
        int intelligence = 0;
        int damage = 0;
        float armor = 0f;
        float moveSpeed = 0f;

        foreach (var pair in _inventory)
        {
            var item = pair.Value;
            if (item == null)
                continue;

            strength += item.StrengthBonus;
            agility += item.AgilityBonus;
            intelligence += item.IntelligenceBonus;
            damage += item.DamageBonus;
            armor += item.ArmorBonus;
            moveSpeed += item.MoveSpeedBonus;
        }

        moveSpeed += _activeMoveSpeedBurst;

        return (strength, agility, intelligence, damage, armor, moveSpeed);
    }

    void UpdateItemRuntime(float delta)
    {
        bool inventoryChanged = false;
        bool statRefreshNeeded = false;

        foreach (ItemSlot slot in System.Enum.GetValues<ItemSlot>())
        {
            float remaining = GetItemCooldownRemaining(slot);
            if (remaining <= 0f)
                continue;

            remaining = Mathf.Max(0f, remaining - delta);
            if (!Mathf.IsEqualApprox(remaining, _itemCooldowns[slot]))
            {
                _itemCooldowns[slot] = remaining;
                inventoryChanged = true;
            }
        }

        if (_activeMoveSpeedBurstRemaining > 0f)
        {
            _activeMoveSpeedBurstRemaining = Mathf.Max(0f, _activeMoveSpeedBurstRemaining - delta);
            if (_activeMoveSpeedBurstRemaining <= 0f && _activeMoveSpeedBurst > 0f)
            {
                _activeMoveSpeedBurst = 0f;
                statRefreshNeeded = true;
            }
        }

        if (statRefreshNeeded)
            RecalculateStats();
        if (inventoryChanged || statRefreshNeeded)
            EmitSignal(SignalName.InventoryChanged);
    }

    void SpawnJumpDust(bool landing)
    {
        var particles = new GpuParticles3D();
        var material = new ParticleProcessMaterial();
        material.Direction = new Vector3(0f, landing ? 0.25f : 0.45f, 0f);
        material.Spread = landing ? 95f : 60f;
        material.InitialVelocityMin = landing ? 2.5f : 1.2f;
        material.InitialVelocityMax = landing ? 5.5f : 2.8f;
        material.Gravity = new Vector3(0f, -8f, 0f);
        material.Color = landing
            ? new Color(0.62f, 0.48f, 0.28f, 0.82f)
            : new Color(0.72f, 0.62f, 0.38f, 0.62f);
        material.ScaleMin = landing ? 0.35f : 0.2f;
        material.ScaleMax = landing ? 0.95f : 0.55f;
        particles.ProcessMaterial = material;

        var mesh = new SphereMesh();
        mesh.Radius = landing ? 0.09f : 0.06f;
        mesh.Height = landing ? 0.18f : 0.12f;
        particles.DrawPass1 = mesh;
        particles.Amount = landing ? 22 : 10;
        particles.Lifetime = landing ? 0.65f : 0.38f;
        particles.OneShot = true;
        particles.Explosiveness = 0.9f;
        particles.Emitting = true;

        AddChild(particles);
        particles.Position = new Vector3(0f, 0.12f, 0f);

        GetTree().CreateTimer(1.1f).Timeout += () =>
        {
            if (IsInstanceValid(particles))
                particles.QueueFree();
        };
    }

    void SpawnLandingShockwave()
    {
        var ring = new MeshInstance3D();
        ring.Name = "LandingShockwave";

        var mesh = new CylinderMesh();
        mesh.TopRadius = 0.9f;
        mesh.BottomRadius = 0.9f;
        mesh.Height = 0.08f;
        mesh.RadialSegments = 28;
        mesh.Rings = 1;
        ring.Mesh = mesh;

        var material = new StandardMaterial3D();
        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.NoDepthTest = true;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        material.AlbedoColor = new Color(0.95f, 0.82f, 0.52f, 0.9f);
        material.EmissionEnabled = true;
        material.Emission = new Color(1f, 0.78f, 0.42f);
        material.EmissionEnergyMultiplier = 1.35f;
        ring.MaterialOverride = material;

        ring.Position = new Vector3(0f, 0.08f, 0f);
        ring.Scale = new Vector3(0.4f, 0.02f, 0.4f);
        AddChild(ring);

        var tween = CreateTween();
        tween.SetEase(Tween.EaseType.Out);
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.Parallel().TweenProperty(ring, "scale", new Vector3(3.2f, 0.02f, 3.2f), 0.28f);
        tween.Parallel().TweenProperty(material, "albedo_color", new Color(0.95f, 0.82f, 0.52f, 0f), 0.28f);
        tween.Parallel().TweenProperty(material, "emission_energy_multiplier", 0.05f, 0.28f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(ring))
                ring.QueueFree();
        };
    }

    Vector3 ResolveMagmaBurrowDirection()
    {
        Vector3 direction = Velocity;
        direction.Y = 0f;
        if (direction.LengthSquared() > 0.05f)
            return direction.Normalized();

        return (-Transform.Basis.Z).Normalized();
    }

    Vector3 ResolveMagmaBurrowDestination(Vector3 direction)
    {
        float distance = ResolveMagmaBurrowDistance();
        Vector3 basePosition = GlobalPosition;
        Vector3 desired = basePosition + direction * distance;
        desired.Y = basePosition.Y;

        if (NavAgent?.GetNavigationMap().IsValid == true)
        {
            Vector3 closest = NavigationServer3D.MapGetClosestPoint(NavAgent.GetNavigationMap(), desired);
            Vector3 navDelta = closest - desired;
            navDelta.Y = 0f;
            if (closest.LengthSquared() > 0.001f && navDelta.LengthSquared() <= 4f)
            {
                desired.X = closest.X;
                desired.Z = closest.Z;
            }
        }

        Vector3 grounded = SnapBurrowDestinationToGround(desired);
        Vector3 offset = grounded - basePosition;
        offset.Y = 0f;
        float maxDistance = distance + 0.75f;
        if (offset.LengthSquared() > maxDistance * maxDistance)
        {
            grounded = basePosition + direction * distance;
            grounded = SnapBurrowDestinationToGround(grounded);
        }

        return grounded;
    }

    float ResolveMagmaBurrowDistance()
    {
        Vector3 horizontalVelocity = Velocity;
        horizontalVelocity.Y = 0f;
        return horizontalVelocity.LengthSquared() > 0.05f
            ? MagmaBurrowJumpDistanceMoving
            : MagmaBurrowJumpDistanceStanding;
    }

    Vector3 SnapBurrowDestinationToGround(Vector3 desired)
    {
        var world = GetWorld3D();
        var space = world?.DirectSpaceState;
        if (space == null)
            return desired + Vector3.Up * 0.08f;

        Vector3 from = desired + Vector3.Up * 6f;
        Vector3 to = desired + Vector3.Down * 18f;
        var query = PhysicsRayQueryParameters3D.Create(from, to);
        query.CollideWithBodies = true;
        query.CollideWithAreas = false;
        query.Exclude = [GetRid()];

        var result = space.IntersectRay(query);
        if (result.Count > 0 && result.TryGetValue("position", out var hitPosition))
        {
            Vector3 ground = hitPosition.AsVector3();
            ground.Y += 0.08f;
            return ground;
        }

        return desired + Vector3.Up * 0.08f;
    }

    void SetModelVisibility(bool visible)
    {
        if (_modelRoot != null && IsInstanceValid(_modelRoot))
            _modelRoot.Visible = visible;
    }

    void SpawnMagmaBurrowEffect(Vector3 position, float scale, float lifetime)
    {
        var scene = LoadMagmaFloorVfxScene();
        if (scene == null)
            return;

        var root = new Node3D();
        var instance = scene.Instantiate<Node3D>();
        root.AddChild(instance);
        root.GlobalPosition = position + Vector3.Up * 0.04f;
        root.Scale = Vector3.One * scale;
        GetTree().Root.AddChild(root);
        PlayImportedAnimationsRecursive(instance);

        GetTree().CreateTimer(lifetime).Timeout += () =>
        {
            if (IsInstanceValid(root))
                root.QueueFree();
        };
    }

    static PackedScene? LoadMagmaFloorVfxScene()
    {
        if (_magmaFloorVfxScene != null)
            return _magmaFloorVfxScene;
        if (!ResourceLoader.Exists(MagmaFloorVfxPath))
            return null;

        _magmaFloorVfxScene = GD.Load<PackedScene>(MagmaFloorVfxPath);
        return _magmaFloorVfxScene;
    }

    static void PlayImportedAnimationsRecursive(Node root)
    {
        if (root is AnimationPlayer player)
        {
            string[] animationList = player.GetAnimationList();
            foreach (string animationName in animationList)
            {
                var animation = player.GetAnimation(animationName);
                if (animation != null)
                    animation.LoopMode = Animation.LoopModeEnum.Linear;
            }

            if (animationList.Length > 0)
            {
                player.Play(animationList[0]);
                player.Advance(0);
            }
        }

        foreach (Node child in root.GetChildren())
            PlayImportedAnimationsRecursive(child);
    }

    void AcquireAttackMoveTarget()
    {
        if (CurrentTarget != null && IsInstanceValid(CurrentTarget) && CurrentTarget.IsAlive)
            return;

        var enemy = GameManager.Instance?.GetNearestEnemy(GlobalPosition, Team, AttackMoveAcquireRange);
        if (enemy != null)
            CurrentTarget = enemy;
    }

    void ResumeAttackMove()
    {
        if (!_attackMoveActive)
            return;

        CurrentTarget = null;
        _hasMoveCommand = true;
        _moveDestination = new Vector3(_attackMoveDestination.X, 0f, _attackMoveDestination.Z);
    }

    void MoveDirectlyToDestination(double delta)
    {
        MoveDirectlyToward(_moveDestination, delta, DirectMoveStopDistance, clearMoveOnArrival: true);
    }

    void MoveDirectlyToward(Vector3 destination, double delta, float stopDistance = 0.1f, bool clearMoveOnArrival = false)
    {
        Vector3 toTarget = destination - GlobalPosition;
        toTarget.Y = 0f;
        float dt = (float)delta;
        float effectiveStopDistance = Mathf.Max(stopDistance, EffectiveMoveSpeed * dt + 0.05f);

        if (toTarget.LengthSquared() <= effectiveStopDistance * effectiveStopDistance)
        {
            if (clearMoveOnArrival)
                _hasMoveCommand = false;
            if (NavAgent != null)
                NavAgent.TargetPosition = GlobalPosition;
            StopMovementImmediately();
            return;
        }

        Vector3 direction = toTarget.Normalized();

        Vector3 v = Velocity;
        v += GetGravity() * dt;
        v.X = direction.X * EffectiveMoveSpeed;
        v.Z = direction.Z * EffectiveMoveSpeed;
        if (IsOnFloor() && v.Y < 0f)
            v.Y = 0f;
        Velocity = v;
        MoveAndSlide();

        if (IsInsideTree())
            LookAt(GlobalPosition + direction, Vector3.Up);

        Vector3 remaining = destination - GlobalPosition;
        remaining.Y = 0f;
        if (remaining.LengthSquared() <= effectiveStopDistance * effectiveStopDistance)
        {
            if (clearMoveOnArrival)
                _hasMoveCommand = false;
            if (NavAgent != null)
                NavAgent.TargetPosition = GlobalPosition;
            StopMovementImmediately();
        }
    }
}
