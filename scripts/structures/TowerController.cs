using Godot;
using System.Collections.Generic;
using AetherSurge.Core;

namespace AetherSurge.Structures;

public partial class TowerController : CombatEntity
{
    [Export] public StructureType TowerType { get; set; } = StructureType.TowerT1;
    [Export] public Lane Lane { get; set; }
    [Export] public string ProjectileScenePath { get; set; } = "";
    [Export] public float ProjectileSpeed { get; set; } = 28f;
    [Export] public float ProjectileVisualScale { get; set; } = 1f;
    [Export] public Vector3 ProjectileVisualRotationDegrees { get; set; } = Vector3.Zero;
    [Export] public float ProjectileSpawnHeight { get; set; } = 10f;
    [Export] public bool AppliesFrostDebuff { get; set; } = false;
    [Export] public float FrostSlowPercent { get; set; } = 0.15f;
    [Export] public float FrostDebuffDuration { get; set; } = 2.5f;

    float _attackTimer;
    CombatEntity? _attackTarget;
    bool _isInvulnerable;

    static readonly Dictionary<string, PackedScene?> ProjectileSceneCache = new();
    const string FrostTowerDebuffId = "radiant_base_frost_tower";

    // Towers in front must be destroyed first
    public TowerController? PreviousTower { get; set; }

    protected override void OnReady()
    {
        AttackRange = GameConfig.TowerAttackRange;
        AttackDamage = GameConfig.TowerT1Damage;
        Armor = GameConfig.TowerT1Armor;
        MaxHealth = TowerType switch
        {
            StructureType.TowerT1 => 1800f,
            StructureType.TowerT2 => 2500f,
            StructureType.TowerT3 => 2500f,
            StructureType.TowerT4 => 2600f,
            _ => 1800f
        };
        CurrentHealth = MaxHealth;
        AttackSpeed = GameConfig.TowerAttackSpeed;
        MoveSpeed = 0;

        GameManager.Instance?.RegisterEntity(this);
    }

    protected override void OnPhysicsUpdate(double delta)
    {
        if (PreviousTower != null && IsInstanceValid(PreviousTower) && PreviousTower.IsAlive)
            _isInvulnerable = true;
        else
            _isInvulnerable = false;

        _attackTimer -= (float)delta;
        FindTarget();
        AttackCurrentTarget();
    }

    public override void TakeDamage(float rawDamage, DamageType damageType, CombatEntity? source = null)
    {
        if (_isInvulnerable) return;
        base.TakeDamage(rawDamage, damageType, source);
    }

    void FindTarget()
    {
        if (_attackTarget != null && IsInstanceValid(_attackTarget) && _attackTarget.IsAlive &&
            DistanceTo(_attackTarget) <= AttackRange)
            return;

        _attackTarget = null;
        float minDist = AttackRange;

        var gm = GameManager.Instance;
        if (gm == null) return;

        foreach (var entity in gm.GetEnemiesInRange(GlobalPosition, Team, AttackRange))
        {
            float dist = GlobalPosition.DistanceTo(entity.GlobalPosition);
            if (dist < minDist)
            {
                minDist = dist;
                _attackTarget = entity;
            }
        }
    }

    void AttackCurrentTarget()
    {
        if (_attackTarget == null || _attackTimer > 0) return;

        _attackTimer = 1f / Mathf.Max(0.1f, EffectiveAttackSpeed);

        if (!string.IsNullOrWhiteSpace(ProjectileScenePath))
        {
            SpawnAttackProjectile(_attackTarget);
            return;
        }

        _attackTarget.TakeDamage(AttackDamage, DamageType.Physical, this);
        ApplyOnHitEffects(_attackTarget);
        SpawnAttackVisual(_attackTarget.GlobalPosition);
    }

    void SpawnAttackProjectile(CombatEntity target)
    {
        var projectile = new Projectile
        {
            Name = $"TowerProjectile_{Team}_{TowerType}",
            Source = this,
            TargetEntity = target,
            Damage = AttackDamage,
            DamageType = DamageType.Physical,
            Speed = ProjectileSpeed,
            LaunchOffset = Vector3.Up * ProjectileSpawnHeight,
            VisualScene = GetProjectileScene(),
            VisualScale = ProjectileVisualScale,
            VisualRotationDegrees = ProjectileVisualRotationDegrees,
            ApplyDefaultHitDamage = true,
            HitCallback = _ => ApplyOnHitEffects(target)
        };

        projectile.AttachVisual();
        var projectileHost = GetTree().CurrentScene?.GetNodeOrNull<Node>("Projectiles") ?? GetTree().Root;
        projectileHost.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + projectile.LaunchOffset;
    }

    void ApplyOnHitEffects(CombatEntity target)
    {
        if (!AppliesFrostDebuff)
            return;

        if (target is TowerController or AncientController or BarracksController)
            return;

        target.ApplyTimedSpeedDebuff(FrostTowerDebuffId, FrostSlowPercent, FrostSlowPercent, FrostDebuffDuration);
    }

    PackedScene? GetProjectileScene()
    {
        if (string.IsNullOrWhiteSpace(ProjectileScenePath))
            return null;

        if (!ProjectileSceneCache.TryGetValue(ProjectileScenePath, out var scene))
        {
            scene = GD.Load<PackedScene>(ProjectileScenePath);
            ProjectileSceneCache[ProjectileScenePath] = scene;
        }

        return scene;
    }

    void SpawnAttackVisual(Vector3 target)
    {
        var line = new MeshInstance3D();
        var cylinder = new CylinderMesh();
        cylinder.TopRadius = 0.05f;
        cylinder.BottomRadius = 0.05f;
        float dist = GlobalPosition.DistanceTo(target);
        cylinder.Height = dist;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = Team == Team.Radiant ? new Color(0.2f, 0.8f, 0.2f) : new Color(0.8f, 0.2f, 0.2f);
        mat.Emission = mat.AlbedoColor;
        mat.EmissionEnabled = true;
        cylinder.Material = mat;
        line.Mesh = cylinder;

        var midpoint = (GlobalPosition + Vector3.Up * 10 + target) / 2f;
        GetTree().Root.AddChild(line);
        line.GlobalPosition = midpoint;
        line.LookAt(target, Vector3.Up);
        line.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(90));
        GetTree().CreateTimer(0.15).Timeout += () =>
        {
            if (IsInstanceValid(line)) line.QueueFree();
        };
    }

    protected override void OnDeath(CombatEntity? killer)
    {
        var particles = new GpuParticles3D();
        var pmat = new ParticleProcessMaterial();
        pmat.Direction = new Vector3(0, 1, 0);
        pmat.Spread = 90;
        pmat.InitialVelocityMin = 5;
        pmat.InitialVelocityMax = 15;
        pmat.Gravity = new Vector3(0, -10, 0);
        pmat.Color = new Color(0.6f, 0.4f, 0.2f, 1);
        particles.ProcessMaterial = pmat;
        particles.Amount = 40;
        particles.Lifetime = 1.5f;
        particles.OneShot = true;
        particles.Explosiveness = 0.8f;

        var pmesh = new BoxMesh();
        pmesh.Size = new Vector3(0.3f, 0.3f, 0.3f);
        particles.DrawPass1 = pmesh;

        particles.GlobalPosition = GlobalPosition + Vector3.Up * 5;
        GetTree().Root.AddChild(particles);

        GetTree().CreateTimer(2.0).Timeout += () =>
        {
            if (IsInstanceValid(particles)) particles.QueueFree();
        };

        Visible = false;
        SetPhysicsProcess(false);
    }
}
