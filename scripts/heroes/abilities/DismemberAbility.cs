using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

public partial class DismemberAbility : AbilityBase
{
    [Export] public float TickInterval { get; set; } = 0.5f;
    [Export] public float ChannelDuration { get; set; } = 3f;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Dismember";
        Description = "Locks onto a nearby enemy, stunning and tearing them apart over several bites.";
        TargetType = AbilityTargetType.UnitTarget;
        Behavior = AbilityBehavior.Channeled;
        DamageType = DamageType.Magical;
        ManaCost = 120f;
        Cooldown = 18f;
        Damage = 160f;
        CastRange = 5.5f;
        Duration = 3f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("dismember");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        CombatEntity? target = targetEntity;
        if (target == null)
        {
            var gm = GameManager.Instance;
            if (gm == null)
                return;

            float bestDistance = float.MaxValue;
            foreach (CombatEntity enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, CastRange + 1.5f))
            {
                float distance = enemy.GlobalPosition.DistanceTo(targetPosition);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = enemy;
                }
            }
        }

        if (target == null || !target.IsAlive || Owner.GlobalPosition.DistanceTo(target.GlobalPosition) > CastRange)
            return;

        string ownerLockKey = $"butcher_dismember_owner_{GetInstanceId()}";
        string targetLockKey = $"butcher_dismember_target_{GetInstanceId()}_{target.GetInstanceId()}";
        float channelTime = ChannelDuration + Mathf.Max(0f, CurrentLevel - 1) * 0.2f;
        int tickCount = Mathf.Max(1, Mathf.CeilToInt(channelTime / TickInterval));
        float damagePerTick = GetDamage() / tickCount;

        Owner.ApplyTimedSpeedModifier(ownerLockKey, 0.05f, 0.05f, channelTime);
        target.ApplyTimedSpeedModifier(targetLockKey, 0.05f, 0.05f, channelTime);
        target.ApplyTimedVisibleStatusEffect("butcher_dismember", "DISMEMBER", new Color(0.96f, 0.22f, 0.16f, 1f), true, channelTime);
        SpawnDismemberFx(target, channelTime);

        for (int tick = 0; tick < tickCount; tick++)
        {
            GetTree().CreateTimer(TickInterval * (tick + 1)).Timeout += () =>
            {
                if (Owner == null || !IsInstanceValid(Owner) || !Owner.IsAlive)
                    return;
                if (!IsInstanceValid(target) || !target.IsAlive)
                    return;
                if (Owner.GlobalPosition.DistanceTo(target.GlobalPosition) > CastRange + 0.75f)
                    return;

                target.TakeDamage(damagePerTick, DamageType, Owner);
                SpawnBitePulse(target.GlobalPosition);
            };
        }
    }

    void SpawnDismemberFx(CombatEntity target, float duration)
    {
        if (Owner == null)
            return;

        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                InnerRadius = 0.24f,
                OuterRadius = 0.52f
            }
        };

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.20f, 0.16f, 0.78f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.18f, 0.12f, 1f),
            EmissionEnergyMultiplier = 2.1f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        ring.MaterialOverride = material;
        ring.Rotation = new Vector3(Mathf.DegToRad(90f), 0f, 0f);
        target.AddChild(ring);
        ring.Position = Vector3.Up * 2.2f;

        var tween = ring.CreateTween();
        tween.SetLoops();
        tween.TweenProperty(ring, "scale", Vector3.One * 1.2f, 0.22f).From(Vector3.One * 0.72f);
        tween.TweenProperty(ring, "scale", Vector3.One * 0.8f, 0.22f);

        GetTree().CreateTimer(duration).Timeout += () =>
        {
            if (IsInstanceValid(ring))
                ring.QueueFree();
        };
    }

    void SpawnBitePulse(Vector3 position)
    {
        if (Owner == null)
            return;

        var pulse = new MeshInstance3D
        {
            Mesh = new SphereMesh
            {
                Radius = 0.34f,
                Height = 0.68f
            }
        };

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.96f, 0.26f, 0.18f, 0.82f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.22f, 0.14f, 1f),
            EmissionEnergyMultiplier = 1.7f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        pulse.MaterialOverride = material;
        pulse.GlobalPosition = position + Vector3.Up * 1.5f;

        Node root = Owner.GetTree().CurrentScene ?? Owner.GetTree().Root;
        root.AddChild(pulse);

        var tween = pulse.CreateTween();
        tween.Parallel().TweenProperty(pulse, "scale", Vector3.One * 1.8f, 0.16f).From(Vector3.One * 0.4f);
        tween.Parallel().TweenProperty(material, "albedo_color:a", 0f, 0.18f);
        tween.Finished += () =>
        {
            if (IsInstanceValid(pulse))
                pulse.QueueFree();
        };
    }
}
