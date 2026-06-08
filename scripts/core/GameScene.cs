using Godot;
using AetherSurge.Camera;
using AetherSurge.Heroes;
using AetherSurge.Map;
using AetherSurge.UI;
using System.Linq;

namespace AetherSurge.Core;

/// <summary>
/// Root game scene with Dota 2-accurate input handling.
///
/// Desktop input:
///   Right-click              — move to point / attack-move if on enemy
///   Left-click               — select unit / deselect
///   A + Left-click           — attack-move (move to point, attack anything on the way)
///   S                        — stop
///   H                        — hold position (don't move, but attack in range)
///   Q/W/E/R                  — abilities
///   F1                       — center camera on hero
///   Middle-mouse drag        — camera grip
///   Mouse edge / Arrows      — camera pan
///   Scroll wheel             — zoom
///   B                        — toggle shop
///   Space                    — jump
/// </summary>
public partial class GameScene : Node3D
{
    const string PrimaryMapPath = "res://assets/playground/map.glb";
    const string PrimaryMapImportPath = "res://assets/playground/map.glb.import";
    const float PreGameCountdownSeconds = 10f;

    [Export] public Vector3 MapRotationDegrees { get; set; } = Vector3.Zero;
    [Export] public Vector3 MapPositionOffset { get; set; } = Vector3.Zero;
    [Export] public float MapTargetCoverage { get; set; } = 0.92f;
    [Export] public float MapScaleMultiplier { get; set; } = 1f;
    /// <summary>Which team the player controls; allies spawn at that fountain, enemies at the other.</summary>
    [Export] public Team PlayerTeam { get; set; } = Team.Radiant;
    [Export] public string PlayerHeroId { get; set; } = "";
    [Export] public string AllyHeroId { get; set; } = "";
    [Export] public string EnemyHeroId { get; set; } = "";

    GameCamera? _camera;
	HeroController? _playerHero;
	GameHUD? _hud;
	MinimapController? _minimap;
	ShopUI? _shop;
    MapManager? _mapManager;
    Node3D? _mapModel;

	// Attack-move mode: press A, then left-click target
	bool _attackMoveMode;
	// Cursor state for visual feedback
	CombatEntity? _hoveredEntity;
    CombatEntity? _selectedEntity;

    // Directional ability targeting (Dota-style: press key → show indicator → click to cast)
    int _directionalTargetingIndex = -1;
    Node3D? _directionalIndicator;
    MeshInstance3D? _directionalLine;
    CanvasLayer? _preGameOverlay;
    Label? _preGameCountdownLabel;
    Label? _preGameSubtitleLabel;
    float _preGameCountdownRemaining;
    bool _preGameActive;

	public override void _Ready()
	{
		PushSpawnMarkersToGameManager();
		SetupMap();
		SpawnPlayerHero();
		SetupCamera();
		SetupHUD();
		SetupMinimap();
		SetupShop();
        if (!BindSceneMapModel())
		    LoadGlbMap();

		BeginPreGameCountdown();
	}

	// ─────────────────── Setup ───────────────────

	void PushSpawnMarkersToGameManager()
	{
		var gm = GameManager.Instance;
		if (gm == null)
			return;

		var radiant = GetNodeOrNull<Node3D>("RadiantSpawn");
		var dire = GetNodeOrNull<Node3D>("DireSpawn");
		if (radiant != null)
			gm.RadiantSpawnPosition = radiant.GlobalPosition;
		if (dire != null)
			gm.DireSpawnPosition = dire.GlobalPosition;
	}

	void SetupMap()
	{
		_mapManager = GetNodeOrNull<MapManager>("MapManager");
		if (_mapManager == null)
		{
			_mapManager = new MapManager();
			_mapManager.Name = "MapManager";
			AddChild(_mapManager);
		}
	}

	void LoadGlbMap(Node3D? parent = null, bool assignRuntimeState = true)
	{
        parent ??= this;

		// Primary authored map used by gameplay.
		string? remappedPrimary = GetRemappedImportPath(PrimaryMapImportPath);
		ReadOnlySpan<string> mapCandidates =
		[
			PrimaryMapPath,
			remappedPrimary ?? string.Empty
		];

		foreach (var candidate in mapCandidates)
		{
			if (string.IsNullOrWhiteSpace(candidate))
				continue;
			if (!ResourceLoader.Exists(candidate))
				continue;

			if (TryInstantiateMapScene(candidate, out var inst))
			{
				inst.Name = "MapModel";
				ApplyMapImportPreset(candidate, inst);
				parent.AddChild(inst);
                if (assignRuntimeState)
				    _mapModel = inst;
				NormalizeMapModel(inst);
				return;
			}
		}

        if (assignRuntimeState)
		    CreateFallbackMap();
		GD.PushWarning($"Map: no scene loaded. Primary path: {PrimaryMapPath}");
	}

    bool BindSceneMapModel()
    {
        var sceneMap = GetNodeOrNull<Node3D>("MapModel");
        if (sceneMap == null)
            return false;

        _mapModel = sceneMap;
        ApplyMapImportPreset(PrimaryMapPath, sceneMap);
        // Do not NormalizeMapModel() here: Game.tscn already sets scale/position for map.glb. Bounds-based
        // normalization overwrites that and often pushes the mesh off-camera or scales it wrong on first frame.
        return true;
    }

	void SpawnPlayerHero()
	{
		var gm = GameManager.Instance;
		var heroesRoot = GetNodeOrNull<Node>("Heroes") ?? (Node)this;

		Vector3 radiantPos = gm?.RadiantSpawnPosition ?? GameConfig.RadiantFountain;
		Vector3 direPos = gm?.DireSpawnPosition ?? GameConfig.DireFountain;

		bool playerRadiant = PlayerTeam == Team.Radiant;
		Vector3 playerSpawn = playerRadiant ? radiantPos : direPos;
		Vector3 enemySpawn = playerRadiant ? direPos : radiantPos;
		Team allyTeam = playerRadiant ? Team.Radiant : Team.Dire;
		Team enemyTeam = playerRadiant ? Team.Dire : Team.Radiant;

		_playerHero = CreateHero(PlayerTeam, true);
		heroesRoot.AddChild(_playerHero);
		_playerHero.GlobalPosition = playerSpawn + new Vector3(5, 0, 5) + (_playerHero.Definition?.SpawnOffset ?? Vector3.Zero);
        _playerHero.CallDeferred(nameof(HeroController.SetToMaxLevel));

		for (int i = 0; i < 4; i++)
		{
			var ally = CreateHero(allyTeam, false);
			heroesRoot.AddChild(ally);
			ally.GlobalPosition = playerSpawn + new Vector3(3 + i * 3, 0, 3) + (ally.Definition?.SpawnOffset ?? Vector3.Zero);
		}
		for (int i = 0; i < 5; i++)
		{
			var enemy = CreateHero(enemyTeam, false);
			heroesRoot.AddChild(enemy);
			enemy.GlobalPosition = ResolveRadiantBaseTowerTestSpawn(i) + (enemy.Definition?.SpawnOffset ?? Vector3.Zero);
			enemy.MaxHealth = 25000f;
			enemy.CurrentHealth = enemy.MaxHealth;
		}
	}

	Vector3 ResolveRadiantBaseTowerTestSpawn(int enemyIndex)
	{
		string[] markerNames =
		{
			"TowerRadiantLeftBase",
			"TowerRadiantCenterBase",
			"TowerRadiantRightBase",
			"TowerRadiantCenterBase",
			"TowerRadiantLeftBase"
		};

		Vector3[] offsets =
		{
			new Vector3(6f, 0f, 2f),
			new Vector3(6f, 0f, -2f),
			new Vector3(6f, 0f, 2f),
			new Vector3(10f, 0f, 4f),
			new Vector3(10f, 0f, -4f)
		};

		int index = Mathf.Clamp(enemyIndex, 0, markerNames.Length - 1);
		var marker = GetNodeOrNull<Node3D>(markerNames[index]);
		if (marker != null)
			return marker.GlobalPosition + offsets[index];

		return (GetNodeOrNull<Node3D>("RadiantBase")?.GlobalPosition ?? GameConfig.RadiantAncient) + new Vector3(-12f + enemyIndex * 2f, 0f, 10f - enemyIndex * 2f);
	}

	void SetupCamera()
	{
		_camera = GetNodeOrNull<GameCamera>("GameCamera");
		if (_camera == null)
		{
			_camera = new GameCamera();
			_camera.Name = "GameCamera";
			AddChild(_camera);
		}

		if (_playerHero != null)
		{
			_camera.SetHeroTarget(_playerHero);
			var gm = GameManager.Instance;
			if (gm != null)
			{
				Vector3 playerSpawn = _playerHero.Team == Team.Radiant ? gm.RadiantSpawnPosition : gm.DireSpawnPosition;
				Vector3 enemySpawn = _playerHero.Team == Team.Radiant ? gm.DireSpawnPosition : gm.RadiantSpawnPosition;
				_camera.SetYawTowardWorldDirection(enemySpawn - playerSpawn);
			}
		}
	}

	void SetupHUD()
	{
		_hud = new GameHUD();
		_hud.Name = "HUD";
		AddChild(_hud);
		_hud.ShopRequested += () => _shop?.Toggle();
		_hud.ItemSlotRequested += OnHudItemSlotRequested;
		_hud.HeroPortraitPressed += OnHeroPortraitPressed;
		if (_playerHero != null)
			_hud.SetHero(_playerHero);
	}

	void SetupMinimap()
	{
		_minimap = new MinimapController();
		_minimap.Name = "Minimap";
		_minimap.Setup(_camera!, _playerHero);
		_minimap.Size = 214;

		if (_hud?.GetMinimapHost() is Control minimapHost)
		{
			minimapHost.AddChild(_minimap);
			_minimap.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			_minimap.OffsetLeft = 0;
			_minimap.OffsetTop = 0;
			_minimap.OffsetRight = 0;
			_minimap.OffsetBottom = 0;
		}
		else if (_hud != null)
		{
			var root = _hud.GetChild(0);
			root?.AddChild(_minimap);
			_minimap.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
			_minimap.Position = new Vector2(8, -_minimap.Size - 118);
		}

		// Tell camera to block edge-pan when mouse is over minimap
		_minimap.TreeEntered += UpdateMinimapRect;
		_minimap.Resized += UpdateMinimapRect;

		// Right-click on minimap → hero move command
		_minimap.MinimapRightClick += OnMinimapMoveCommand;
	}

	void UpdateMinimapRect()
	{
		if (_minimap != null && _camera != null)
			_camera.SetMinimapScreenRect(_minimap.GetScreenRect());
	}

	void SetupShop()
	{
		_shop = new ShopUI();
		_shop.Name = "Shop";
		if (_hud != null)
		{
			var root = _hud.GetChild(0);
			root?.AddChild(_shop);
		}
		if (_playerHero != null)
			_shop.Setup(_playerHero);
	}

	// ─────────────────── Input ───────────────────

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_playerHero == null || _camera == null) return;
        if (GameManager.Instance?.CurrentPhase != GamePhase.Playing)
            return;

        // ── Directional targeting mode: intercept clicks before normal handling ──
        if (_directionalTargetingIndex >= 0 && @event is InputEventMouseButton mbTarget && mbTarget.Pressed)
        {
            if (mbTarget.ButtonIndex == MouseButton.Left)
            {
                CommitDirectionalCast();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mbTarget.ButtonIndex == MouseButton.Right)
            {
                CancelDirectionalTargeting();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

		// ── Right-click: move / attack target ──
		if (@event is InputEventMouseButton rmb &&
			rmb.ButtonIndex == MouseButton.Right && rmb.Pressed)
		{
			HandleRightClick(rmb.Position);
			GetViewport().SetInputAsHandled();
			return;
		}

		// ── Left-click (with attack-move check) ──
		if (@event is InputEventMouseButton lmb &&
			lmb.ButtonIndex == MouseButton.Left && lmb.Pressed)
		{
			if (_attackMoveMode)
			{
				HandleAttackMoveClick(lmb.Position);
				_attackMoveMode = false;
				GetViewport().SetInputAsHandled();
				return;
			}
			HandleLeftClick(lmb.Position);
			return;
		}

		// ── Keyboard commands ──
		if (@event is InputEventKey key && key.Pressed && !key.Echo)
		{
			HandleKeyCommand(key);
		}

	}

	void HandleRightClick(Vector2 screenPos)
	{
		var enemy = FindEnemyAtScreenPosition(screenPos, 44f);
		if (enemy != null)
		{
			_playerHero!.CommandAttack(enemy);
			SpawnAttackIndicator(enemy.GlobalPosition);
			return;
		}

		var groundPos = GetCommandGroundPosition(screenPos);
		if (!groundPos.HasValue) return;

		_playerHero!.CommandMoveTo(groundPos.Value);
		SpawnMoveIndicator(groundPos.Value);
	}

	void HandleAttackMoveClick(Vector2 screenPos)
	{
		var groundPos = GetCommandGroundPosition(screenPos);
		if (!groundPos.HasValue) return;

		var enemy = FindEnemyAtScreenPosition(screenPos, 56f);
		if (enemy != null)
			_playerHero!.CommandAttack(enemy);
		else
			_playerHero!.CommandAttackMove(groundPos.Value);

		SpawnAttackMoveIndicator(groundPos.Value);
	}

	void HandleLeftClick(Vector2 screenPos)
	{
		var selected = FindEntityAtScreenPosition(screenPos, 44f);
		_selectedEntity = selected;
        _hud?.ObserveEntity(_selectedEntity ?? _playerHero);
		if (selected != null)
			GD.Print($"Selected: {selected.Name} (HP: {selected.CurrentHealth:F0}/{selected.MaxHealth:F0})");
	}

	void HandleKeyCommand(InputEventKey key)
	{
		if (key.PhysicalKeycode == Key.Space)
		{
			_playerHero?.TryJump();
			return;
		}

		if (TryHandleItemHotkey(key))
			return;

		// Attack-move mode (A then click)
		if (key.PhysicalKeycode == Key.A && !key.AltPressed)
		{
			_attackMoveMode = true;
			return;
		}

		// Stop (S)
		if (key.PhysicalKeycode == Key.S && !key.CtrlPressed)
		{
			_playerHero!.CommandStop();
			_attackMoveMode = false;
			return;
		}

		// Hold position (H)
		if (key.PhysicalKeycode == Key.H)
		{
			_playerHero!.CommandStop();
			return;
		}

		// Abilities (Q, W, E, R)
		if (key.PhysicalKeycode == Key.Q) { TryActivateAbility(0); return; }
		if (key.PhysicalKeycode == Key.W) { TryActivateAbility(1); return; }
		if (key.PhysicalKeycode == Key.E) { TryActivateAbility(2); return; }
		if (key.PhysicalKeycode == Key.R) { TryActivateAbility(3); return; }

		// Shop (B)
		if (key.PhysicalKeycode == Key.B) { _shop?.Toggle(); return; }

		// Center hero (F1) — handled by camera's _UnhandledInput
		// Scoreboard (Tab) — future feature

		// Escape cancels attack-move mode and directional targeting
		if (key.Keycode == Key.Escape)
		{
			_attackMoveMode = false;
			CancelDirectionalTargeting();
		}
	}

	bool TryHandleItemHotkey(InputEventKey key)
	{
		ItemSlot? slot = key.PhysicalKeycode switch
		{
			Key.Key1 => ItemSlot.Slot1,
			Key.Key2 => ItemSlot.Slot2,
			Key.Key3 => ItemSlot.Slot3,
			Key.Key4 => ItemSlot.Slot4,
			Key.Key5 => ItemSlot.Slot5,
			Key.Key6 => ItemSlot.Slot6,
			Key.Key7 => ItemSlot.Backpack1,
			Key.Key8 => ItemSlot.Backpack2,
			Key.Key9 => ItemSlot.Backpack3,
			Key.T => ItemSlot.TPSlot,
			Key.N => ItemSlot.NeutralSlot,
			_ => null
		};

		if (!slot.HasValue)
			return false;

		UseItemSlot(slot.Value);
		return true;
	}

	void OnHudItemSlotRequested(int slot)
	{
		UseItemSlot((ItemSlot)slot);
	}

	void OnHeroPortraitPressed()
	{
		// Dota-like: clicking your own portrait centers the camera on you
		if (_camera != null && _playerHero != null)
		{
			_camera.CenterOnHero();
		}
	}

	void UseItemSlot(ItemSlot slot)
	{
		if (_playerHero == null)
			return;

		if (_playerHero.TryUseItem(slot, out var message))
			GD.Print(message);
		else if (!string.IsNullOrWhiteSpace(message))
			GD.Print(message);
	}

	void OnMinimapMoveCommand(Vector3 worldPos)
	{
		_playerHero?.CommandMoveTo(worldPos);
		SpawnMoveIndicator(worldPos);
	}

	// ─────────────────── Helpers ───────────────────

	void CastAbility(int index)
	{
		if (_playerHero == null || _camera == null) return;

		var ability = _playerHero.GetAbility(index);
		if (ability == null) return;

		// If ability not learned yet, level it up
		if (!ability.IsLearned)
		{
			_playerHero.LevelUpAbility(index);
			return;
		}

		var mousePos = GetViewport().GetMousePosition();
		var groundPos = _camera.ScreenToGround(mousePos);
		Vector3 targetPos = groundPos ??
			_playerHero.GlobalPosition + _playerHero.Transform.Basis.Z * 10f;

		CombatEntity? targetEntity = null;
		if (ability.TargetType == AbilityTargetType.UnitTarget)
			targetEntity = FindEnemyNearPoint(targetPos, 5f);

		_playerHero.CastAbility(index, targetPos, targetEntity);
	}

	void TryActivateAbility(int index)
	{
		if (_playerHero == null) return;
		var ability = _playerHero.GetAbility(index);
		if (ability == null) return;

		if (!ability.IsLearned)
		{
			_playerHero.LevelUpAbility(index);
			return;
		}

		if (ability.TargetType == AbilityTargetType.Directional)
		{
			// Toggle off if same key pressed again
			if (_directionalTargetingIndex == index)
			{
				CancelDirectionalTargeting();
				return;
			}
			CancelDirectionalTargeting();
			BeginDirectionalTargeting(index, ability.CastRange);
		}
		else
		{
			CastAbility(index);
		}
	}

	void BeginDirectionalTargeting(int index, float castRange)
	{
		_directionalTargetingIndex = index;

		_directionalIndicator = new Node3D { Name = "DirectionalRangeRing" };
		AddChild(_directionalIndicator);

		// Range ring at hero feet
		var ringMesh = new MeshInstance3D();
		var torus = new TorusMesh
		{
			InnerRadius = castRange - 0.2f,
			OuterRadius = castRange + 0.2f,
			Rings = 64,
			RingSegments = 6
		};
		var ringMat = new StandardMaterial3D
		{
			AlbedoColor = new Color(1f, 0.45f, 0.1f, 0.45f),
			EmissionEnabled = true,
			Emission = new Color(1f, 0.45f, 0.1f),
			EmissionEnergyMultiplier = 0.6f,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha
		};
		torus.Material = ringMat;
		ringMesh.Mesh = torus;
		ringMesh.RotationDegrees = new Vector3(90f, 0f, 0f);
		_directionalIndicator.AddChild(ringMesh);

		// Direction line (BoxMesh, Z = long axis = castRange length)
		_directionalLine = new MeshInstance3D { Name = "HookDirectionLine", Mesh = new BoxMesh { Size = new Vector3(0.2f, 0.08f, castRange) } };
		_directionalLine.MaterialOverride = new StandardMaterial3D
		{
			AlbedoColor = new Color(1f, 0.45f, 0.1f, 0.7f),
			EmissionEnabled = true,
			Emission = new Color(1f, 0.45f, 0.1f),
			EmissionEnergyMultiplier = 1.4f,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			NoDepthTest = true
		};
		AddChild(_directionalLine);

		UpdateDirectionalIndicator();
	}

	void UpdateDirectionalIndicator()
	{
		if (_playerHero == null || _camera == null || _directionalIndicator == null || _directionalLine == null)
			return;

		Vector3 heroPos = _playerHero.GlobalPosition + Vector3.Up * 0.1f;
		_directionalIndicator.GlobalPosition = heroPos;

		var mousePos = GetViewport().GetMousePosition();
		var groundPos = _camera.ScreenToGround(mousePos);
		if (groundPos == null) return;

		Vector3 toMouse = groundPos.Value - _playerHero.GlobalPosition;
		toMouse.Y = 0f;
		if (toMouse.LengthSquared() < 0.001f) return;
		Vector3 dir = toMouse.Normalized();

		float castRange = _playerHero.GetAbility(_directionalTargetingIndex)?.CastRange ?? 10f;

		// Box centered at midpoint, LookAt endpoint so -Z faces cast direction
		Vector3 center = heroPos + dir * (castRange * 0.5f);
		Vector3 endpoint = heroPos + dir * castRange;
		_directionalLine.GlobalPosition = center;
		if (!center.IsEqualApprox(endpoint))
			_directionalLine.LookAt(endpoint, Vector3.Up);
	}

	void CommitDirectionalCast()
	{
		if (_playerHero == null || _camera == null || _directionalTargetingIndex < 0) return;

		int index = _directionalTargetingIndex;
		CancelDirectionalTargeting();

		var mousePos = GetViewport().GetMousePosition();
		var groundPos = _camera.ScreenToGround(mousePos);
		Vector3 targetPos = groundPos ?? _playerHero.GlobalPosition + _playerHero.Transform.Basis.Z * 10f;

		_playerHero.CastAbility(index, targetPos, null);
	}

	void CancelDirectionalTargeting()
	{
		_directionalTargetingIndex = -1;
		if (_directionalIndicator != null && IsInstanceValid(_directionalIndicator))
			_directionalIndicator.QueueFree();
		if (_directionalLine != null && IsInstanceValid(_directionalLine))
			_directionalLine.QueueFree();
		_directionalIndicator = null;
		_directionalLine = null;
	}

	CombatEntity? FindEnemyNearPoint(Vector3 point, float radius)
	{
		return GameManager.Instance?.GetNearestEnemy(point, _playerHero!.Team, radius);
	}

	CombatEntity? FindEnemyAtScreenPosition(Vector2 screenPos, float pixelRadius)
	{
		if (_playerHero == null) return null;

		CombatEntity? best = null;
		float bestDistSq = pixelRadius * pixelRadius;
		foreach (var entity in GameManager.Instance?.GetEntities() ?? Enumerable.Empty<CombatEntity>())
		{
			if (!entity.IsAlive || entity.Team == _playerHero.Team)
				continue;

			if (!TryGetEntityScreenPosition(entity, out var entityScreenPos))
				continue;

			float distSq = screenPos.DistanceSquaredTo(entityScreenPos);
			if (distSq > bestDistSq)
				continue;

			bestDistSq = distSq;
			best = entity;
		}

		return best;
	}

	CombatEntity? FindEntityAtScreenPosition(Vector2 screenPos, float pixelRadius)
	{
		CombatEntity? best = null;
		float bestDistSq = pixelRadius * pixelRadius;
		foreach (var entity in GameManager.Instance?.GetEntities() ?? Enumerable.Empty<CombatEntity>())
		{
			if (!entity.IsAlive)
				continue;

			if (!TryGetEntityScreenPosition(entity, out var entityScreenPos))
				continue;

			float distSq = screenPos.DistanceSquaredTo(entityScreenPos);
			if (distSq > bestDistSq)
				continue;

			bestDistSq = distSq;
			best = entity;
		}

		return best;
	}

	bool TryGetEntityScreenPosition(CombatEntity entity, out Vector2 screenPos)
	{
		screenPos = Vector2.Zero;
		if (_camera == null)
			return false;

		Vector3 aimPoint = entity.GlobalPosition + Vector3.Up * 1.25f;
		if (_camera.IsPositionBehind(aimPoint))
			return false;

		screenPos = _camera.UnprojectPosition(aimPoint);
		return true;
	}

	Vector3? GetCommandGroundPosition(Vector2 screenPos)
	{
		return _camera?.ScreenToGround(screenPos);
	}

	// ─────────────────── Visual indicators ───────────────────

	void SpawnMoveIndicator(Vector3 position)
	{
		SpawnGroundRing(position, new Color(0.15f, 0.85f, 0.2f, 0.7f), 0.5f);
	}

	void SpawnAttackIndicator(Vector3 position)
	{
		SpawnGroundRing(position, new Color(0.9f, 0.15f, 0.15f, 0.8f), 0.6f);
	}

	void SpawnAttackMoveIndicator(Vector3 position)
	{
		SpawnGroundRing(position, new Color(0.9f, 0.6f, 0.1f, 0.7f), 0.55f);
	}

	void SpawnGroundRing(Vector3 position, Color color, float duration)
	{
		var indicator = new MeshInstance3D();
		var mesh = new TorusMesh();
		mesh.InnerRadius = 0.2f;
		mesh.OuterRadius = 0.5f;
		var mat = new StandardMaterial3D();
		mat.AlbedoColor = color;
		mat.Emission = new Color(color.R, color.G, color.B, 1);
		mat.EmissionEnabled = true;
		mat.EmissionEnergyMultiplier = 1.5f;
		mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
		mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		mesh.Material = mat;
		indicator.Mesh = mesh;
		indicator.Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);

		AddChild(indicator);
		indicator.GlobalPosition = position + Vector3.Up * 0.1f;

		var tween = GetTree().CreateTween();
		tween.TweenProperty(indicator, "scale", Vector3.One * 1.8f, duration)
			.From(Vector3.One * 0.3f)
			.SetEase(Tween.EaseType.Out)
			.SetTrans(Tween.TransitionType.Cubic);
		tween.Parallel().TweenProperty(mat, "albedo_color:a", 0f, duration);
		tween.TweenCallback(Callable.From(() => indicator.QueueFree()));
	}

	// ─────────────────── Hero factory ───────────────────

	HeroController CreateHero(Team team, bool isPlayer)
	{
		string requestedHeroId = ResolveRequestedHeroId(team, isPlayer);
		var definition = HeroRegistry.GetOrFallback(
			requestedHeroId,
			preferPlayerDefault: isPlayer);
		return CreateHeroFromDefinition(definition, team, isPlayer);
	}

	string ResolveRequestedHeroId(Team team, bool isPlayer)
	{
		if (isPlayer)
		{
			if (!string.IsNullOrWhiteSpace(PlayerHeroId))
				return PlayerHeroId;

			if (!string.IsNullOrWhiteSpace(GameManager.Instance?.SelectedHeroId))
				return GameManager.Instance!.SelectedHeroId;

			return HeroRegistry.DefaultPlayerHeroId;
		}

		string configured = team == PlayerTeam ? AllyHeroId : EnemyHeroId;
		if (!string.IsNullOrWhiteSpace(configured))
			return configured;

		var availableHeroes = HeroRegistry.GetAll().ToArray();
		if (availableHeroes.Length == 0)
			return "";

		string playerHeroId = !string.IsNullOrWhiteSpace(GameManager.Instance?.SelectedHeroId)
			? GameManager.Instance!.SelectedHeroId
			: HeroRegistry.DefaultPlayerHeroId;
		var pool = availableHeroes.Where(hero => !hero.HeroId.Equals(playerHeroId, System.StringComparison.OrdinalIgnoreCase)).ToArray();
		if (pool.Length == 0)
			pool = availableHeroes;

		return pool[(int)(GD.Randi() % (uint)pool.Length)].HeroId;
	}

	void BeginPreGameCountdown()
	{
		_preGameActive = true;
		_preGameCountdownRemaining = PreGameCountdownSeconds;
		BuildPreGameOverlay();
		UpdatePreGameOverlay();
		GameManager.Instance?.SetPhase(GamePhase.PreGame);
	}

	void BuildPreGameOverlay()
	{
		_preGameOverlay = new CanvasLayer();
		_preGameOverlay.Name = "PreGameOverlay";
		AddChild(_preGameOverlay);

		var root = new Control();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_preGameOverlay.AddChild(root);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.AddChild(center);

		var panel = new PanelContainer();
		panel.CustomMinimumSize = new Vector2(420, 160);
		var style = new StyleBoxFlat
		{
			BgColor = new Color(0.05f, 0.06f, 0.08f, 0.86f),
			CornerRadiusTopLeft = 18,
			CornerRadiusTopRight = 18,
			CornerRadiusBottomLeft = 18,
			CornerRadiusBottomRight = 18,
			ContentMarginLeft = 28,
			ContentMarginTop = 22,
			ContentMarginRight = 28,
			ContentMarginBottom = 22,
			BorderWidthLeft = 1,
			BorderWidthTop = 1,
			BorderWidthRight = 1,
			BorderWidthBottom = 1,
			BorderColor = new Color(0.86f, 0.66f, 0.28f, 0.72f)
		};
		panel.AddThemeStyleboxOverride("panel", style);
		center.AddChild(panel);

		var box = new VBoxContainer();
		box.Alignment = BoxContainer.AlignmentMode.Center;
		box.AddThemeConstantOverride("separation", 8);
		panel.AddChild(box);

		_preGameCountdownLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_preGameCountdownLabel.AddThemeFontSizeOverride("font_size", 52);
		_preGameCountdownLabel.AddThemeColorOverride("font_color", Colors.White);
		box.AddChild(_preGameCountdownLabel);

		_preGameSubtitleLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_preGameSubtitleLabel.AddThemeFontSizeOverride("font_size", 18);
		_preGameSubtitleLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.90f, 0.96f, 1f));
		box.AddChild(_preGameSubtitleLabel);
	}

	void UpdatePreGameOverlay()
	{
		if (_preGameCountdownLabel != null)
			_preGameCountdownLabel.Text = Mathf.CeilToInt(_preGameCountdownRemaining).ToString();
		if (_preGameSubtitleLabel != null)
			_preGameSubtitleLabel.Text = "Prepare for battle. The match opens when the countdown reaches zero.";
	}

	public override void _Process(double delta)
	{
		if (_directionalTargetingIndex >= 0)
			UpdateDirectionalIndicator();

		if (!_preGameActive)
			return;

		_preGameCountdownRemaining = Mathf.Max(0f, _preGameCountdownRemaining - (float)delta);
		UpdatePreGameOverlay();
		if (_preGameCountdownRemaining > 0f)
			return;

		_preGameActive = false;
		if (_preGameOverlay != null && IsInstanceValid(_preGameOverlay))
			_preGameOverlay.QueueFree();
		GameManager.Instance?.StartGame();
	}

	HeroController CreateHeroFromDefinition(HeroDefinition def, Team team, bool isPlayer)
	{
		var hero = new HeroController();
		hero.Name = isPlayer ? "PlayerHero" : $"AI_{team}_{GD.Randi() % 1000}";
		hero.Team = team;
		hero.IsPlayerControlled = isPlayer;
		hero.Definition = def;
		hero.Data = def.ToHeroData();

		// Collision
		var collision = new CollisionShape3D();
		var shape = new CapsuleShape3D();
		shape.Radius = def.CollisionRadius;
		shape.Height = def.CollisionHeight;
		collision.Shape = shape;
		collision.Position = new Vector3(0, def.CollisionHeight * 0.5f, 0);
		hero.AddChild(collision);

		// Team indicator ring at feet (sized to collision)
		var ring = new MeshInstance3D();
		var torusMesh = new TorusMesh();
		torusMesh.InnerRadius = def.CollisionRadius * 1.18f;
		torusMesh.OuterRadius = def.CollisionRadius * 1.28f;
		var ringMat = new StandardMaterial3D();
		ringMat.AlbedoColor = team == Team.Radiant
			? new Color(0, 1, 0.3f, 0.6f)
			: new Color(1, 0.1f, 0.1f, 0.6f);
		ringMat.Emission = ringMat.AlbedoColor;
		ringMat.EmissionEnabled = true;
		ringMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		ringMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
		torusMesh.Material = ringMat;
		ring.Mesh = torusMesh;
		ring.Position = new Vector3(0, 0.05f, 0);
		if (isPlayer) ring.Scale = new Vector3(1.3f, 1.3f, 1.3f);
		hero.AddChild(ring);

		// Navigation — wider acceptance + player without RVO avoids “frozen” safe-velocity near walls
		var nav = new NavigationAgent3D();
		nav.Name = "NavigationAgent3D";
		nav.PathDesiredDistance = Mathf.Max(1.0f, def.CollisionRadius * 1.1f);
		nav.TargetDesiredDistance = Mathf.Max(1.35f, def.CollisionRadius * 1.35f);
		nav.PathMaxDistance = 6f;
		nav.AvoidanceEnabled = !isPlayer;
		nav.Radius = def.CollisionRadius * 1.2f;
		nav.TimeHorizonAgents = 0.45f;
		nav.NeighborDistance = 10f;
		hero.AddChild(nav);

		// Abilities — Gorrak's kit
		var abilities = new Node();
		abilities.Name = "Abilities";
		hero.AddChild(abilities);
        HeroAbilityFactory.AttachAbilities(abilities, def);

		// Health bar (above scaled model)
		var healthBar = new HealthBar3D();
		healthBar.Name = "HealthBar";
		healthBar.Offset = new Vector3(0, def.CollisionHeight + 1.2f, 0);
		healthBar.BarWidth = 4f;
		healthBar.BarHeight = 0.4f;
		hero.AddChild(healthBar);
		hero.Ready += () => healthBar.Setup(hero);

		return hero;
	}

    void NormalizeMapModel(Node3D mapRoot)
    {
        if (!TryGetHierarchyBounds(mapRoot, out var bounds))
        {
            GD.PushWarning("Map: imported scene has no mesh bounds; leaving original transform.");
			return;
		}

        float horizontalSize = Mathf.Max(bounds.Size.X, bounds.Size.Z);
        if (horizontalSize <= Mathf.Epsilon)
            return;

        float targetSize = GameConfig.MapSize * MapTargetCoverage;
        float scaleFactor = targetSize / horizontalSize * MapScaleMultiplier;
        Vector3 center = bounds.Position + bounds.Size * 0.5f;

        mapRoot.Scale = Vector3.One * scaleFactor;
        mapRoot.Position = new Vector3(
            -center.X * scaleFactor,
            -bounds.Position.Y * scaleFactor,
            -center.Z * scaleFactor
        ) + MapPositionOffset;
	}

	bool TryGetHierarchyBounds(Node node, out Aabb bounds)
	{
		bool hasBounds = false;
		bounds = default;
		CollectHierarchyBounds(node, ref hasBounds, ref bounds);
		return hasBounds;
	}

	void CollectHierarchyBounds(Node node, ref bool hasBounds, ref Aabb bounds)
	{
		if (node is MeshInstance3D meshInstance && meshInstance.Mesh != null)
		{
			if (!ShouldUseMapMeshForBounds(meshInstance))
				return;

			var worldBounds = TransformAabb(meshInstance.GlobalTransform, meshInstance.GetAabb());
			if (worldBounds.Size.LengthSquared() > 0)
			{
				bounds = hasBounds ? bounds.Merge(worldBounds) : worldBounds;
				hasBounds = true;
			}
		}

		foreach (Node child in node.GetChildren())
			CollectHierarchyBounds(child, ref hasBounds, ref bounds);
	}

	static Aabb TransformAabb(Transform3D transform, Aabb localBounds)
	{
		Vector3[] corners =
		[
			localBounds.Position,
			localBounds.Position + new Vector3(localBounds.Size.X, 0, 0),
			localBounds.Position + new Vector3(0, localBounds.Size.Y, 0),
			localBounds.Position + new Vector3(0, 0, localBounds.Size.Z),
			localBounds.Position + new Vector3(localBounds.Size.X, localBounds.Size.Y, 0),
			localBounds.Position + new Vector3(localBounds.Size.X, 0, localBounds.Size.Z),
			localBounds.Position + new Vector3(0, localBounds.Size.Y, localBounds.Size.Z),
			localBounds.Position + localBounds.Size
		];

		Vector3 first = transform * corners[0];
		Vector3 min = first;
		Vector3 max = first;

		for (int i = 1; i < corners.Length; i++)
		{
			Vector3 point = transform * corners[i];
			min = min.Min(point);
			max = max.Max(point);
		}

		return new Aabb(min, max - min);
	}

	void CreateFallbackMap()
	{
	}

	static string? GetRemappedImportPath(string importConfigPath)
	{
		if (!Godot.FileAccess.FileExists(importConfigPath))
			return null;

		var config = new ConfigFile();
		var err = config.Load(importConfigPath);
		if (err != Error.Ok)
			return null;

		return config.GetValue("remap", "path", string.Empty).AsString();
	}

	bool TryInstantiateMapScene(string resourcePath, out Node3D mapRoot)
	{
		mapRoot = null!;

		var resource = ResourceLoader.Load(resourcePath);
		if (resource == null)
		{
			GD.PushWarning($"Map: resource load returned null: {resourcePath}");
			return false;
		}

		if (resource is not PackedScene scene)
		{
			GD.PushWarning($"Map: expected PackedScene, got {resource.GetClass()} for {resourcePath}");
			return false;
		}

		var instance = scene.Instantiate();
		if (instance is Node3D node3D)
		{
			CleanupImportedMap(node3D);
			mapRoot = node3D;
			return true;
		}

		GD.PushWarning($"Map: instantiated root is {instance.GetClass()}, expected Node3D: {resourcePath}");
		instance.QueueFree();
		return false;
	}

	void CleanupImportedMap(Node node)
	{
		foreach (Node child in node.GetChildren())
			CleanupImportedMap(child);

		if (node is MeshInstance3D meshInstance && ShouldCullImportedMapMesh(meshInstance))
			meshInstance.QueueFree();
	}

	static bool ShouldCullImportedMapMesh(MeshInstance3D meshInstance)
	{
		// Do not match generic "collision" — many GLBs name ground/terrain that way; culling would remove the whole map.
		return HasMapMeshKeyword(meshInstance, "sky") ||
			   HasMapMeshKeyword(meshInstance, "skybox") ||
			   HasMapMeshKeyword(meshInstance, "camera");
	}

	static bool ShouldUseMapMeshForBounds(MeshInstance3D meshInstance)
	{
		return !ShouldCullImportedMapMesh(meshInstance);
	}

	static bool HasMapMeshKeyword(MeshInstance3D meshInstance, string keyword)
	{
		if (meshInstance.Name.ToString().Contains(keyword, StringComparison.OrdinalIgnoreCase))
			return true;

		if (meshInstance.Mesh?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
			return true;

		if (meshInstance.MaterialOverride?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
			return true;

		if (meshInstance.Mesh == null)
			return false;

		for (int i = 0; i < meshInstance.Mesh.GetSurfaceCount(); i++)
		{
			var material = meshInstance.GetActiveMaterial(i);
			if (material?.ResourceName.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)
				return true;
		}

		return false;
	}

    void ApplyMapImportPreset(string resourcePath, Node3D mapRoot)
    {
        if (resourcePath == PrimaryMapPath || resourcePath.EndsWith("/map.glb", StringComparison.OrdinalIgnoreCase))
        {
            // This GLB comes from a Sketchfab-style export chain and arrives rotated upright.
            mapRoot.RotationDegrees = MapRotationDegrees;
        }
    }

}
