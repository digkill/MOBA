using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// Q — Frost Arrows: toggle attack modifier that slows and adds bonus damage.
/// </summary>
public partial class FrostArrowsAbility : AbilityBase
{
    [Export] public float SlowPercent { get; set; } = 0.22f;
    [Export] public float SlowDuration { get; set; } = 1.6f;
    [Export] public float BonusDamage { get; set; } = 18f;
    [Export] public float ManaPerShot { get; set; } = 12f;

    bool _enabled = true;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Frost Arrows";
        Description = "Empowers Selene's attacks with freezing moon-shards, slowing enemies on hit.";
        TargetType = AbilityTargetType.Toggle;
        Behavior = AbilityBehavior.Toggle;
        DamageType = DamageType.Magical;
        ManaCost = 0f;
        Cooldown = 0f;
        Damage = 0f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("frost");

        if (Owner != null)
            Owner.BasicAttackLanded += OnBasicAttackLanded;
    }

    public override void _ExitTree()
    {
        if (Owner != null)
            Owner.BasicAttackLanded -= OnBasicAttackLanded;
    }

    public override void Cast(Vector3 targetPosition, CombatEntity? targetEntity = null)
    {
        if (!IsLearned || Owner == null || Owner.IsSilenced)
            return;

        _enabled = !_enabled;
    }

    void OnBasicAttackLanded(CombatEntity target)
    {
        if (!_enabled || Owner == null || !IsLearned)
            return;

        if (!Owner.HasMana(ManaPerShot))
            return;

        Owner.SpendMana(ManaPerShot);
        float scaledSlow = SlowPercent + (CurrentLevel - 1) * 0.04f;
        float scaledDamage = BonusDamage * CurrentLevel;
        target.TakeDamage(scaledDamage, DamageType, Owner);
        target.ApplyTimedSpeedDebuff("night_archer_frost_arrows", scaledSlow, 0f, SlowDuration);
        SpawnImpactFx(target.GlobalPosition);
    }

    void SpawnImpactFx(Vector3 position)
    {
        var ring = new MeshInstance3D();
        var mesh = new TorusMesh();
        mesh.InnerRadius = 0.08f;
        mesh.OuterRadius = 0.22f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(0.70f, 0.90f, 1f, 0.85f);
        mat.Emission = new Color(0.52f, 0.88f, 1f, 1f);
        mat.EmissionEnabled = true;
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        mesh.Material = mat;
        ring.Mesh = mesh;

        Owner?.GetTree().Root.AddChild(ring);
        ring.GlobalPosition = position + Vector3.Up * 1.2f;

        var tween = GetTree().CreateTween();
        tween.TweenProperty(ring, "scale", Vector3.One * 1.8f, 0.18f).From(Vector3.One * 0.5f);
        tween.Parallel().TweenProperty(mat, "albedo_color:a", 0f, 0.22f);
        tween.TweenCallback(Callable.From(() => ring.QueueFree()));
    }
}
