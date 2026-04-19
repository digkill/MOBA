using Godot;
using AetherSurge.Core;
using System.Collections.Generic;

namespace AetherSurge.Creeps;

public partial class CreepSpawner : Node3D
{
    [Export] public Team Team { get; set; }
    [Export] public PackedScene? CreepScene { get; set; }

    float _spawnTimer;
    int _waveCount;
    Node3D? _creepContainer;
    readonly Dictionary<Lane, Vector3[]> _laneWaypoints = new();
    readonly Dictionary<Lane, Vector3> _laneSpawnPositions = new();

    // Track barracks status for super creeps
    readonly bool[] _meleeBarracksDown = new bool[3];
    readonly bool[] _rangedBarracksDown = new bool[3];

    public override void _Ready()
    {
        _spawnTimer = 0f;
        _creepContainer = GetNodeOrNull<Node3D>("../Creeps") ?? GetParent<Node3D>();
    }

    public override void _Process(double delta)
    {
        if (GameManager.Instance?.CurrentPhase != GamePhase.Playing) return;

        _spawnTimer -= (float)delta;
        if (_spawnTimer <= 0)
        {
            _spawnTimer = GameConfig.CreepSpawnInterval;
            _waveCount++;
            SpawnWave();
        }
    }

    void SpawnWave()
    {
        for (int lane = 0; lane < 3; lane++)
            SpawnLaneWave((Lane)lane);
    }

    void SpawnLaneWave(Lane lane)
    {
        int laneIndex = (int)lane;
        Vector3[] waypoints = ResolveLaneWaypoints(lane, laneIndex);

        Vector3 spawnPos = ResolveLaneSpawnPosition(lane, waypoints);

        // Melee creeps
        bool useSuper = _meleeBarracksDown[laneIndex];
        int meleeCount = GameConfig.MeleeCreepsPerWave;
        for (int i = 0; i < meleeCount; i++)
        {
            SpawnCreep(
                useSuper ? CreepType.Super : CreepType.Melee,
                lane,
                spawnPos + new Vector3(i * 1.5f, 0, 0),
                waypoints
            );
        }

        // Ranged creep
        SpawnCreep(
            CreepType.Ranged,
            lane,
            spawnPos + new Vector3(meleeCount * 1.5f, 0, 1.5f),
            waypoints
        );

        // Siege creep every 7th wave
        if (_waveCount % 7 == 0)
        {
            SpawnCreep(
                CreepType.Siege,
                lane,
                spawnPos + new Vector3(meleeCount * 1.5f, 0, 3f),
                waypoints
            );
        }
    }

    void SpawnCreep(CreepType type, Lane lane, Vector3 position, Vector3[] waypoints)
    {
        if (CreepScene == null)
        {
            CreateProceduralCreep(type, lane, position, waypoints);
            return;
        }

        var instance = CreepScene.Instantiate<CreepController>();
        instance.CreepType = type;
        instance.Lane = lane;
        instance.Team = Team;
        _creepContainer?.AddChild(instance);
        instance.GlobalPosition = position;
        instance.SetWaypoints(waypoints);
    }

    void CreateProceduralCreep(CreepType type, Lane lane, Vector3 position, Vector3[] waypoints)
    {
        var creep = new CreepController();
        creep.Name = $"{Team}_{lane}_{type}_{_waveCount}";
        creep.CreepType = type;
        creep.Lane = lane;
        creep.Team = Team;

        // Collision
        var collision = new CollisionShape3D();
        var shape = new CapsuleShape3D();
        shape.Radius = 0.4f;
        shape.Height = 1.2f;
        collision.Shape = shape;
        collision.Position = new Vector3(0, 0.6f, 0);
        creep.AddChild(collision);

        // Visual mesh
        var mesh = new MeshInstance3D();
        var capsuleMesh = new CapsuleMesh();
        capsuleMesh.Radius = 0.35f;
        capsuleMesh.Height = 1.0f;
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = Team == Team.Radiant
            ? new Color(0.2f, 0.7f, 0.3f, 1)
            : new Color(0.7f, 0.2f, 0.2f, 1);

        if (type == CreepType.Ranged)
            mat.AlbedoColor = mat.AlbedoColor.Lightened(0.3f);
        else if (type == CreepType.Siege)
            mat.AlbedoColor = new Color(0.6f, 0.6f, 0.2f, 1);
        else if (type == CreepType.Super)
        {
            mat.Emission = mat.AlbedoColor;
            mat.EmissionEnabled = true;
        }

        capsuleMesh.Material = mat;
        mesh.Mesh = capsuleMesh;
        mesh.Position = new Vector3(0, 0.6f, 0);
        creep.AddChild(mesh);

        // Navigation
        var nav = new NavigationAgent3D();
        nav.PathDesiredDistance = 0.85f;
        nav.TargetDesiredDistance = 1.0f;
        nav.PathMaxDistance = 6f;
        nav.AvoidanceEnabled = true;
        nav.Radius = 0.5f;
        creep.AddChild(nav);

        _creepContainer?.AddChild(creep);
        creep.GlobalPosition = position;
        creep.SetWaypoints(waypoints);
    }

    public void SetBarracksDown(Lane lane, bool isMelee)
    {
        int idx = (int)lane;
        if (isMelee) _meleeBarracksDown[idx] = true;
        else _rangedBarracksDown[idx] = true;
    }

    public void SetLaneRoute(Lane lane, Vector3[] waypoints)
    {
        if (waypoints == null || waypoints.Length == 0)
        {
            _laneWaypoints.Remove(lane);
            return;
        }

        _laneWaypoints[lane] = (Vector3[])waypoints.Clone();
    }

    public void SetLaneSpawnPosition(Lane lane, Vector3 position)
    {
        _laneSpawnPositions[lane] = position;
    }

    Vector3[] ResolveLaneWaypoints(Lane lane, int laneIndex)
    {
        if (_laneWaypoints.TryGetValue(lane, out Vector3[]? customWaypoints) && customWaypoints.Length > 0)
            return customWaypoints;

        return Team == Team.Radiant
            ? GameConfig.RadiantLaneWaypoints[laneIndex]
            : GameConfig.DireLaneWaypoints[laneIndex];
    }

    Vector3 ResolveLaneSpawnPosition(Lane lane, Vector3[] waypoints)
    {
        if (_laneSpawnPositions.TryGetValue(lane, out Vector3 customSpawn))
            return customSpawn;

        if (waypoints.Length > 0)
            return waypoints[0];

        var gm = GameManager.Instance;
        Vector3 radiantBase = gm?.RadiantSpawnPosition ?? GameConfig.RadiantFountain;
        Vector3 direBase = gm?.DireSpawnPosition ?? GameConfig.DireFountain;
        return Team == Team.Radiant
            ? radiantBase + new Vector3(5, 0, 5)
            : direBase - new Vector3(5, 0, 5);
    }
}
