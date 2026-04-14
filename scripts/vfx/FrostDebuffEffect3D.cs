using Godot;

namespace AetherSurge.Vfx;

/// <summary>
/// Orbiting frost shards around a debuffed unit.
/// </summary>
public partial class FrostDebuffEffect3D : Node3D
{
    public PackedScene? VisualScene { get; set; }
    public float OrbitRadius { get; set; } = 1.0f;
    public float Height { get; set; } = 1.0f;
    public float VisualScale { get; set; } = 0.16f;
    public float RotationSpeedDegrees { get; set; } = 90f;
    public float BobAmplitude { get; set; } = 0.08f;
    public float BobSpeed { get; set; } = 2.8f;
    public int ShardCount { get; set; } = 3;
    public Vector3 VisualRotationDegrees { get; set; } = new Vector3(90f, 0f, 0f);

    float _time;
    Node3D? _ringRoot;

    public override void _Ready()
    {
        _ringRoot = new Node3D();
        _ringRoot.Name = "RingRoot";
        AddChild(_ringRoot);
        RebuildShards();
    }

    public override void _Process(double delta)
    {
        if (_ringRoot == null)
            return;

        _time += (float)delta;
        Position = new Vector3(0f, Height + Mathf.Sin(_time * BobSpeed) * BobAmplitude, 0f);
        _ringRoot.RotationDegrees = new Vector3(0f, _time * RotationSpeedDegrees, 0f);
    }

    void RebuildShards()
    {
        if (_ringRoot == null || VisualScene == null)
            return;

        foreach (Node child in _ringRoot.GetChildren())
        {
            _ringRoot.RemoveChild(child);
            child.QueueFree();
        }

        int count = Mathf.Max(1, ShardCount);
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * i / count;
            var anchor = new Node3D();
            anchor.Position = new Vector3(Mathf.Cos(angle) * OrbitRadius, 0f, Mathf.Sin(angle) * OrbitRadius);
            anchor.RotationDegrees = new Vector3(
                VisualRotationDegrees.X,
                Mathf.RadToDeg(angle) + VisualRotationDegrees.Y,
                VisualRotationDegrees.Z);
            _ringRoot.AddChild(anchor);

            var visualRoot = new Node3D();
            visualRoot.Scale = Vector3.One * VisualScale;
            anchor.AddChild(visualRoot);

            var shard = VisualScene.Instantiate();
            visualRoot.AddChild(shard);

            ForceVisible(shard);
            AddIceGlow(anchor);
        }
    }

    static void ForceVisible(Node node)
    {
        if (node is Node3D node3D)
            node3D.Visible = true;

        foreach (Node child in node.GetChildren())
            ForceVisible(child);
    }

    static void AddIceGlow(Node3D parent)
    {
        var light = new OmniLight3D();
        light.LightColor = new Color(0.54f, 0.84f, 1f, 1f);
        light.LightEnergy = 0.65f;
        light.OmniRange = 3.2f;
        parent.AddChild(light);
    }
}
