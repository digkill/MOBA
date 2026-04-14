using Godot;
using AetherSurge.Core;
using AetherSurge.Camera;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Large close-range burst around the caster, inspired by Requiem of Souls.
/// </summary>
public partial class RequiemOfSoulsAbility : AbilityBase
{
    const string RagnarokVfxPath = "res://assets/units/heroes/Magma Lord/textures/ragnarok.glb";
    const string FloorImpactVfxPath = "res://assets/units/heroes/Magma Lord/Magma Lava floor VFX - Animated.gltf";
    static PackedScene? _ragnarokScene;
    static PackedScene? _floorImpactScene;
    static readonly float[] DamageByLevel = { 80f, 120f, 160f };
    static readonly float[] MoveSlowByLevel = { 0.20f, 0.25f, 0.30f };
    static readonly float[] MagicResistanceReductionByLevel = { 0.05f, 0.10f, 0.15f };

    [Export] public float BlastRadius { get; set; } = 16f;
    [Export] public int SoulWaveCount { get; set; } = 14;
    [Export] public float FearDurationPerWave { get; set; } = 0.6f;
    [Export] public float MaxFearDuration { get; set; } = 2.15f;
    [Export] public float RagnarokDelay { get; set; } = 1.15f;
    [Export] public float RingOfFireDuration { get; set; } = 1.6f;
    [Export] public float RingOfFireTickInterval { get; set; } = 0.35f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Requiem";
        Description = "Unleashes a ring of burning souls around Magma Lord.";
        TargetType = AbilityTargetType.NoTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Magical;
        ManaCost = 150f;
        Cooldown = 120f;
        Damage = 80f;
        CastRange = 0f;
        Radius = BlastRadius;
        MaxLevel = 3;
        Icon = HudIconFactory.CreateAbilityIcon("requiem");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        SpawnRagnarokVolcano(Owner.GlobalPosition);

        GetTree().CreateTimer(RagnarokDelay).Timeout += () =>
        {
            if (Owner == null || !IsInstanceValid(Owner))
                return;

            DetonateRequiem();
        };
    }

    void DetonateRequiem()
    {
        if (Owner == null)
            return;

        var gm = GameManager.Instance;
        if (gm == null)
            return;

        float radius = BlastRadius + CurrentLevel * 1.5f;
        int levelIndex = Mathf.Clamp(CurrentLevel - 1, 0, DamageByLevel.Length - 1);
        float soulBonus = Owner is HeroController heroOwner ? heroOwner.SoulCount * 1.5f : 0f;
        float damage = DamageByLevel[levelIndex] + soulBonus;
        float moveSlow = MoveSlowByLevel[levelIndex];
        float magicResReduction = MagicResistanceReductionByLevel[levelIndex];

        foreach (var enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, radius))
        {
            enemy.TakeDamage(damage, DamageType, Owner);
            enemy.ApplyTimedSpeedDebuff("magma_lord_requiem_slow", moveSlow, 0f, 2.15f);
            enemy.ApplyTimedMagicResistanceModifier("magma_lord_requiem_magic_res", -magicResReduction, 2.15f, "MAGIC SHRED");
            enemy.ApplyTimedFear("magma_lord_requiem_fear", Owner.GlobalPosition, MaxFearDuration);
        }

        GameCamera.Instance?.TriggerScreenShakeAt(Owner.GlobalPosition, 1.9f, 0.58f, 64f);
        SpawnFloorImpactVfx(Owner.GlobalPosition + Vector3.Up * 0.05f, radius * 0.0018f, 1.9f);
        SpawnRagnarokExplosion(Owner.GlobalPosition, radius);
        SpawnRingOfFire(Owner.GlobalPosition, radius);
        Owner.ApplyTimedVisibleStatusEffect("magma_lord_requiem", "REQUIEM", new Color(1f, 0.46f, 0.16f, 1f), false, 2.4f);
    }

    void SpawnRagnarokVolcano(Vector3 position)
    {
        var scene = LoadRagnarokScene();
        if (scene == null || Owner == null)
            return;

        var root = new Node3D();
        var instance = scene.Instantiate<Node3D>();
        root.AddChild(instance);
        root.GlobalPosition = position;
        root.Scale = Vector3.One * 8.5f;
        Owner.GetTree().Root.AddChild(root);
        PlayImportedAnimationsRecursive(instance);

        var tween = root.CreateTween();
        root.Scale = Vector3.One * 2.0f;
        tween.SetTrans(Tween.TransitionType.Back);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(root, "scale", Vector3.One * 8.5f, RagnarokDelay * 0.82f);

        GetTree().CreateTimer(RagnarokDelay + 1.0f).Timeout += () =>
        {
            if (IsInstanceValid(root))
                root.QueueFree();
        };
    }

    void SpawnRagnarokExplosion(Vector3 position, float radius)
    {
        var blast = new MeshInstance3D();
        blast.Mesh = new SphereMesh
        {
            Radius = radius * 0.30f,
            Height = radius * 0.60f
        };

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            AlbedoColor = new Color(1f, 0.42f, 0.16f, 0.85f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.58f, 0.24f, 1f),
            EmissionEnergyMultiplier = 2.8f
        };
        blast.MaterialOverride = material;
        blast.GlobalPosition = position + Vector3.Up * 1.2f;
        Owner!.GetTree().Root.AddChild(blast);
        SpawnExplosionLight(position, radius);

        var tween = blast.CreateTween();
        blast.Scale = Vector3.One * 0.18f;
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(blast, "scale", Vector3.One * 3.4f, 0.42f);
        tween.Parallel().TweenProperty(material, "albedo_color", new Color(1f, 0.42f, 0.16f, 0f), 0.42f);
        tween.Parallel().TweenProperty(material, "emission_energy_multiplier", 0.05f, 0.42f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(blast))
                blast.QueueFree();
        };
    }

    void SpawnRingOfFire(Vector3 position, float radius)
    {
        if (Owner == null)
            return;

        var ring = new MeshInstance3D();
        ring.Mesh = new CylinderMesh
        {
            TopRadius = radius * 0.72f,
            BottomRadius = radius * 0.72f,
            Height = 0.28f,
            RadialSegments = 42
        };

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            AlbedoColor = new Color(1f, 0.22f, 0.06f, 0.86f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.56f, 0.08f, 1f),
            EmissionEnergyMultiplier = 3.4f
        };
        ring.MaterialOverride = material;
        ring.GlobalPosition = position + Vector3.Up * 0.08f;
        ring.Scale = new Vector3(0.32f, 1f, 0.32f);
        Owner!.GetTree().Root.AddChild(ring);

        float ringTickDamage = (Damage + (Owner is HeroController heroOwner ? heroOwner.SoulCount * 1.5f : 0f)) * 0.55f;
        int tickCount = Mathf.Max(1, Mathf.CeilToInt(RingOfFireDuration / RingOfFireTickInterval));
        for (int tick = 1; tick <= tickCount; tick++)
        {
            GetTree().CreateTimer(RingOfFireTickInterval * tick).Timeout += () =>
            {
                if (Owner == null || !IsInstanceValid(Owner) || !IsInstanceValid(ring))
                    return;

                var gm = GameManager.Instance;
                if (gm == null)
                    return;

                foreach (var enemy in gm.GetEnemiesInRange(position, Owner.Team, radius * 0.86f))
                    enemy.TakeDamage(ringTickDamage, DamageType.Magical, Owner);
            };
        }

        var tween = ring.CreateTween();
        tween.SetTrans(Tween.TransitionType.Sine);
        tween.SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(ring, "scale", new Vector3(2.2f, 1f, 2.2f), 0.22f);
        tween.Chain().TweenInterval(RingOfFireDuration);
        tween.Parallel().TweenProperty(material, "albedo_color", new Color(1f, 0.22f, 0.06f, 0f), 0.45f);
        tween.Parallel().TweenProperty(material, "emission_energy_multiplier", 0.05f, 0.45f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(ring))
                ring.QueueFree();
        };
    }

    void SpawnExplosionLight(Vector3 position, float radius)
    {
        if (Owner == null)
            return;

        var light = new OmniLight3D
        {
            LightColor = new Color(1f, 0.52f, 0.18f, 1f),
            LightEnergy = 14f,
            OmniRange = radius * 1.35f,
            ShadowEnabled = false
        };
        light.GlobalPosition = position + Vector3.Up * 1.6f;
        Owner.GetTree().Root.AddChild(light);

        var tween = light.CreateTween();
        tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.26f);
        tween.Parallel().TweenProperty(light, "omni_range", radius * 0.4f, 0.26f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(light))
                light.QueueFree();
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
        root.Scale = Vector3.One * Mathf.Clamp(scale, 0.12f, 0.28f);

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

    static PackedScene? LoadRagnarokScene()
    {
        if (_ragnarokScene != null)
            return _ragnarokScene;

        if (!ResourceLoader.Exists(RagnarokVfxPath))
            return null;

        _ragnarokScene = GD.Load<PackedScene>(RagnarokVfxPath);
        return _ragnarokScene;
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
