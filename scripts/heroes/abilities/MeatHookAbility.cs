using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

public partial class MeatHookAbility : AbilityBase
{
    const string ChainScenePath = "res://assets/units/heroes/ButcherMad/spiky_chain.glb";
    const float ChainNativeLength = 32.71f; // X-axis extent of spiky_chain.glb

    static PackedScene? _chainScene;

    [Export] public float HookWidth { get; set; } = 1.35f;
    [Export] public float PullDuration { get; set; } = 0.35f;
    [Export] public float PullOffset { get; set; } = 1.6f;
    [Export] public float HookHeight { get; set; } = 1.2f;
    [Export] public float HookSpeed { get; set; } = 55f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Meat Hook";
        Description = "Launches a hook that damages and drags the first enemy hit back to the Butcher.";
        TargetType = AbilityTargetType.Directional;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Pure;
        ManaCost = 110f;
        Cooldown = 14f;
        Damage = 120f;
        CastRange = 35f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("hook");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        var gm = GameManager.Instance;
        if (gm == null)
            return;

        Vector3 origin = Owner.GlobalPosition + Vector3.Up * HookHeight;
        Vector3 direction = targetPosition - Owner.GlobalPosition;
        direction.Y = 0f;
        if (direction.LengthSquared() < 0.001f)
            direction = -Owner.Transform.Basis.Z;
        direction = direction.Normalized();

        Vector3 hitPosition = origin + direction * CastRange;
        CombatEntity? hookedTarget = null;
        float bestDistance = CastRange + 0.001f;

        foreach (CombatEntity enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, CastRange + HookWidth))
        {
            if (enemy == Owner)
                continue;

            Vector3 toEnemy = enemy.GlobalPosition - Owner.GlobalPosition;
            toEnemy.Y = 0f;
            float along = toEnemy.Dot(direction);
            if (along < 0f || along > CastRange)
                continue;

            Vector3 projected = Owner.GlobalPosition + direction * along;
            Vector3 lateral = enemy.GlobalPosition - projected;
            lateral.Y = 0f;
            if (lateral.Length() > HookWidth)
                continue;

            if (along < bestDistance)
            {
                bestDistance = along;
                hookedTarget = enemy;
                hitPosition = enemy.GlobalPosition + Vector3.Up * HookHeight;
            }
        }

        float travelDist = hookedTarget != null ? bestDistance : CastRange;
        float outDuration = travelDist / HookSpeed;

        LaunchHookFx(origin, hitPosition, outDuration, hookedTarget, direction);
    }

    void LaunchHookFx(Vector3 origin, Vector3 hitPosition, float outDuration, CombatEntity? hookedTarget, Vector3 fallbackDir)
    {
        if (Owner == null)
            return;

        _chainScene ??= ResourceLoader.Exists(ChainScenePath)
            ? GD.Load<PackedScene>(ChainScenePath)
            : null;

        Node3D chain = _chainScene != null
            ? _chainScene.Instantiate<Node3D>()
            : new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 1f } };

        Node root = Owner.GetTree().CurrentScene ?? Owner.GetTree().Root;
        root.AddChild(chain);

        // Place chain at midpoint, oriented X-axis from origin to hitPosition
        OrientChain(chain, origin, hitPosition);
        chain.Scale = new Vector3(0.001f, 0.5f, 0.5f);

        float fullScaleX = origin.DistanceTo(hitPosition) / ChainNativeLength * 3f;

        var hookHead = new MeshInstance3D();
        hookHead.Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f };
        hookHead.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.44f, 0.40f, 0.34f, 0.95f),
            Metallic = 0.55f,
            Roughness = 0.35f,
            EmissionEnabled = true,
            Emission = new Color(0.68f, 0.20f, 0.12f, 1f),
            EmissionEnergyMultiplier = 0.7f
        };
        root.AddChild(hookHead);
        hookHead.GlobalPosition = origin;

        // Outgoing: hook head flies out, chain grows
        var tweenOut = CreateTween();
        tweenOut.SetTrans(Tween.TransitionType.Linear);
        tweenOut.Parallel().TweenProperty(hookHead, "global_position", hitPosition, outDuration);
        tweenOut.Parallel().TweenProperty(chain, "scale", new Vector3(fullScaleX, 0.5f, 0.5f), outDuration);
        tweenOut.Finished += () =>
        {
            if (!IsInstanceValid(this) || Owner == null)
                return;

            if (hookedTarget != null && IsInstanceValid(hookedTarget) && hookedTarget.IsAlive)
            {
                hookedTarget.TakeDamage(GetDamage(), DamageType, Owner);

                string pullKey = $"butcher_meat_hook_pull_{GetInstanceId()}_{hookedTarget.GetInstanceId()}";
                hookedTarget.ApplyTimedSpeedModifier(pullKey, 0.05f, 0.05f, PullDuration);

                Vector3 pullDirection = hookedTarget.GlobalPosition - Owner.GlobalPosition;
                pullDirection.Y = 0f;
                if (pullDirection.LengthSquared() < 0.001f)
                    pullDirection = fallbackDir;

                Vector3 destination = Owner.GlobalPosition + pullDirection.Normalized() * PullOffset;
                destination.Y = hookedTarget.GlobalPosition.Y;

                // ChainTracker updates chain position every frame during pull
                var tracker = new ChainTracker(chain, Owner, hookedTarget, HookHeight, ChainNativeLength);
                Owner.AddChild(tracker);

                var pullTween = CreateTween();
                pullTween.SetTrans(Tween.TransitionType.Sine);
                pullTween.SetEase(Tween.EaseType.Out);
                pullTween.TweenProperty(hookedTarget, "global_position", destination, PullDuration);
                pullTween.Finished += () =>
                {
                    if (IsInstanceValid(tracker))
                        tracker.QueueFree();
                    RetractChain(chain, hookHead, outDuration * 0.75f);
                };
            }
            else
            {
                RetractChain(chain, hookHead, outDuration * 0.75f);
            }
        };
    }

    void RetractChain(Node3D chain, Node3D hookHead, float duration)
    {
        if (!IsInstanceValid(chain))
        {
            if (IsInstanceValid(hookHead)) hookHead.QueueFree();
            return;
        }
        if (!IsInstanceValid(hookHead))
        {
            chain.QueueFree();
            return;
        }

        // Reorient chain from owner back toward hookHead before animating retract
        if (Owner != null)
        {
            Vector3 from = Owner.GlobalPosition + Vector3.Up * HookHeight;
            Vector3 to = hookHead.GlobalPosition;
            float dist = Mathf.Max(0.1f, from.DistanceTo(to));
            OrientChain(chain, from, to);
            chain.Scale = new Vector3(dist / ChainNativeLength * 3f, 0.5f, 0.5f);
        }

        var tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Sine);
        tween.SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(chain, "scale", new Vector3(0.001f, 0.5f, 0.5f), duration);
        tween.Parallel().TweenProperty(hookHead, "scale", Vector3.One * 0.1f, duration);
        tween.Finished += () =>
        {
            if (IsInstanceValid(chain)) chain.QueueFree();
            if (IsInstanceValid(hookHead)) hookHead.QueueFree();
        };
    }

    // Positions chain at midpoint between from/to, X-axis aligned to the direction
    static void OrientChain(Node3D chain, Vector3 from, Vector3 to)
    {
        chain.GlobalPosition = from + (to - from) * 0.5f;
        if (!from.IsEqualApprox(to))
        {
            chain.LookAt(to, Vector3.Up);
            chain.RotateObjectLocal(Vector3.Up, -Mathf.Pi / 2f);
        }
    }
}

// Updates the chain transform every frame so it stretches between Butcher and the pulled target
sealed partial class ChainTracker(Node3D chain, Node3D source, CombatEntity target, float hookHeight, float chainNativeLength) : Node
{
    readonly Node3D _chain = chain;
    readonly Node3D _source = source;
    readonly CombatEntity _target = target;
    readonly float _hookHeight = hookHeight;
    readonly float _chainNativeLength = chainNativeLength;

    public override void _Process(double _)
    {
        if (!IsInstanceValid(_chain) || !IsInstanceValid(_source))
        {
            QueueFree();
            return;
        }

        Vector3 from = _source.GlobalPosition + Vector3.Up * _hookHeight;
        Vector3 to = IsInstanceValid(_target) && _target.IsAlive
            ? _target.GlobalPosition + Vector3.Up * _hookHeight
            : from;

        float dist = Mathf.Max(0.1f, from.DistanceTo(to));
        _chain.GlobalPosition = from + (to - from) * 0.5f;
        _chain.Scale = new Vector3(dist / _chainNativeLength * 3f, 0.5f, 0.5f);

        if (!from.IsEqualApprox(to))
        {
            _chain.LookAt(to, Vector3.Up);
            _chain.RotateObjectLocal(Vector3.Up, -Mathf.Pi / 2f);
        }
    }
}
