using Godot;
using AetherSurge.Core;

namespace AetherSurge.Structures;

/// <summary>
/// Main base structure (RadiantBase / DireBase). When this dies, <see cref="GameManager.AncientDestroyed"/> runs and the other team wins.
/// </summary>
public partial class AncientController : CombatEntity
{
    [Export] public bool AllBarracksRequired { get; set; }

    protected override void OnReady()
    {
        MaxHealth = GameConfig.AncientHp;
        CurrentHealth = MaxHealth;
        Armor = GameConfig.AncientArmor;
        MoveSpeed = 0;
        GameManager.Instance?.RegisterEntity(this);
    }

    protected override void OnDeath(CombatEntity? killer)
    {
        GameManager.Instance?.AncientDestroyed(Team);

        // Epic destruction effect
        var particles = new GpuParticles3D();
        var pmat = new ParticleProcessMaterial();
        pmat.Direction = new Vector3(0, 1, 0);
        pmat.Spread = 180;
        pmat.InitialVelocityMin = 10;
        pmat.InitialVelocityMax = 30;
        pmat.Gravity = new Vector3(0, -5, 0);
        pmat.Color = Team == Team.Radiant
            ? new Color(0.2f, 0.8f, 0.2f, 1)
            : new Color(0.8f, 0.2f, 0.2f, 1);
        particles.ProcessMaterial = pmat;
        particles.Amount = 100;
        particles.Lifetime = 3f;
        particles.OneShot = true;
        particles.Explosiveness = 0.9f;

        var mesh = new SphereMesh();
        mesh.Radius = 0.2f;
        mesh.Height = 0.4f;
        particles.DrawPass1 = mesh;

        particles.GlobalPosition = GlobalPosition + Vector3.Up * 5;
        GetTree().Root.AddChild(particles);

        Visible = false;
        SetPhysicsProcess(false);
    }
}
