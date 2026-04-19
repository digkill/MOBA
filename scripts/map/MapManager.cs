using System;
using Godot;
using System.Collections.Generic;
using System.Linq;
using AetherSurge.Core;
using AetherSurge.Structures;
using AetherSurge.Creeps;

namespace AetherSurge.Map;

/// <summary>
/// Sets up the game map: spawns towers, barracks, ancients, creep spawners, and manages fog of war.
/// </summary>
public partial class MapManager : Node3D
{
    readonly record struct TowerMarkerBinding(
        string SlotId,
        Team Team,
        Lane Lane,
        StructureType Type,
        int VariantIndex,
        string MarkerName);

    // Fill MarkerName with the Marker3D node name from Game.tscn.
    // If MarkerName is empty or the marker is missing, the fallback position from GameConfig is used.
    static readonly TowerMarkerBinding[] TowerMarkerMappings =
    {
        new("RadiantTopT1", Team.Radiant, Lane.Top, StructureType.TowerT1, 0, "TowerRadiantLeftTop"),
        new("RadiantTopT2", Team.Radiant, Lane.Top, StructureType.TowerT2, 0, "TowerRadiantLeftMiddle"),
        new("RadiantTopT3", Team.Radiant, Lane.Top, StructureType.TowerT3, 0, "TowerRadiantLeftBase"),
        new("RadiantMidT1", Team.Radiant, Lane.Mid, StructureType.TowerT1, 0, "TowerRadiantCenterTop"),
        new("RadiantMidT2", Team.Radiant, Lane.Mid, StructureType.TowerT2, 0, "TowerRadiantCenterMiddle"),
        new("RadiantMidT3", Team.Radiant, Lane.Mid, StructureType.TowerT3, 0, "TowerRadiantCenterBase"),
        new("RadiantBotT1", Team.Radiant, Lane.Bot, StructureType.TowerT1, 0, "TowerRadiantRightTop"),
        new("RadiantBotT2", Team.Radiant, Lane.Bot, StructureType.TowerT2, 0, "TowerRadiantRightMiddle"),
        new("RadiantBotT3", Team.Radiant, Lane.Bot, StructureType.TowerT3, 0, "TowerRadiantRightBase"),
        new("RadiantBaseT4A", Team.Radiant, Lane.Mid, StructureType.TowerT4, 0, ""),
        new("RadiantBaseT4B", Team.Radiant, Lane.Mid, StructureType.TowerT4, 1, ""),

        new("DireTopT1", Team.Dire, Lane.Top, StructureType.TowerT1, 0, "TowerDireLeftTop"),
        new("DireTopT2", Team.Dire, Lane.Top, StructureType.TowerT2, 0, "TowerDireLeftMiddle"),
        new("DireTopT3", Team.Dire, Lane.Top, StructureType.TowerT3, 0, "TowerDireLeftBase"),
        new("DireMidT1", Team.Dire, Lane.Mid, StructureType.TowerT1, 0, "TowerDireCenterTop"),
        new("DireMidT2", Team.Dire, Lane.Mid, StructureType.TowerT2, 0, "TowerDireCenterMiddle"),
        new("DireMidT3", Team.Dire, Lane.Mid, StructureType.TowerT3, 0, "TowerDireCenterBase"),
        new("DireBotT1", Team.Dire, Lane.Bot, StructureType.TowerT1, 0, "TowerDireRightTop"),
        new("DireBotT2", Team.Dire, Lane.Bot, StructureType.TowerT2, 0, "TowerDireRightMiddle"),
        new("DireBotT3", Team.Dire, Lane.Bot, StructureType.TowerT3, 0, "TowerDireRightBase"),
        new("DireBaseT4A", Team.Dire, Lane.Mid, StructureType.TowerT4, 0, ""),
        new("DireBaseT4B", Team.Dire, Lane.Mid, StructureType.TowerT4, 1, "")
    };

    readonly List<TowerController> _towers = new();
    readonly List<BarracksController> _barracks = new();
    AncientController? _radiantAncient;
    AncientController? _direAncient;

    CreepSpawner? _radiantSpawner;
    CreepSpawner? _direSpawner;
    WorldEnvironment? _worldEnvironment;
    Godot.Environment? _environment;
    DirectionalLight3D? _sun;
    DirectionalLight3D? _moon;
    NavigationRegion3D? _navRegion;

    [Export] public bool EnableDayNightCycle { get; set; } = true;

    /// <summary>When false, lane/base towers and ancients are not spawned (temporary playground mode).</summary>
    [Export] public bool SpawnTowersAndBases { get; set; } = false;

    /// <summary>
    /// Builds <see cref="StaticBody3D"/> + triangle mesh collision from <c>MapModel</c> meshes so units walk on terrain.
    /// </summary>
    [Export] public bool GenerateTerrainCollision { get; set; } = true;

    /// <summary>
    /// Rebakes navmesh from map static colliders so paths go around buildings/terrain. Heavy on large GLBs — disable if startup stalls.
    /// </summary>
    [Export] public bool BakeNavigationFromMapGeometry { get; set; } = true;

    /// <summary>
    /// Decorative map meshes that should not block heroes. Matched against mesh/material/resource names.
    /// </summary>
    [Export] public string[] NonBlockingCollisionKeywords { get; set; } =
    {
        "sky", "skybox", "camera",
        "grass", "foliage", "leaf", "leaves",
        "bush", "shrub", "plant", "reed", "flower"
    };

    static readonly Color DayBackground = new(0.58f, 0.76f, 0.92f, 1f);
    static readonly Color NightBackground = new(0.04f, 0.07f, 0.14f, 1f);
    static readonly Color DayAmbient = new(0.58f, 0.60f, 0.56f, 1f);
    static readonly Color NightAmbient = new(0.14f, 0.18f, 0.28f, 1f);
    static readonly Color DayFog = new(0.73f, 0.79f, 0.84f, 1f);
    static readonly Color NightFog = new(0.08f, 0.13f, 0.24f, 1f);
    static readonly Color DaySunColor = new(1f, 0.95f, 0.84f, 1f);
    static readonly Color NightMoonColor = new(0.45f, 0.60f, 0.95f, 1f);

    public override void _Ready()
    {
        SpawnStructures();
        SetupCreepSpawners();
        SetupMapVisuals();
        UpdateDayNightLighting(true);
        if (GenerateTerrainCollision)
            CallDeferred(nameof(SetupTerrainCollisionFromMapModel));
        else if (BakeNavigationFromMapGeometry)
            CallDeferred(nameof(BakeNavigationFromMapGeometryIfEnabled));
    }

    public override void _Process(double delta)
    {
        UpdateDayNightLighting();
    }

    /// <summary>
    /// World position of the team base (ancient). Scene markers <c>RadiantBase</c> / <c>DireBase</c> override <see cref="GameConfig"/> when present.
    /// RadiantBase = light side — if destroyed, Dire wins. DireBase = darkness — if destroyed, Radiant wins.
    /// </summary>
    Vector3 ResolveBaseWorldPosition(string markerName, Vector3 configFallback)
    {
        var root = GetParent() as Node3D;
        var marker = root?.GetNodeOrNull<Node3D>(markerName);
        return marker != null ? marker.GlobalPosition : configFallback;
    }

    Vector3 ResolveTowerWorldPosition(
        Team team,
        Lane lane,
        StructureType type,
        int variantIndex,
        Vector3 configFallback)
    {
        foreach (var binding in TowerMarkerMappings)
        {
            if (binding.Team != team ||
                binding.Lane != lane ||
                binding.Type != type ||
                binding.VariantIndex != variantIndex)
                continue;

            if (string.IsNullOrWhiteSpace(binding.MarkerName))
                return configFallback;

            var root = GetParent() as Node3D;
            var marker = root?.GetNodeOrNull<Node3D>(binding.MarkerName);
            if (marker != null)
                return marker.GlobalPosition;

            GD.PushWarning($"Tower marker '{binding.MarkerName}' for slot '{binding.SlotId}' not found. Using fallback position.");
            return configFallback;
        }

        return configFallback;
    }

    void SpawnStructures()
    {
        if (!SpawnTowersAndBases)
            return;

        Vector3 radiantBaseWorld = ResolveBaseWorldPosition("RadiantBase", GameConfig.RadiantAncient);
        Vector3 direBaseWorld = ResolveBaseWorldPosition("DireBase", GameConfig.DireAncient);

        // Radiant towers
        for (int lane = 0; lane < 3; lane++)
        {
            TowerController? prev = null;
            for (int tier = 0; tier < 3; tier++)
            {
                var towerType = (StructureType)tier;
                var fallbackPosition = GameConfig.RadiantTowers[lane][tier];
                var tower = CreateTower(
                    Team.Radiant, (Lane)lane,
                    towerType,
                    ResolveTowerWorldPosition(Team.Radiant, (Lane)lane, towerType, 0, fallbackPosition)
                );
                if (prev != null) tower.PreviousTower = prev;
                prev = tower;
                _towers.Add(tower);
            }
        }

        // Dire towers
        for (int lane = 0; lane < 3; lane++)
        {
            TowerController? prev = null;
            for (int tier = 0; tier < 3; tier++)
            {
                var towerType = (StructureType)tier;
                var fallbackPosition = GameConfig.DireTowers[lane][tier];
                var tower = CreateTower(
                    Team.Dire, (Lane)lane,
                    towerType,
                    ResolveTowerWorldPosition(Team.Dire, (Lane)lane, towerType, 0, fallbackPosition)
                );
                if (prev != null) tower.PreviousTower = prev;
                prev = tower;
                _towers.Add(tower);
            }
        }

        // Ancients (main base buildings — destroying enemy ancient ends the game)
        _radiantAncient = CreateAncient(Team.Radiant, radiantBaseWorld);
        _direAncient = CreateAncient(Team.Dire, direBaseWorld);
    }

    TowerController CreateTower(Team team, Lane lane, StructureType type, Vector3 position)
    {
        var tower = new TowerController();
        tower.Name = $"Tower_{team}_{lane}_{type}";
        tower.Team = team;
        tower.Lane = lane;
        tower.TowerType = type;
        bool useSceneTowerModel = team == Team.Radiant && type == StructureType.TowerT3;
        // Ледяной glb: только внешние и базовые башни (T3/T4). T1/T2 по-прежнему hitscan + линия в TowerController.
        // Раньше путь был только у Radiant — у Dire T3/T4 снаряд не спавнился, хотя ассет общий.
        bool useIceProjectile = type == StructureType.TowerT3 || type == StructureType.TowerT4;
        if (useIceProjectile)
        {
            tower.ProjectileScenePath = "res://assets/projectile/ice_projectile.glb";
            tower.ProjectileSpeed = 32f;
            // Модель glb мелкая в юнитах сцены; 180× давало гигантский меш — с камеры часто «пусто» / внутри объёма.
            tower.ProjectileVisualScale = 0.36f;
            tower.ProjectileVisualRotationDegrees = new Vector3(90f, 0f, 0f);
            tower.ProjectileSpawnHeight = 22f;
            tower.AppliesFrostDebuff = team == Team.Radiant;
            tower.FrostSlowPercent = 0.15f;
            tower.FrostDebuffDuration = 2.5f;
        }

        // Collision
        var collision = new CollisionShape3D();
        var shape = new CylinderShape3D();
        shape.Radius = 1.5f;
        shape.Height = 12f;
        collision.Shape = shape;
        collision.Position = new Vector3(0, 6, 0);
        tower.AddChild(collision);

        if (!useSceneTowerModel)
        {
            // Visual — stone tower mesh
            var mesh = new MeshInstance3D();
            var cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.8f;
            cylinder.BottomRadius = 2.2f;
            cylinder.Height = 12f;
            var mat = new StandardMaterial3D();
            mat.AlbedoColor = team == Team.Radiant
                ? new Color(0.4f, 0.6f, 0.3f, 1)
                : new Color(0.5f, 0.2f, 0.2f, 1);
            cylinder.Material = mat;
            mesh.Mesh = cylinder;
            mesh.Position = new Vector3(0, 6, 0);
            tower.AddChild(mesh);

            // Top glow
            var topMesh = new MeshInstance3D();
            var sphere = new SphereMesh();
            sphere.Radius = 1.0f;
            sphere.Height = 2.0f;
            var glowMat = new StandardMaterial3D();
            glowMat.AlbedoColor = team == Team.Radiant
                ? new Color(0.3f, 1f, 0.4f, 1)
                : new Color(1f, 0.3f, 0.3f, 1);
            glowMat.Emission = glowMat.AlbedoColor;
            glowMat.EmissionEnabled = true;
            glowMat.EmissionEnergyMultiplier = 2f;
            sphere.Material = glowMat;
            topMesh.Mesh = sphere;
            topMesh.Position = new Vector3(0, 13, 0);
            tower.AddChild(topMesh);

            // Light at top
            var light = new OmniLight3D();
            light.LightColor = glowMat.AlbedoColor;
            light.LightEnergy = 1.5f;
            light.OmniRange = 8f;
            light.Position = new Vector3(0, 13, 0);
            tower.AddChild(light);
        }

        // Nav
        var nav = new NavigationAgent3D();
        tower.AddChild(nav);

        AddChild(tower);
        tower.GlobalPosition = position;
        return tower;
    }

    AncientController CreateAncient(Team team, Vector3 position)
    {
        var ancient = new AncientController();
        ancient.Name = $"Ancient_{team}";
        ancient.Team = team;

        var collision = new CollisionShape3D();
        var shape = new BoxShape3D();
        shape.Size = new Vector3(6, 10, 6);
        collision.Shape = shape;
        collision.Position = new Vector3(0, 5, 0);
        ancient.AddChild(collision);

        // Visual — large glowing structure
        var mesh = new MeshInstance3D();
        var box = new BoxMesh();
        box.Size = new Vector3(5, 10, 5);
        var mat = new StandardMaterial3D();
        mat.AlbedoColor = team == Team.Radiant
            ? new Color(0.2f, 0.5f, 0.3f, 1)
            : new Color(0.5f, 0.15f, 0.15f, 1);
        mat.Emission = team == Team.Radiant
            ? new Color(0.1f, 0.8f, 0.3f, 1)
            : new Color(0.8f, 0.1f, 0.1f, 1);
        mat.EmissionEnabled = true;
        mat.EmissionEnergyMultiplier = 1.5f;
        box.Material = mat;
        mesh.Mesh = box;
        mesh.Position = new Vector3(0, 5, 0);
        ancient.AddChild(mesh);

        // Floating crystal on top
        var crystal = new MeshInstance3D();
        var prism = new PrismMesh();
        prism.Size = new Vector3(2, 3, 2);
        var crystalMat = new StandardMaterial3D();
        crystalMat.AlbedoColor = new Color(0.5f, 0.8f, 1f, 0.8f);
        crystalMat.Emission = new Color(0.3f, 0.6f, 1f, 1f);
        crystalMat.EmissionEnabled = true;
        crystalMat.EmissionEnergyMultiplier = 3f;
        crystalMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        prism.Material = crystalMat;
        crystal.Mesh = prism;
        crystal.Position = new Vector3(0, 13, 0);
        ancient.AddChild(crystal);

        // Rotating animation for crystal
        var light = new OmniLight3D();
        light.LightColor = new Color(0.5f, 0.8f, 1f);
        light.LightEnergy = 3f;
        light.OmniRange = 15f;
        light.Position = new Vector3(0, 13, 0);
        ancient.AddChild(light);

        var nav = new NavigationAgent3D();
        ancient.AddChild(nav);

        AddChild(ancient);
        ancient.GlobalPosition = position;
        return ancient;
    }

    void SetupCreepSpawners()
    {
        _radiantSpawner = new CreepSpawner();
        _radiantSpawner.Name = "RadiantCreepSpawner";
        _radiantSpawner.Team = Team.Radiant;
        AddChild(_radiantSpawner);

        _direSpawner = new CreepSpawner();
        _direSpawner.Name = "DireCreepSpawner";
        _direSpawner.Team = Team.Dire;
        AddChild(_direSpawner);

        ConfigureLaneRoutesFromScene();
    }

    void ConfigureLaneRoutesFromScene()
    {
        var root = GetParent<Node3D>();
        if (root == null || _radiantSpawner == null || _direSpawner == null)
            return;

        var middleLine = root.GetNodeOrNull<Path3D>("MiddleLine");
        if (middleLine == null || middleLine.Curve == null)
            return;

        Vector3[] sampledPoints = SamplePathPoints(middleLine);
        if (sampledPoints.Length < 2)
            return;

        _radiantSpawner.SetLaneRoute(Lane.Mid, sampledPoints);
        _radiantSpawner.SetLaneSpawnPosition(Lane.Mid, sampledPoints[0]);

        Vector3[] reversedPoints = sampledPoints.Reverse().ToArray();
        _direSpawner.SetLaneRoute(Lane.Mid, reversedPoints);
        _direSpawner.SetLaneSpawnPosition(Lane.Mid, reversedPoints[0]);
    }

    Vector3[] SamplePathPoints(Path3D path)
    {
        Curve3D? curve = path.Curve;
        if (curve == null)
            return Array.Empty<Vector3>();

        var baked = curve.GetBakedPoints();
        if (baked.Length >= 2)
            return baked.Select(point => path.ToGlobal(point)).ToArray();

        if (curve.PointCount >= 2)
        {
            var points = new Vector3[curve.PointCount];
            for (int i = 0; i < curve.PointCount; i++)
                points[i] = path.ToGlobal(curve.GetPointPosition(i));
            return points;
        }

        return Array.Empty<Vector3>();
    }

    void SetupMapVisuals()
    {
        // Navigation region encompassing the map
        var navRegion = new NavigationRegion3D();
        navRegion.Name = "NavRegion";
        var navMesh = new NavigationMesh();
        navMesh.AgentRadius = 0.5f;
        navMesh.AgentHeight = 2.0f;
        navMesh.CellSize = 0.5f;
        navMesh.CellHeight = 0.2f;

        var verts = new Vector3[]
        {
            new(-GameConfig.MapHalf, 0, -GameConfig.MapHalf),
            new(GameConfig.MapHalf, 0, -GameConfig.MapHalf),
            new(GameConfig.MapHalf, 0, GameConfig.MapHalf),
            new(-GameConfig.MapHalf, 0, GameConfig.MapHalf)
        };
        navMesh.Vertices = verts;
        navMesh.AddPolygon(new int[] { 0, 1, 2, 3 });
        navRegion.NavigationMesh = navMesh;
        AddChild(navRegion);
        _navRegion = navRegion;

        // Ambient lighting
        _worldEnvironment = new WorldEnvironment();
        _environment = new Godot.Environment();
        _environment.BackgroundMode = Godot.Environment.BGMode.Color;
        _environment.TonemapMode = Godot.Environment.ToneMapper.Aces;
        // SSAO requires Forward+ or Compatibility; project uses Forward Mobile (see project.godot).
        _environment.SsaoEnabled = false;
        _environment.GlowEnabled = true;
        _environment.GlowIntensity = 0.55f;
        _environment.FogEnabled = true;
        _environment.FogDensity = 0.0028f;
        _worldEnvironment.Environment = _environment;
        AddChild(_worldEnvironment);

        // Sun
        _sun = new DirectionalLight3D();
        _sun.Name = "Sun";
        _sun.RotationDegrees = new Vector3(-48f, 32f, 0f);
        _sun.LightColor = DaySunColor;
        _sun.LightEnergy = 1.35f;
        _sun.ShadowEnabled = true;
        _sun.DirectionalShadowMaxDistance = 140f;
        _sun.DirectionalShadowSplit1 = 0.08f;
        _sun.DirectionalShadowSplit2 = 0.22f;
        _sun.DirectionalShadowSplit3 = 0.5f;
        AddChild(_sun);

        _moon = new DirectionalLight3D();
        _moon.Name = "Moon";
        _moon.RotationDegrees = new Vector3(-58f, -140f, 0f);
        _moon.LightColor = NightMoonColor;
        _moon.LightEnergy = 0.0f;
        _moon.ShadowEnabled = false;
        AddChild(_moon);
    }

    void UpdateDayNightLighting(bool immediate = false)
    {
        if (_environment == null || _sun == null || _moon == null)
            return;

        float nightAmount = EnableDayNightCycle
            ? (GameManager.Instance?.GetNightAmount() ?? 0f)
            : 0f;
        if (immediate)
            nightAmount = Mathf.Round(nightAmount);

        _environment.BackgroundColor = DayBackground.Lerp(NightBackground, nightAmount);
        _environment.AmbientLightColor = DayAmbient.Lerp(NightAmbient, nightAmount);
        _environment.AmbientLightEnergy = Mathf.Lerp(1.15f, 0.42f, nightAmount);
        _environment.FogLightColor = DayFog.Lerp(NightFog, nightAmount);
        _environment.FogDensity = Mathf.Lerp(0.0016f, 0.0044f, nightAmount);
        _environment.GlowIntensity = Mathf.Lerp(0.35f, 0.85f, nightAmount);

        _sun.LightColor = DaySunColor.Lerp(new Color(0.42f, 0.50f, 0.66f, 1f), nightAmount);
        _sun.LightEnergy = Mathf.Lerp(1.45f, 0.12f, nightAmount);
        _sun.RotationDegrees = new Vector3(
            Mathf.Lerp(-43f, -18f, nightAmount),
            Mathf.Lerp(32f, 12f, nightAmount),
            0f
        );

        _moon.LightEnergy = Mathf.Lerp(0.0f, 0.5f, nightAmount);
        _moon.LightColor = NightMoonColor;
    }

    /// <summary>
    /// Adds trimesh collision to imported map meshes (physics «коллайдер» под ландшафт). Deferred so transforms are final.
    /// </summary>
    void SetupTerrainCollisionFromMapModel()
    {
        var mapRoot = GetParent()?.GetNodeOrNull<Node3D>("MapModel");
        if (mapRoot == null)
        {
            GD.PushWarning("MapManager: MapModel not found; terrain collision skipped.");
            return;
        }

        int built = 0;
        AddTrimeshCollisionRecursive(mapRoot, ref built);
        if (built > 0)
            GD.Print($"MapManager: terrain collision built for {built} mesh surface(s).");

        if (BakeNavigationFromMapGeometry)
            CallDeferred(nameof(BakeNavigationFromMapGeometryIfEnabled));
    }

    void BakeNavigationFromMapGeometryIfEnabled()
    {
        if (!BakeNavigationFromMapGeometry || _navRegion == null)
            return;

        var mapRoot = GetParent()?.GetNodeOrNull<Node3D>("MapModel");
        if (mapRoot == null)
        {
            GD.PushWarning("MapManager: MapModel missing; nav mesh bake skipped.");
            return;
        }

        // Match hero nav agent (~1.2 radius, ~3.6 height) so baked corridors don’t clip the capsule
        var navMesh = new NavigationMesh
        {
            AgentRadius = 1.25f,
            AgentHeight = 3.6f,
            CellSize = 0.28f,
            CellHeight = 0.18f,
            AgentMaxSlope = Mathf.DegToRad(55f),
            RegionMinSize = 1.5f,
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders
        };

        var sourceGeometry = new NavigationMeshSourceGeometryData3D();
        NavigationMeshGenerator.ParseSourceGeometryData(navMesh, sourceGeometry, mapRoot);
        NavigationMeshGenerator.BakeFromSourceGeometryData(navMesh, sourceGeometry);
        _navRegion.NavigationMesh = navMesh;
        GD.Print("MapManager: navigation mesh baked from map collision geometry.");
    }

    void AddTrimeshCollisionRecursive(Node node, ref int built)
    {
        foreach (Node child in node.GetChildren())
            AddTrimeshCollisionRecursive(child, ref built);

        if (node is not MeshInstance3D mesh || mesh.Mesh == null)
            return;
        if (mesh.Mesh.GetSurfaceCount() < 1)
            return;
        if (ShouldSkipCollisionMesh(mesh))
            return;

        mesh.CreateTrimeshCollision();
        built++;
    }

    /// <summary>Skip non-solid decorative meshes (grass, sky etc.); do not skip generic &quot;collision&quot; terrain names.</summary>
    bool ShouldSkipCollisionMesh(MeshInstance3D meshInstance)
    {
        foreach (string keyword in NonBlockingCollisionKeywords)
        {
            if (!string.IsNullOrWhiteSpace(keyword) && MapMeshKeyword(meshInstance, keyword))
                return true;
        }

        return false;
    }

    static bool MapMeshKeyword(MeshInstance3D meshInstance, string keyword)
    {
        if (meshInstance.Name.ToString().Contains(keyword, StringComparison.OrdinalIgnoreCase))
            return true;

        if (meshInstance.Mesh?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
            return true;

        if (meshInstance.MaterialOverride?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
            return true;

        for (int i = 0; i < meshInstance.Mesh!.GetSurfaceCount(); i++)
        {
            var material = meshInstance.GetActiveMaterial(i);
            if (material?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
                return true;
        }

        return false;
    }
}
