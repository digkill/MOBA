using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AetherSurge.Core;

public partial class GameManager : Node
{
    public static GameManager? Instance { get; private set; }
    const string HeroSelectScenePath = "res://scenes/HeroSelect.tscn";
    const string GameScenePath = "res://scenes/Game.tscn";
    const string MainMenuScenePath = "res://scenes/MainMenu.tscn";

    /// <summary>World positions for Radiant/Dire fountain spawns. Updated from scene markers (e.g. RadiantSpawn/DireSpawn) when present.</summary>
    public Vector3 RadiantSpawnPosition { get; set; } = GameConfig.RadiantFountain;
    public Vector3 DireSpawnPosition { get; set; } = GameConfig.DireFountain;
    public string SelectedHeroId { get; private set; } = "";

    public Vector3 GetSpawnPosition(Team team) => team switch
    {
        Team.Radiant => RadiantSpawnPosition,
        Team.Dire => DireSpawnPosition,
        _ => Vector3.Zero
    };

    public GamePhase CurrentPhase { get; private set; } = GamePhase.MainMenu;
    public double GameTime { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsMobile { get; private set; }
    public bool IsNight { get; private set; }

    readonly List<CombatEntity> _entities = new();
    readonly Dictionary<Team, int> _kills = new() { { Team.Radiant, 0 }, { Team.Dire, 0 } };
    readonly Dictionary<Team, float> _teamGold = new() { { Team.Radiant, 0 }, { Team.Dire, 0 } };

    [Signal] public delegate void GamePhaseChangedEventHandler(int phase);
    [Signal] public delegate void GameOverEventHandler(int winningTeam);
    [Signal] public delegate void KillScoredEventHandler(int team, int kills);
    [Signal] public delegate void DayNightChangedEventHandler(bool isNight);

    public override void _Ready()
    {
        Instance = this;
        string platformName = OS.GetName();
        bool handheldPlatform = platformName == "Android" || platformName == "iOS";
        bool mobileWeb = OS.HasFeature("web_android") || OS.HasFeature("web_ios");
        IsMobile = handheldPlatform || mobileWeb;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double delta)
    {
        if (CurrentPhase == GamePhase.Playing && !IsPaused)
        {
            GameTime += delta;
            UpdateDayNightState();
        }
    }

    public void SetPhase(GamePhase phase)
    {
        CurrentPhase = phase;
        EmitSignal(SignalName.GamePhaseChanged, (int)phase);
    }

    public void RegisterEntity(CombatEntity entity)
    {
        if (!_entities.Contains(entity))
        {
            _entities.Add(entity);
            entity.Died += OnEntityDied;
        }
    }

    public void UnregisterEntity(CombatEntity entity)
    {
        entity.Died -= OnEntityDied;
        _entities.Remove(entity);
    }

    void OnEntityDied(CombatEntity entity)
    {
        // Could add kill tracking, bounty distribution, etc.
    }

    public void ScoreKill(Team team)
    {
        if (_kills.ContainsKey(team))
        {
            _kills[team]++;
            EmitSignal(SignalName.KillScored, (int)team, _kills[team]);
        }
    }

    public int GetKills(Team team) => _kills.GetValueOrDefault(team, 0);

    public float GetNightAmount() => ComputeNightAmount(GameTime);

    public IEnumerable<CombatEntity> GetEntities() => _entities.Where(e => IsInstanceValid(e));

    public IEnumerable<CombatEntity> GetEntitiesByTeam(Team team) =>
        GetEntities().Where(e => e.Team == team && e.IsAlive);

    public CombatEntity? GetNearestEnemy(Vector3 position, Team myTeam, float maxRange = float.MaxValue)
    {
        CombatEntity? nearest = null;
        float nearestDist = maxRange;

        foreach (var entity in GetEntities())
        {
            if (!entity.IsAlive || entity.Team == myTeam || entity.Team == Team.Neutral) continue;
            float dist = position.DistanceTo(entity.GlobalPosition);
            if (dist < nearestDist)
            {
                nearestDist = dist;
                nearest = entity;
            }
        }
        return nearest;
    }

    public IEnumerable<CombatEntity> GetEnemiesInRange(Vector3 position, Team myTeam, float range)
    {
        return GetEntities().Where(e =>
            e.IsAlive && e.Team != myTeam && e.Team != Team.Neutral &&
            position.DistanceTo(e.GlobalPosition) <= range);
    }

    /// <summary>
    /// Called when a team's ancient (main base, RadiantBase / DireBase) is destroyed.
    /// Radiant base lost → Dire wins; Dire base lost → Radiant wins.
    /// </summary>
    public void AncientDestroyed(Team destroyedTeam)
    {
        var winningTeam = destroyedTeam == Team.Radiant ? Team.Dire : Team.Radiant;
        SetPhase(GamePhase.PostGame);
        EmitSignal(SignalName.GameOver, (int)winningTeam);
    }

    public void StartGame()
    {
        GameTime = 0;
        _kills[Team.Radiant] = 0;
        _kills[Team.Dire] = 0;
        IsNight = false;
        SetPhase(GamePhase.Playing);
    }

    public void SetSelectedHero(string heroId)
    {
        SelectedHeroId = heroId ?? "";
    }

    public void LoadHeroSelectScene()
    {
        SetPhase(GamePhase.HeroSelect);
        GetTree().ChangeSceneToFile(HeroSelectScenePath);
    }

    public void LoadGameScene()
    {
        SetPhase(GamePhase.PreGame);
        GetTree().ChangeSceneToFile(GameScenePath);
    }

    public void LoadMainMenu()
    {
        SetPhase(GamePhase.MainMenu);
        GetTree().ChangeSceneToFile(MainMenuScenePath);
    }

    void UpdateDayNightState()
    {
        bool nightNow = GetNightAmount() >= 0.5f;
        if (nightNow == IsNight)
            return;

        IsNight = nightNow;
        EmitSignal(SignalName.DayNightChanged, IsNight);
    }

    static float ComputeNightAmount(double gameTime)
    {
        float day = GameConfig.DayDurationSeconds;
        float night = GameConfig.NightDurationSeconds;
        float transition = GameConfig.DayNightTransitionSeconds;
        float cycleTime = Mathf.PosMod((float)gameTime, day + night);
        bool inNightSegment = cycleTime >= day;

        float segmentStart = inNightSegment ? day : 0f;
        float segmentTime = cycleTime - segmentStart;
        float target = inNightSegment ? 1f : 0f;

        if (transition <= 0f)
            return target;

        float previous = 1f - target;
        if (segmentTime < transition)
        {
            float blend = Mathf.SmoothStep(0f, 1f, segmentTime / transition);
            return Mathf.Lerp(previous, target, blend);
        }

        return target;
    }
}
