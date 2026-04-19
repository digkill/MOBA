using Godot;
using System;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

public partial class MeatHookAbility : AbilityBase
{
    [Export] public float HookWidth { get; set; } = 1.35f;
    [Export] public float PullDuration { get; set; } = 0.35f;
    [Export] public float PullOffset { get; set; } = 1.6f;
    [Export] public float HookHeight { get; set; } = 1.2f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Meat Hook";
        Description = "Launches a hook that damages and drags the first enemy hit back to the Butcher.";
        TargetType = AbilityTargetType.PointTarget;
        Behavior = AbilityBehavior.Instant;
        DamageType = DamageType.Pure;
        ManaCost = 110f;
        Cooldown = 14f;
        Damage = 120f;
        CastRange = 22f;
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

        SpawnHookFx(origin, hitPosition);

        if (hookedTarget == null)
            return;

        hookedTarget.TakeDamage(GetDamage(), DamageType, Owner);

        string pullKey = $"butcher_meat_hook_pull_{GetInstanceId()}_{hookedTarget.GetInstanceId()}";
        hookedTarget.ApplyTimedSpeedModifier(pullKey, 0.05f, 0.05f, PullDuration);

        Vector3 pullDirection = hookedTarget.GlobalPosition - Owner.GlobalPosition;
        pullDirection.Y = 0f;
        if (pullDirection.LengthSquared() < 0.001f)
            pullDirection = direction;

        Vector3 destination = Owner.GlobalPosition + pullDirection.Normalized() * PullOffset;
        destination.Y = hookedTarget.GlobalPosition.Y;

        var tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Sine);
        tween.SetEase(Tween.EaseType.Out);
        tween.TweenProperty(hookedTarget, "global_position", destination, PullDuration);
    }

    void SpawnHookFx(Vector3 origin, Vector3 hitPosition)
    {
        if (Owner == null)
            return;

        Vector3 direction = hitPosition - origin;
        float distance = Mathf.Max(0.2f, direction.Length());
        Vector3 midpoint = origin + direction * 0.5f;

        var chain = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.06f,
                BottomRadius = 0.06f,
                Height = distance
            }
        };

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.44f, 0.40f, 0.34f, 0.95f),
            Metallic = 0.55f,
            Roughness = 0.35f,
            EmissionEnabled = true,
            Emission = new Color(0.68f, 0.20f, 0.12f, 1f),
            EmissionEnergyMultiplier = 0.7f
        };
        chain.MaterialOverride = material;
        chain.GlobalPosition = midpoint;
        chain.LookAt(hitPosition, Vector3.Up);
        chain.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(90f));

        var hookHead = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.22f,
                Height = 0.44f
            },
            MaterialOverride = material
        };
        hookHead.GlobalPosition = hitPosition;

        Node root = Owner.GetTree().CurrentScene ?? Owner.GetTree().Root;
        root.AddChild(chain);
        root.AddChild(hookHead);

        var tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Sine);
        tween.SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(chain, "scale", new Vector3(1f, 0.01f, 1f), 0.18f).From(Vector3.One);
        tween.Parallel().TweenProperty(hookHead, "scale", Vector3.One * 0.2f, 0.18f).From(Vector3.One);
        tween.Finished += () =>
        {
            if (IsInstanceValid(chain))
                chain.QueueFree();
            if (IsInstanceValid(hookHead))
                hookHead.QueueFree();
        };
    }
}
