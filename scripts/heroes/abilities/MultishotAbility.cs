using Godot;
using AetherSurge.Core;
using AetherSurge.UI;

namespace AetherSurge.Heroes.Abilities;

/// <summary>
/// E — Multishot: repeated cone volleys in front of the archer.
/// </summary>
public partial class MultishotAbility : AbilityBase
{
    [Export] public float VolleyRadius { get; set; } = 18f;
    [Export] public float VolleyAngle { get; set; } = 42f;
    [Export] public int VolleyCount { get; set; } = 6;
    [Export] public float VolleyInterval { get; set; } = 0.18f;

    Vector3 _castDirection = Vector3.Forward;

    public override void _Ready()
    {
        base._Ready();
        AbilityName = "Multishot";
        Description = "Channels a rapid succession of moonlit arrows in a wide cone.";
        TargetType = AbilityTargetType.Directional;
        Behavior = AbilityBehavior.Channeled;
        DamageType = DamageType.Physical;
        ManaCost = 110f;
        Cooldown = 20f;
        Damage = 26f;
        MaxLevel = 4;
        Icon = HudIconFactory.CreateAbilityIcon("volley");
    }

    protected override void ExecuteAbility(Vector3 targetPosition, CombatEntity? targetEntity)
    {
        if (Owner == null)
            return;

        _castDirection = (targetPosition - Owner.GlobalPosition).Normalized();
        _castDirection.Y = 0f;
        if (_castDirection.LengthSquared() < 0.001f)
            _castDirection = -Owner.Transform.Basis.Z.Normalized();

        int volleysLeft = VolleyCount + CurrentLevel;
        var timer = new Godot.Timer();
        timer.WaitTime = VolleyInterval;
        timer.Autostart = true;
        Owner.AddChild(timer);

        timer.Timeout += () =>
        {
            if (Owner == null || !IsInstanceValid(Owner))
            {
                timer.QueueFree();
                return;
            }

            FireVolley();
            volleysLeft--;
            if (volleysLeft <= 0)
                timer.QueueFree();
        };
    }

    void FireVolley()
    {
        if (Owner == null)
            return;

        var gm = GameManager.Instance;
        if (gm == null)
            return;

        float halfAngle = Mathf.DegToRad(VolleyAngle * 0.5f);
        float damage = GetDamage();

        foreach (var enemy in gm.GetEnemiesInRange(Owner.GlobalPosition, Owner.Team, VolleyRadius))
        {
            Vector3 offset = enemy.GlobalPosition - Owner.GlobalPosition;
            offset.Y = 0f;
            if (offset.LengthSquared() < 0.001f)
                continue;

            float angle = Mathf.Acos(Mathf.Clamp(_castDirection.Dot(offset.Normalized()), -1f, 1f));
            if (angle <= halfAngle)
                enemy.TakeDamage(damage, DamageType, Owner);
        }

        SpawnVolleyFx();
    }

    void SpawnVolleyFx()
    {
        if (Owner == null)
            return;

        var line = new MeshInstance3D();
        var mesh = new CylinderMesh();
        mesh.TopRadius = 0.05f;
        mesh.BottomRadius = 0.09f;
        mesh.Height = VolleyRadius * 0.7f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = new Color(0.72f, 0.84f, 1f, 0.9f);
        mat.Emission = new Color(0.52f, 0.78f, 1f, 1f);
        mat.EmissionEnabled = true;
        mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        mesh.Material = mat;
        line.Mesh = mesh;

        Owner.GetTree().Root.AddChild(line);
        line.GlobalPosition = Owner.GlobalPosition + Vector3.Up * 1.5f + _castDirection * (mesh.Height * 0.5f);
        line.LookAt(line.GlobalPosition + _castDirection, Vector3.Up);
        line.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(90));

        GetTree().CreateTimer(0.14f).Timeout += () =>
        {
            if (IsInstanceValid(line))
                line.QueueFree();
        };
    }
}
