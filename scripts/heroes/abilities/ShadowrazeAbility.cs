using Godot;
using AetherSurge.Core;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Shadow Fiend-style front-loaded nuke at a fixed distance from the caster.
/// </summary>
public partial class ShadowrazeAbility : AbilityBase
{
    const string FloorImpactVfxPath = "res://assets/units/heroes/Magma Lord/Magma Lava floor VFX - Animated.gltf";
    const string StackEffectId = "magma_lord_shadowraze";
    static PackedScene? _floorImpactScene;
    static readonly float[] BaseDamageByLevel = { 85f, 150f, 215f, 280f };
    static readonly float[] BonusDamagePerHitByLevel = { 35f, 50f, 65f, 80f };
    static readonly Dictionary<ulong, RazeStackState> StackStates = new();

    [Export] public float DistanceFromCaster { get; set; } = 10f;
    [Export] public float ExplosionRadius { get; set; } = 3.4f;
    [Export] public float ImpactDelay { get; set; } = 0.08f;
    [Export] public float StackDuration { get; set; } = 7f;
    [Export] public Color Color { get; set; } = new Color(1f, 0.48f, 0.16f, 1f);

    Vector3 _lastImpactPosition = Vector3.Zero;

    sealed class RazeStackState
    {
        public int Stacks { get; set; }
        public double ExpiresAt { get; set; }
    }

    public override void _Ready()
    {
        base._Ready();
        if (AbilityName == "Ability")
            AbilityName = "Shadowraze";
        if (string.IsNullOrWhiteSpace(Description))
            Description = "Detonates hellfire at a fixed distance in front of the caster.";

        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Magical;
        ManaCost = ManaCost <= 0f ? 75f : ManaCost;
        Cooldown = Cooldown <= 0f ? 10f : Cooldown;
        Damage = Damage <= 0f ? 85f : Damage;
        CastRange = DistanceFromCaster;
        Radius = ExplosionRadius;
        MaxLevel = 4;
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        Vector3 direction = -Owner.Transform.Basis.Z;
        direction.Y = 0f;
        if (direction.LengthSquared() < 0.001f)
            direction = -Owner.Transform.Basis.Z;

        direction = direction.Normalized();
        _lastImpactPosition = Owner.GlobalPosition + direction * DistanceFromCaster;
        _lastImpactPosition.Y = Owner.GlobalPosition.Y + 0.12f;

        SpawnTelegraph(direction);

        GetTree().CreateTimer(ImpactDelay).Timeout += () =>
        {
            if (Owner == null || !IsInstanceValid(Owner))
                return;

            Detonate();
        };
    }

    void Detonate()
    {
        if (Owner == null)
            return;

        var gm = GameManager.Instance;
        if (gm == null)
            return;

        int levelIndex = Mathf.Clamp(CurrentLevel - 1, 0, BaseDamageByLevel.Length - 1);
        float baseDamage = BaseDamageByLevel[levelIndex];
        float bonusPerHit = BonusDamagePerHitByLevel[levelIndex];
        float soulBonus = Owner is HeroController heroOwner ? heroOwner.SoulCount * 2f : 0f;
        foreach (var enemy in gm.GetEnemiesInRange(_lastImpactPosition, Owner.Team, ExplosionRadius))
        {
            int stacks = GetCurrentStacks(enemy);
            enemy.TakeDamage(baseDamage + bonusPerHit * stacks + soulBonus, DamageType, Owner);
            ApplyOrRefreshStacks(enemy, stacks + 1);
        }

        SpawnExplosion();
    }

    int GetCurrentStacks(CombatEntity target)
    {
        ulong id = target.GetInstanceId();
        if (!StackStates.TryGetValue(id, out var state))
            return 0;

        if (state.ExpiresAt <= Time.GetTicksMsec() / 1000.0 || !IsInstanceValid(target))
        {
            StackStates.Remove(id);
            target.RemoveVisibleStatusEffect(StackEffectId);
            return 0;
        }

        return state.Stacks;
    }

    void ApplyOrRefreshStacks(CombatEntity target, int stacks)
    {
        ulong id = target.GetInstanceId();
        StackStates[id] = new RazeStackState
        {
            Stacks = stacks,
            ExpiresAt = (Time.GetTicksMsec() / 1000.0) + StackDuration
        };

        target.ApplyTimedVisibleStatusEffect(
            StackEffectId,
            $"RAZE x{stacks}",
            new Color(1f, 0.48f, 0.18f, 1f),
            true,
            StackDuration);
    }

    void SpawnTelegraph(Vector3 direction)
    {
        if (Owner == null)
            return;

        var line = new MeshInstance3D();
        var mesh = new CylinderMesh
        {
            TopRadius = 0.08f,
            BottomRadius = 0.18f,
            Height = Mathf.Max(0.8f, DistanceFromCaster)
        };
        line.Mesh = mesh;

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            AlbedoColor = new Color(Color.R, Color.G, Color.B, 0.45f),
            EmissionEnabled = true,
            Emission = Color,
            EmissionEnergyMultiplier = 1.5f
        };
        line.MaterialOverride = material;

        Owner.GetTree().Root.AddChild(line);
        line.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 0.25f + direction * (DistanceFromCaster * 0.5f);
        line.LookAt(line.GlobalPosition + direction, Vector3.Up);
        line.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(90f));

        GetTree().CreateTimer(Mathf.Max(0.05f, ImpactDelay)).Timeout += () =>
        {
            if (IsInstanceValid(line))
                line.QueueFree();
        };
    }

    void SpawnExplosion()
    {
        SpawnFloorImpactVfx(_lastImpactPosition, ExplosionRadius * 0.0076f, 1.35f);

        var ring = new MeshInstance3D();
        var mesh = new CylinderMesh
        {
            TopRadius = ExplosionRadius * 0.55f,
            BottomRadius = ExplosionRadius * 0.55f,
            Height = 0.12f,
            RadialSegments = 28
        };
        ring.Mesh = mesh;

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            AlbedoColor = new Color(Color.R, Color.G, Color.B, 0.88f),
            EmissionEnabled = true,
            Emission = Color,
            EmissionEnergyMultiplier = 2.2f
        };
        ring.MaterialOverride = material;

        GetTree().Root.AddChild(ring);
        ring.GlobalPosition = _lastImpactPosition;
        ring.Scale = new Vector3(0.25f, 1f, 0.25f);

        var tween = GetTree().CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(ring, "scale", new Vector3(1.9f, 1f, 1.9f), 0.18f);
        tween.Parallel().TweenProperty(material, "albedo_color", new Color(Color.R, Color.G, Color.B, 0f), 0.18f);
        tween.Parallel().TweenProperty(material, "emission_energy_multiplier", 0.05f, 0.18f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(ring))
                ring.QueueFree();
        };

        var particles = new GpuParticles3D();
        var process = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = 2f,
            InitialVelocityMax = 6f,
            Gravity = new Vector3(0f, -10f, 0f),
            Color = Color,
            ScaleMin = 0.12f,
            ScaleMax = 0.28f
        };
        particles.ProcessMaterial = process;
        particles.DrawPass1 = new SphereMesh { Radius = 0.07f, Height = 0.14f };
        particles.Amount = 20;
        particles.Lifetime = 0.42f;
        particles.OneShot = true;
        particles.Explosiveness = 1f;
        particles.GlobalPosition = _lastImpactPosition + Vector3.Up * 0.2f;
        particles.Emitting = true;

        GetTree().Root.AddChild(particles);
        GetTree().CreateTimer(0.8f).Timeout += () =>
        {
            if (IsInstanceValid(particles))
                particles.QueueFree();
        };
    }

    void SpawnFloorImpactVfx(Vector3 position, float scale, float lifetime)
    {
        var scene = LoadFloorImpactScene();
        if (scene == null || Owner == null)
            return;

        var root = new Node3D();
        var instance = scene.Instantiate<Node3D>();
        root.AddChild(instance);
        root.GlobalPosition = position;
        root.Scale = Vector3.One * Mathf.Clamp(scale, 0.08f, 0.18f);

        Owner.GetTree().Root.AddChild(root);
        PlayImportedAnimationsRecursive(instance);

        GetTree().CreateTimer(lifetime).Timeout += () =>
        {
            if (IsInstanceValid(root))
                root.QueueFree();
        };
    }

    static PackedScene? LoadFloorImpactScene()
    {
        if (_floorImpactScene != null)
            return _floorImpactScene;

        if (!ResourceLoader.Exists(FloorImpactVfxPath))
            return null;

        _floorImpactScene = GD.Load<PackedScene>(FloorImpactVfxPath);
        return _floorImpactScene;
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
}
