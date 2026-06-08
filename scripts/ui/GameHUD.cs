using Godot;
using System.Collections.Generic;
using System.Text;
using AetherSurge.Core;
using AetherSurge.Heroes;
using AetherSurge.Structures;

namespace AetherSurge.UI;

/// <summary>
/// Dota 2-style gameplay HUD (compact bottom bar).
/// Layout: [Minimap] [Portrait + thin HP/MP] [Abilities QWER + DF] [Inventory 6 + backpack].
/// Verbose stats moved to on-demand portrait details. Mobile uses separate compact layout.
/// </summary>
public partial class GameHUD : CanvasLayer
{
	HeroController? _hero;
	CombatEntity? _observedEntity;
	Control? _root;
	Control? _minimapHost;
	Label? _goldLabel;
	Label? _clockLabel;
	Label? _dayNightLabel;
	Label? _killsLabel;
	Label? _levelLabel;
	Label? _heroNameLabel;
	Label? _heroTitleLabel;
	Label? _hpText;
	Label? _mpText;
	HBoxContainer? _overlayStatusEffectsRow;
	HBoxContainer? _buffEffectsRow;
	HBoxContainer? _debuffEffectsRow;
	Label? _kdaLabel;
	Label? _strengthLabel;
	Label? _agilityLabel;
	Label? _intelligenceLabel;
	ProgressBar? _hpBar;
	ProgressBar? _mpBar;
	ProgressBar? _xpBar;
	TextureRect? _portraitTexture;
	Label? _portraitFallbackLabel;
	Label? _portraitLevelBadge;
	SubViewport? _portraitViewport;
	Node3D? _portraitSceneRoot;
	Camera3D? _portraitCamera;
	DirectionalLight3D? _portraitKeyLight;
	Node3D? _portraitModelRoot;
	string _portraitModelKey = "";
	float _portraitSpinAngle;
	Label? _skillPointsLabel;
	readonly Button[] _abilityButtons = new Button[6];
	readonly Label[] _abilityCooldowns = new Label[6];
	readonly Label[] _abilityNameLabels = new Label[6];
	readonly Label[] _skillNameLabels = new Label[4];
	readonly TextureRect[] _abilityIcons = new TextureRect[6];
	readonly RadialCooldownOverlay[] _abilityCooldownOverlays = new RadialCooldownOverlay[6];
	readonly Label[] _abilityCooldownOverlayLabels = new Label[6];
	readonly PanelContainer[] _abilityFrames = new PanelContainer[6];
	readonly Button[] _skillLearnButtons = new Button[4];
	readonly Label[] _skillLevelLabels = new Label[4];
	readonly TextureRect[] _skillIcons = new TextureRect[4];
	readonly Dictionary<ItemSlot, Label> _itemSlotLabels = new();
	readonly Dictionary<ItemSlot, Label> _itemSlotMetaLabels = new();
	readonly Dictionary<ItemSlot, PanelContainer> _itemSlotPanels = new();
	readonly Dictionary<ItemSlot, TextureRect> _itemSlotIcons = new();
	readonly Dictionary<ItemSlot, RadialCooldownOverlay> _itemCooldownOverlays = new();
	readonly Dictionary<ItemSlot, Label> _itemCooldownLabels = new();
	Label? _respawnLabel;
	Control? _mobileControls;
	string _statusEffectsSignature = "";

	Panel? _gameOverPanel;
	Label? _gameOverLabel;

	// Dota 2-style compact HUD dimensions (desktop)
	const int BottomHudHeight = 168;   // slightly raised (less height) so more gameplay area is visible
	const int MinimapFrameSize = 196;
	const int PortraitFrameSize = 82;
	const int AbilityTileSize = 62;
	const int ItemSlotSize = 48;
	const int BackpackSlotSize = 34;

	[Signal] public delegate void ShopRequestedEventHandler();
	[Signal] public delegate void ItemSlotRequestedEventHandler(int slot);
	[Signal] public delegate void HeroPortraitPressedEventHandler();

	public override void _Ready()
	{
		BuildHUD();
	}

	public void SetHero(HeroController hero)
	{
		_hero = hero;
		_hero.HealthChanged += OnHealthChanged;
		_hero.ManaChanged += OnManaChanged;
		_hero.GoldChanged += OnGoldChanged;
		_hero.LevelUp += OnLevelUp;
		_hero.XpChanged += OnXpChanged;
		_hero.RespawnTimer += OnRespawnTimer;
		_hero.InventoryChanged += OnInventoryChanged;

		OnHealthChanged(_hero.CurrentHealth, _hero.MaxHealth);
		OnManaChanged(_hero.CurrentMana, _hero.MaxMana);
		OnGoldChanged(_hero.Gold);
		ObserveEntity(hero);
		UpdateLevel();
		UpdateHeroStats();
		UpdateInventoryView();

		if (GameManager.Instance != null)
		{
			GameManager.Instance.GameOver += OnGameOver;
			GameManager.Instance.KillScored += OnKillScored;
		}
	}

	public void ObserveEntity(CombatEntity? entity)
	{
		_observedEntity = entity ?? _hero;
		UpdateHeroIdentity();
		UpdateObservedVitals();
		UpdateObservedStatusEffects();
		UpdateHeroStats();
	}

	public Control? GetMinimapHost() => _minimapHost;

	public override void _Process(double delta)
	{
		if (_observedEntity == null || !IsInstanceValid(_observedEntity) || !_observedEntity.IsAlive)
			_observedEntity = _hero;

		UpdateClock();
		UpdateObservedVitals();
		UpdateObservedStatusEffects();
		UpdateAbilityCooldowns();
		UpdateHeroStats();
		UpdateInventoryView();
	}

	void BuildHUD()
	{
		bool isMobilePlatform = GameManager.Instance?.IsMobile ?? false;
		float viewportWidth = GetViewport().GetVisibleRect().Size.X;
		bool useCompactHud = isMobilePlatform && viewportWidth < 1400f;

		_root = new Control();
		_root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild(_root);

		BuildTopBar(_root);

		if (useCompactHud)
			BuildMobileBottomPanel(_root);
		else
			BuildDesktopBottomPanel(_root);

		BuildRespawnOverlay(_root);
		BuildGameOverOverlay(_root);

		if (useCompactHud)
			BuildMobileControls(_root);
	}

	void BuildTopBar(Control root)
	{
		var panel = new PanelContainer();
		panel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
		panel.CustomMinimumSize = new Vector2(0, 30);
		panel.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.06f, 0.065f, 0.08f, 0.88f),
			new Color(0.28f, 0.24f, 0.16f, 0.50f),
			0, 0, 0, 0,
			1, 0, 1, 0,
			0, 0, 0, 0));
		root.AddChild(panel);

		var bar = new HBoxContainer();
		bar.Alignment = BoxContainer.AlignmentMode.Center;
		bar.AddThemeConstantOverride("separation", 14);
		panel.AddChild(bar);

		var radiantKills = CreateHeaderTeamLabel("Radiant 0", new Color(0.28f, 0.92f, 0.42f));
		bar.AddChild(radiantKills);
		bar.AddChild(CreateFlexibleSpacer());

		_clockLabel = CreateHeaderStatLabel("00:00", 18, Colors.White);
		bar.AddChild(_clockLabel);

		_dayNightLabel = CreateHeaderStatLabel("DAY", 12, new Color(1f, 0.88f, 0.42f));
		bar.AddChild(_dayNightLabel);

		bar.AddChild(CreateFlexibleSpacer());

		_killsLabel = CreateHeaderStatLabel("0 - 0", 18, Colors.White);
		bar.AddChild(_killsLabel);

		bar.AddChild(CreateFlexibleSpacer());

		var direKills = CreateHeaderTeamLabel("Dire 0", new Color(0.96f, 0.36f, 0.36f));
		bar.AddChild(direKills);

		var hint = CreateLabel("  TAB scoreboard", 9, new Color(0.45f, 0.45f, 0.42f));
		bar.AddChild(hint);
	}

	void BuildDesktopBottomPanel(Control root)
	{
		var bottom = new MarginContainer();
		bottom.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
		bottom.OffsetTop = -BottomHudHeight;
		bottom.AddThemeConstantOverride("margin_left", 8);
		bottom.AddThemeConstantOverride("margin_right", 8);
		bottom.AddThemeConstantOverride("margin_bottom", 4);   // raised a bit
		root.AddChild(bottom);

		var shell = new PanelContainer();
		shell.CustomMinimumSize = new Vector2(0, BottomHudHeight - 8);
		shell.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.09f, 0.095f, 0.11f, 0.94f),
			new Color(0.48f, 0.40f, 0.22f, 0.62f),
			6, 6, 6, 6,
			1, 1, 1, 1,
			6, 6, 6, 6));
		bottom.AddChild(shell);

		var layout = new HBoxContainer();
		layout.AddThemeConstantOverride("separation", 6);
		shell.AddChild(layout);

		BuildMinimapWingCompact(layout);

		// Small spacer so the portrait + stats block is shifted a bit to the right from the minimap
		var minimapToPortraitSpacer = new Control();
		minimapToPortraitSpacer.CustomMinimumSize = new Vector2(16, 0);
		layout.AddChild(minimapToPortraitSpacer);

		BuildCompactPortraitWing(layout);
		BuildDotaAbilitiesHost(layout);
		BuildCompactInventoryWing(layout);
	}

	void BuildMobileBottomPanel(Control root)
	{
		var bottomPanel = new PanelContainer();
		bottomPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
		bottomPanel.CustomMinimumSize = new Vector2(0, 130);
		bottomPanel.OffsetTop = -130;
		bottomPanel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.05f, 0.05f, 0.08f, 0.88f),
			new Color(0.22f, 0.30f, 0.38f, 0.50f),
			12, 12, 12, 12,
			2, 2, 2, 2,
			8, 8, 8, 8));
		root.AddChild(bottomPanel);

		var hbox = new HBoxContainer();
		hbox.AddThemeConstantOverride("separation", 12);
		bottomPanel.AddChild(hbox);

		var heroPanel = new VBoxContainer();
		heroPanel.CustomMinimumSize = new Vector2(220, 0);
		hbox.AddChild(heroPanel);

		_heroNameLabel = CreateLabel("HERO", 16, Colors.White);
		heroPanel.AddChild(_heroNameLabel);
		_levelLabel = CreateLabel("LV 1", 14, new Color(1f, 0.84f, 0.38f));
		heroPanel.AddChild(_levelLabel);

		_hpBar = CreateBar(new Color(0.18f, 0.78f, 0.25f));
		heroPanel.AddChild(_hpBar);
		_hpText = CreateLabel("HP: 0/0", 12, Colors.White);
		heroPanel.AddChild(_hpText);

		_mpBar = CreateBar(new Color(0.24f, 0.44f, 0.92f));
		heroPanel.AddChild(_mpBar);
		_mpText = CreateLabel("MP: 0/0", 12, Colors.White);
		heroPanel.AddChild(_mpText);
		BuildStatusEffectsStrip(heroPanel);

		BuildAbilityStrip(hbox, true);

		var rightBox = new VBoxContainer();
		rightBox.CustomMinimumSize = new Vector2(120, 0);
		hbox.AddChild(rightBox);

		_goldLabel = CreateLabel("Gold: 0", 16, new Color(1f, 0.86f, 0.25f));
		rightBox.AddChild(_goldLabel);
		_xpBar = CreateBar(new Color(0.60f, 0.25f, 0.88f));
		_xpBar.CustomMinimumSize = new Vector2(100, 8);
		rightBox.AddChild(_xpBar);
		_kdaLabel = CreateLabel("K/D/A: 0/0/0", 12, Colors.White);
		rightBox.AddChild(_kdaLabel);

		var shopBtn = CreateHudButton("SHOP [B]", new Vector2(100, 34), new Color(0.40f, 0.32f, 0.18f, 1f));
		shopBtn.Pressed += () => EmitSignal(SignalName.ShopRequested);
		rightBox.AddChild(shopBtn);
	}

	void BuildMinimapWingCompact(HBoxContainer layout)
	{
		var wing = new VBoxContainer();
		wing.CustomMinimumSize = new Vector2(204, 0);
		wing.AddThemeConstantOverride("separation", 4);
		layout.AddChild(wing);

		var minimapFrame = new PanelContainer();
		minimapFrame.CustomMinimumSize = new Vector2(MinimapFrameSize, MinimapFrameSize);
		minimapFrame.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.08f, 0.085f, 0.07f, 0.98f),
			new Color(0.42f, 0.36f, 0.18f, 0.70f),
			4, 4, 4, 4,
			2, 2, 2, 2,
			3, 3, 3, 3));
		wing.AddChild(minimapFrame);

		_minimapHost = new Control();
		_minimapHost.CustomMinimumSize = new Vector2(MinimapFrameSize - 6, MinimapFrameSize - 6);
		_minimapHost.MouseFilter = Control.MouseFilterEnum.Pass;
		minimapFrame.AddChild(_minimapHost);

		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", 4);
		wing.AddChild(footer);

		var mapHint = CreateLabel("LMB / RMB", 10, new Color(0.72f, 0.72f, 0.68f));
		mapHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		footer.AddChild(mapHint);

		var shopBtn = CreateHudButton("SHOP", new Vector2(52, 20), new Color(0.38f, 0.30f, 0.16f, 1f));
		shopBtn.AddThemeFontSizeOverride("font_size", 11);
		shopBtn.Pressed += () => EmitSignal(SignalName.ShopRequested);
		footer.AddChild(shopBtn);
	}

	void BuildCompactPortraitWing(HBoxContainer layout)
	{
		var wing = new VBoxContainer();
		wing.CustomMinimumSize = new Vector2(102, 0);
		wing.AddThemeConstantOverride("separation", 2);
		wing.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		layout.AddChild(wing);

		// Small hero name (was missing in previous compact version)
		_heroNameLabel = CreateLabel("", 9, new Color(0.92f, 0.90f, 0.85f));
		_heroNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
		wing.AddChild(_heroNameLabel);

		// Portrait frame
		var frame = new PanelContainer();
		frame.CustomMinimumSize = new Vector2(PortraitFrameSize, PortraitFrameSize);
		frame.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.10f, 0.105f, 0.12f, 1f),
			new Color(0.52f, 0.44f, 0.24f, 0.65f),
			4, 4, 4, 4,
			2, 2, 2, 2,
			2, 2, 2, 2));
		wing.AddChild(frame);

		var portraitBox = new Control();
		portraitBox.CustomMinimumSize = new Vector2(PortraitFrameSize - 4, PortraitFrameSize - 4);
		portraitBox.ClipContents = true;
		frame.AddChild(portraitBox);

		var bg = new ColorRect();
		bg.Color = new Color(0.14f, 0.14f, 0.16f, 1f);
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		portraitBox.AddChild(bg);

		_portraitTexture = new TextureRect();
		_portraitTexture.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_portraitTexture.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		_portraitTexture.ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional;
		_portraitTexture.Visible = false;
		portraitBox.AddChild(_portraitTexture);
		BuildLivePortraitViewport(portraitBox);

		_portraitFallbackLabel = CreateLabel("?", 30, new Color(0.92f, 0.82f, 0.55f));
		_portraitFallbackLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_portraitFallbackLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_portraitFallbackLabel.VerticalAlignment = VerticalAlignment.Center;
		portraitBox.AddChild(_portraitFallbackLabel);

		_portraitLevelBadge = CreateLabel("1", 12, Colors.White);
		_portraitLevelBadge.HorizontalAlignment = HorizontalAlignment.Center;
		_portraitLevelBadge.VerticalAlignment = VerticalAlignment.Center;
		_portraitLevelBadge.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
		_portraitLevelBadge.OffsetLeft = -24;
		_portraitLevelBadge.OffsetTop = -24;
		_portraitLevelBadge.OffsetRight = -2;
		_portraitLevelBadge.OffsetBottom = -2;
		_portraitLevelBadge.AddThemeStyleboxOverride("normal", MakePanelStyle(
			new Color(0.18f, 0.14f, 0.08f, 0.96f),
			new Color(0.88f, 0.72f, 0.28f, 0.85f),
			9, 9, 9, 9,
			1, 1, 1, 1,
			0, 0, 0, 0));
		portraitBox.AddChild(_portraitLevelBadge);

		// Clickable button for details (Dota-like: click portrait)
		var portraitBtn = new Button();
		portraitBtn.Flat = true;
		portraitBtn.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		portraitBtn.Modulate = new Color(1, 1, 1, 0f);
		portraitBtn.Pressed += () => EmitSignal(SignalName.HeroPortraitPressed);
		portraitBox.AddChild(portraitBtn);

		// HP bar + text row
		var hpRow = new HBoxContainer();
		hpRow.AddThemeConstantOverride("separation", 2);
		wing.AddChild(hpRow);

		_hpBar = CreateBar(new Color(0.20f, 0.82f, 0.28f));
		_hpBar.CustomMinimumSize = new Vector2(PortraitFrameSize - 18, 6);
		_hpBar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		hpRow.AddChild(_hpBar);

		_hpText = CreateLabel("0", 8, new Color(0.75f, 0.95f, 0.75f));
		hpRow.AddChild(_hpText);

		// MP bar + text row
		var mpRow = new HBoxContainer();
		mpRow.AddThemeConstantOverride("separation", 2);
		wing.AddChild(mpRow);

		_mpBar = CreateBar(new Color(0.22f, 0.48f, 0.92f));
		_mpBar.CustomMinimumSize = new Vector2(PortraitFrameSize - 18, 5);
		_mpBar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		mpRow.AddChild(_mpBar);

		_mpText = CreateLabel("0", 8, new Color(0.75f, 0.82f, 1f));
		mpRow.AddChild(_mpText);

		// Compact attributes (STR AGI INT) — very important for this game
		var attrRow = new HBoxContainer();
		attrRow.AddThemeConstantOverride("separation", 3);
		wing.AddChild(attrRow);

		_strengthLabel = CreateStatChipSmall("STR 0", new Color(0.85f, 0.38f, 0.32f));
		attrRow.AddChild(_strengthLabel);

		_agilityLabel = CreateStatChipSmall("AGI 0", new Color(0.28f, 0.82f, 0.45f));
		attrRow.AddChild(_agilityLabel);

		_intelligenceLabel = CreateStatChipSmall("INT 0", new Color(0.38f, 0.62f, 1f));
		attrRow.AddChild(_intelligenceLabel);

		// Gold + KDA row
		var infoRow = new HBoxContainer();
		infoRow.AddThemeConstantOverride("separation", 4);
		wing.AddChild(infoRow);

		_levelLabel = CreateLabel("LV1", 9, new Color(1f, 0.86f, 0.38f));
		infoRow.AddChild(_levelLabel);

		_goldLabel = CreateLabel("0", 11, new Color(1f, 0.88f, 0.32f));
		infoRow.AddChild(_goldLabel);

		var gLabel = CreateLabel("g", 9, new Color(0.82f, 0.74f, 0.38f));
		infoRow.AddChild(gLabel);

		_kdaLabel = CreateLabel("0/0/0", 8, new Color(0.82f, 0.82f, 0.78f));
		infoRow.AddChild(_kdaLabel);

		// Tiny XP bar at the very bottom of portrait area
		_xpBar = CreateBar(new Color(0.65f, 0.28f, 0.92f));
		_xpBar.CustomMinimumSize = new Vector2(PortraitFrameSize - 4, 3);
		wing.AddChild(_xpBar);
	}

	// Smaller version of stat chip for the tight portrait area
	Label CreateStatChipSmall(string text, Color accent)
	{
		var label = CreateLabel(text, 8, Colors.White);
		label.AddThemeStyleboxOverride("normal", MakePanelStyle(
			accent.Darkened(0.72f),
			accent,
			4, 4, 4, 4,
			1, 1, 1, 1,
			3, 3, 1, 1));
		return label;
	}

	void BuildDotaAbilitiesHost(HBoxContainer layout)
	{
		var host = new VBoxContainer();
		host.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		host.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		host.AddThemeConstantOverride("separation", 4);
		layout.AddChild(host);

		// Small header row with points
		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 6);
		host.AddChild(header);

		var title = CreateLabel("ABILITIES", 10, new Color(0.88f, 0.80f, 0.52f));
		header.AddChild(title);

		header.AddChild(CreateFlexibleSpacer());

		_skillPointsLabel = CreateLabel("PTS 0", 11, new Color(1f, 0.88f, 0.36f));
		header.AddChild(_skillPointsLabel);

		// Status effects — compact icon row (Dota style) + small text rows for visibility
		_overlayStatusEffectsRow = new HBoxContainer();
		_overlayStatusEffectsRow.AddThemeConstantOverride("separation", 2);
		_overlayStatusEffectsRow.Visible = false;
		host.AddChild(_overlayStatusEffectsRow);

		// Visible (but small) buff/debuff text rows so old status info is not lost
		_buffEffectsRow = new HBoxContainer();
		_buffEffectsRow.AddThemeConstantOverride("separation", 4);
		_buffEffectsRow.Visible = false;
		host.AddChild(_buffEffectsRow);

		_debuffEffectsRow = new HBoxContainer();
		_debuffEffectsRow.AddThemeConstantOverride("separation", 4);
		_debuffEffectsRow.Visible = false;
		host.AddChild(_debuffEffectsRow);

		// The actual ability buttons row
		BuildDotaAbilityRow(host);
	}

	void BuildDotaAbilityRow(Control parent)
	{
		var wrap = new HBoxContainer();
		wrap.AddThemeConstantOverride("separation", 5);
		wrap.Alignment = BoxContainer.AlignmentMode.Center;
		parent.AddChild(wrap);

		string[] hotkeys = { "Q", "W", "E", "R", "D", "F" };

		for (int i = 0; i < hotkeys.Length; i++)
		{
			var slot = new VBoxContainer();
			slot.CustomMinimumSize = new Vector2(AbilityTileSize, 0);
			slot.AddThemeConstantOverride("separation", 2);
			wrap.AddChild(slot);

			var frame = new PanelContainer();
			frame.CustomMinimumSize = new Vector2(AbilityTileSize, AbilityTileSize);
			var baseColor = i == 3
				? new Color(0.38f, 0.26f, 0.10f, 1f)   // ult goldish
				: (i >= 4 ? new Color(0.13f, 0.13f, 0.15f, 1f) : new Color(0.18f, 0.20f, 0.24f, 1f));
			frame.AddThemeStyleboxOverride("panel", MakePanelStyle(
				baseColor,
				i == 3 ? new Color(0.92f, 0.74f, 0.28f, 0.82f) : new Color(0.46f, 0.40f, 0.22f, 0.70f),
				3, 3, 3, 3,
				2, 2, 2, 2,
				0, 0, 0, 0));
			slot.AddChild(frame);
			_abilityFrames[i] = frame;

			var icon = new TextureRect();
			icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
			icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			icon.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(icon);
			_abilityIcons[i] = icon;

			var cooldownOverlay = new RadialCooldownOverlay();
			cooldownOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			cooldownOverlay.OverlayColor = new Color(0f, 0f, 0f, 0.68f);
			frame.AddChild(cooldownOverlay);
			_abilityCooldownOverlays[i] = cooldownOverlay;

			var cdLabel = CreateLabel("", 18, Colors.White);
			cdLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			cdLabel.HorizontalAlignment = HorizontalAlignment.Center;
			cdLabel.VerticalAlignment = VerticalAlignment.Center;
			cdLabel.Visible = false;
			cdLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(cdLabel);
			_abilityCooldownOverlayLabels[i] = cdLabel;

			var button = new Button();
			button.Flat = true;
			button.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			button.Modulate = new Color(1, 1, 1, 0f);
			button.Disabled = i >= 4;
			if (i >= 4) button.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(button);
			_abilityButtons[i] = button;

			// Hotkey badge (Dota style - top left)
			var keyBg = new PanelContainer();
			keyBg.CustomMinimumSize = new Vector2(16, 14);
			keyBg.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
			keyBg.OffsetLeft = 3;
			keyBg.OffsetTop = 3;
			keyBg.AddThemeStyleboxOverride("panel", MakePanelStyle(
				new Color(0.06f, 0.06f, 0.07f, 0.92f),
				new Color(0.42f, 0.38f, 0.28f, 0.6f),
				2, 2, 2, 2, 1, 1, 1, 1, 0, 0, 0, 0));
			frame.AddChild(keyBg);

			var keyLabel = CreateLabel(hotkeys[i], 9, new Color(0.96f, 0.94f, 0.86f));
			keyLabel.HorizontalAlignment = HorizontalAlignment.Center;
			keyLabel.VerticalAlignment = VerticalAlignment.Center;
			keyBg.AddChild(keyLabel);

			if (i < 4)
			{
				int abilityIndex = i;
				button.Pressed += () => OnAbilityPressed(abilityIndex);

				var learn = CreateHudButton("+", new Vector2(16, 16), new Color(0.72f, 0.56f, 0.18f, 1f));
				learn.SetAnchorsPreset(Control.LayoutPreset.TopRight);
				learn.OffsetLeft = -18;
				learn.OffsetTop = 2;
				learn.OffsetRight = -2;
				learn.Visible = false;
				learn.AddThemeFontSizeOverride("font_size", 11);
				learn.Pressed += () => OnSkillLearnPressed(abilityIndex);
				frame.AddChild(learn);
				_skillLearnButtons[i] = learn;

				var lvl = CreateLabel("0/4", 8, new Color(0.95f, 0.90f, 0.72f));
				lvl.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
				lvl.OffsetLeft = -20;
				lvl.OffsetTop = -14;
				lvl.OffsetRight = -2;
				lvl.OffsetBottom = -1;
				lvl.HorizontalAlignment = HorizontalAlignment.Right;
				frame.AddChild(lvl);
				_skillLevelLabels[i] = lvl;
			}

			// Small name under (very muted, Dota rarely shows full names)
			var nameLbl = CreateLabel(GetDefaultAbilityLabel(i), 9, new Color(0.72f, 0.70f, 0.66f));
			nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
			slot.AddChild(nameLbl);
			_abilityNameLabels[i] = nameLbl;

			_abilityCooldowns[i] = CreateLabel("", 9, new Color(1f, 0.78f, 0.28f));
			_abilityCooldowns[i].HorizontalAlignment = HorizontalAlignment.Center;
			slot.AddChild(_abilityCooldowns[i]);
		}
	}

	void BuildSkillsPanel(Control parent)
	{
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.08f, 0.09f, 0.11f, 0.96f),
			new Color(0.38f, 0.31f, 0.18f, 0.50f),
			12, 12, 12, 12,
			1, 1, 1, 1,
			10, 10, 10, 10));
		parent.AddChild(panel);

		var content = new VBoxContainer();
		content.AddThemeConstantOverride("separation", 6);
		panel.AddChild(content);

		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 8);
		content.AddChild(header);

		header.AddChild(CreateSectionHeader("SKILLS"));
		header.AddChild(CreateFlexibleSpacer());
		_skillPointsLabel = CreateLabel("PTS 0", 12, new Color(1f, 0.86f, 0.45f));
		header.AddChild(_skillPointsLabel);

		for (int i = 0; i < 4; i++)
		{
			var row = new HBoxContainer();
			row.Alignment = BoxContainer.AlignmentMode.Center;
			row.AddThemeConstantOverride("separation", 8);
			content.AddChild(row);

			var iconFrame = new PanelContainer();
			iconFrame.CustomMinimumSize = new Vector2(42, 42);
			iconFrame.AddThemeStyleboxOverride("panel", MakePanelStyle(
				new Color(0.18f, 0.15f, 0.12f, 1f),
				new Color(0.62f, 0.50f, 0.22f, 0.72f),
				8, 8, 8, 8,
				1, 1, 1, 1,
				0, 0, 0, 0));
			row.AddChild(iconFrame);

			var icon = new TextureRect();
			icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
			icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			icon.Texture = GetDefaultAbilityIcon(i);
			iconFrame.AddChild(icon);
			_skillIcons[i] = icon;

			var nameLabel = CreateLabel(GetDefaultAbilityLabel(i), 13, Colors.White);
			nameLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			row.AddChild(nameLabel);
			_skillNameLabels[i] = nameLabel;

			var levelLabel = CreateLabel("0/4", 12, new Color(0.78f, 0.76f, 0.70f));
			levelLabel.CustomMinimumSize = new Vector2(48, 0);
			levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(levelLabel);
			_skillLevelLabels[i] = levelLabel;

			var learnBtn = CreateHudButton("+", new Vector2(32, 28), new Color(0.34f, 0.28f, 0.14f, 1f));
			int skillIndex = i;
			learnBtn.Pressed += () => OnSkillLearnPressed(skillIndex);
			row.AddChild(learnBtn);
			_skillLearnButtons[i] = learnBtn;
		}
	}

	void BuildPortraitPanel(HBoxContainer parent)
	{
		var panel = new PanelContainer();
		panel.CustomMinimumSize = new Vector2(176, 176);
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.12f, 0.13f, 0.16f, 1f),
			new Color(0.52f, 0.43f, 0.22f, 0.60f),
			16, 16, 16, 16,
			2, 2, 2, 2,
			8, 8, 8, 8));
		parent.AddChild(panel);

		var stack = new MarginContainer();
		stack.AddThemeConstantOverride("margin_left", 8);
		stack.AddThemeConstantOverride("margin_right", 8);
		stack.AddThemeConstantOverride("margin_top", 8);
		stack.AddThemeConstantOverride("margin_bottom", 8);
		panel.AddChild(stack);

		var portraitBox = new Control();
		portraitBox.CustomMinimumSize = new Vector2(160, 160);
		portraitBox.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
		portraitBox.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		portraitBox.ClipContents = true;
		stack.AddChild(portraitBox);

		var bg = new ColorRect();
		bg.Color = new Color(0.18f, 0.18f, 0.22f, 1f);
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		portraitBox.AddChild(bg);

		_portraitTexture = new TextureRect();
		_portraitTexture.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_portraitTexture.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		_portraitTexture.ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional;
		_portraitTexture.Visible = false;
		portraitBox.AddChild(_portraitTexture);
		BuildLivePortraitViewport(portraitBox);

		_portraitFallbackLabel = CreateLabel("?", 56, new Color(0.92f, 0.82f, 0.55f));
		_portraitFallbackLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_portraitFallbackLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_portraitFallbackLabel.VerticalAlignment = VerticalAlignment.Center;
		portraitBox.AddChild(_portraitFallbackLabel);

		_portraitLevelBadge = CreateLabel("1", 18, Colors.White);
		_portraitLevelBadge.HorizontalAlignment = HorizontalAlignment.Center;
		_portraitLevelBadge.VerticalAlignment = VerticalAlignment.Center;
		_portraitLevelBadge.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
		_portraitLevelBadge.OffsetLeft = -42;
		_portraitLevelBadge.OffsetTop = -42;
		_portraitLevelBadge.OffsetRight = -8;
		_portraitLevelBadge.OffsetBottom = -8;
		_portraitLevelBadge.AddThemeStyleboxOverride("normal", MakePanelStyle(
			new Color(0.22f, 0.18f, 0.10f, 0.95f),
			new Color(0.92f, 0.76f, 0.30f, 0.80f),
			16, 16, 16, 16,
			2, 2, 2, 2,
			0, 0, 0, 0));
		portraitBox.AddChild(_portraitLevelBadge);

		var bevel = new Panel();
		bevel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		bevel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0, 0, 0, 0),
			new Color(0.60f, 0.52f, 0.28f, 0.70f),
			12, 12, 12, 12,
			2, 2, 2, 2,
			0, 0, 0, 0));
		portraitBox.AddChild(bevel);
	}

	void BuildLivePortraitViewport(Control portraitBox)
	{
		_portraitViewport = new SubViewport();
		_portraitViewport.Name = "PortraitViewport";
		_portraitViewport.Size = new Vector2I(512, 512);
		_portraitViewport.TransparentBg = true;
		_portraitViewport.OwnWorld3D = true;
		_portraitViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		AddChild(_portraitViewport);

		_portraitSceneRoot = new Node3D();
		_portraitSceneRoot.Name = "PortraitSceneRoot";
		_portraitViewport.AddChild(_portraitSceneRoot);

		_portraitCamera = new Camera3D();
		_portraitCamera.Name = "PortraitCamera";
		_portraitCamera.Current = true;
		_portraitCamera.Fov = 22f;
		_portraitSceneRoot.AddChild(_portraitCamera);

		_portraitKeyLight = new DirectionalLight3D();
		_portraitKeyLight.Name = "PortraitKeyLight";
		_portraitKeyLight.LightEnergy = 2.2f;
		_portraitKeyLight.RotationDegrees = new Vector3(-28f, 30f, 0f);
		_portraitSceneRoot.AddChild(_portraitKeyLight);

		var fillLight = new OmniLight3D();
		fillLight.Name = "PortraitFillLight";
		fillLight.LightEnergy = 0.9f;
		fillLight.LightColor = new Color(0.62f, 0.74f, 1f, 1f);
		fillLight.Position = new Vector3(-1.8f, 1.4f, 2.4f);
		fillLight.OmniRange = 8f;
		_portraitSceneRoot.AddChild(fillLight);

		if (_portraitTexture != null)
			_portraitTexture.Texture = _portraitViewport.GetTexture();
	}

	void BuildHeroStatsPanel(HBoxContainer parent)
	{
		var panel = new PanelContainer();
		panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.09f, 0.10f, 0.12f, 0.96f),
			new Color(0.36f, 0.31f, 0.20f, 0.45f),
			14, 14, 14, 14,
			1, 1, 1, 1,
			10, 10, 10, 10));
		parent.AddChild(panel);

		var content = new VBoxContainer();
		content.AddThemeConstantOverride("separation", 8);
		panel.AddChild(content);

		var heroRow = new HBoxContainer();
		heroRow.AddThemeConstantOverride("separation", 12);
		content.AddChild(heroRow);

		var nameBox = new VBoxContainer();
		nameBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		heroRow.AddChild(nameBox);

		_heroNameLabel = CreateLabel("Gorrak", 22, Colors.White);
		nameBox.AddChild(_heroNameLabel);

		_heroTitleLabel = CreateLabel("The Mountain Dwarf Troll", 12, new Color(0.73f, 0.72f, 0.66f));
		nameBox.AddChild(_heroTitleLabel);

		_levelLabel = CreateLabel("LEVEL 1", 14, new Color(1f, 0.84f, 0.40f));
		heroRow.AddChild(_levelLabel);

		content.AddChild(CreateSectionHeader("VITALS"));

		_hpBar = CreateBar(new Color(0.18f, 0.78f, 0.25f));
		_hpBar.CustomMinimumSize = new Vector2(0, 22);
		content.AddChild(_hpBar);
		_hpText = CreateLabel("HP: 0/0", 13, Colors.White);
		content.AddChild(_hpText);

		_mpBar = CreateBar(new Color(0.24f, 0.44f, 0.92f));
		_mpBar.CustomMinimumSize = new Vector2(0, 16);
		content.AddChild(_mpBar);
		_mpText = CreateLabel("MP: 0/0", 13, Colors.White);
		content.AddChild(_mpText);
		BuildStatusEffectsStrip(content);

		var statsRow = new HBoxContainer();
		statsRow.AddThemeConstantOverride("separation", 8);
		content.AddChild(statsRow);

		_strengthLabel = CreateStatChip("STR 0", new Color(0.82f, 0.34f, 0.28f));
		statsRow.AddChild(_strengthLabel);
		_agilityLabel = CreateStatChip("AGI 0", new Color(0.24f, 0.80f, 0.42f));
		statsRow.AddChild(_agilityLabel);
		_intelligenceLabel = CreateStatChip("INT 0", new Color(0.32f, 0.56f, 1f));
		statsRow.AddChild(_intelligenceLabel);

		var footerRow = new HBoxContainer();
		footerRow.AddThemeConstantOverride("separation", 8);
		content.AddChild(footerRow);

		_goldLabel = CreateLabel("Gold: 0", 18, new Color(1f, 0.86f, 0.25f));
		_goldLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		footerRow.AddChild(_goldLabel);

		_kdaLabel = CreateLabel("K/D/A: 0/0/0", 14, Colors.White);
		footerRow.AddChild(_kdaLabel);

		_xpBar = CreateBar(new Color(0.60f, 0.25f, 0.88f));
		_xpBar.CustomMinimumSize = new Vector2(0, 8);
		content.AddChild(_xpBar);
	}

	void BuildStatusEffectsStrip(Control parent)
	{
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 4);
		parent.AddChild(stack);

		_buffEffectsRow = new HBoxContainer();
		_buffEffectsRow.AddThemeConstantOverride("separation", 6);
		_buffEffectsRow.Visible = false;
		stack.AddChild(_buffEffectsRow);

		_debuffEffectsRow = new HBoxContainer();
		_debuffEffectsRow.AddThemeConstantOverride("separation", 6);
		_debuffEffectsRow.Visible = false;
		stack.AddChild(_debuffEffectsRow);
	}

	void BuildAbilityStrip(Control parent, bool compact)
	{
		var wrap = new HBoxContainer();
		wrap.AddThemeConstantOverride("separation", compact ? 6 : 10);
		parent.AddChild(wrap);

		string[] hotkeys = { "Q", "W", "E", "R", "D", "F" };
		string[] labels = { "Cleave", "Stone", "Slam", "Fury", "Soon", "Soon" };
		Color[] colors =
		{
			new Color(0.23f, 0.52f, 0.84f),
			new Color(0.20f, 0.64f, 0.48f),
			new Color(0.66f, 0.44f, 0.26f),
			new Color(0.74f, 0.56f, 0.18f),
			new Color(0.16f, 0.17f, 0.20f),
			new Color(0.16f, 0.17f, 0.20f)
		};

		int tileSize = compact ? 58 : 78;

		for (int i = 0; i < hotkeys.Length; i++)
		{
			var slot = new VBoxContainer();
			slot.CustomMinimumSize = new Vector2(tileSize, 0);
			slot.AddThemeConstantOverride("separation", 4);
			wrap.AddChild(slot);

			var frame = new PanelContainer();
			frame.CustomMinimumSize = new Vector2(tileSize, tileSize);
			var normalStyle = MakePanelStyle(
				colors[i],
				colors[i].Lightened(0.18f),
				10, 10, 10, 10,
				2, 2, 2, 2,
				0, 0, 0, 0);
			frame.AddThemeStyleboxOverride("panel", normalStyle);
			slot.AddChild(frame);
			_abilityFrames[i] = frame;

			var icon = new TextureRect();
			icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
			icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			icon.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(icon);
			_abilityIcons[i] = icon;

			var cooldownOverlay = new RadialCooldownOverlay();
			cooldownOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			cooldownOverlay.OverlayColor = new Color(0f, 0f, 0f, 0.66f);
			frame.AddChild(cooldownOverlay);
			_abilityCooldownOverlays[i] = cooldownOverlay;

			var cooldownText = CreateLabel("", compact ? 18 : 24, Colors.White);
			cooldownText.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			cooldownText.HorizontalAlignment = HorizontalAlignment.Center;
			cooldownText.VerticalAlignment = VerticalAlignment.Center;
			cooldownText.Visible = false;
			cooldownText.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(cooldownText);
			_abilityCooldownOverlayLabels[i] = cooldownText;

			var button = new Button();
			button.Flat = true;
			button.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			button.Text = "";
			button.AddThemeFontSizeOverride("font_size", compact ? 18 : 24);
			button.AddThemeColorOverride("font_color", Colors.White);
			button.Modulate = new Color(1f, 1f, 1f, 0f);
			button.Disabled = i >= 4;
			if (i >= 4)
				button.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(button);
			_abilityButtons[i] = button;

			var keyBadge = CreateLabel(hotkeys[i], 11, new Color(0.95f, 0.93f, 0.85f));
			keyBadge.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
			keyBadge.OffsetLeft = 6;
			keyBadge.OffsetTop = 4;
			keyBadge.OffsetRight = 26;
			keyBadge.OffsetBottom = 18;
			keyBadge.MouseFilter = Control.MouseFilterEnum.Ignore;
			frame.AddChild(keyBadge);

			if (i < 4)
			{
				int abilityIndex = i;
				button.Pressed += () => OnAbilityPressed(abilityIndex);

				var learnBtn = CreateHudButton("+", new Vector2(compact ? 20 : 24, compact ? 20 : 24), new Color(0.76f, 0.58f, 0.18f, 1f));
				learnBtn.SetAnchorsPreset(Control.LayoutPreset.TopRight);
				learnBtn.OffsetLeft = -30;
				learnBtn.OffsetTop = 4;
				learnBtn.OffsetRight = -4;
				learnBtn.OffsetBottom = compact ? 24 : 28;
				learnBtn.Visible = false;
				learnBtn.FocusMode = Control.FocusModeEnum.None;
				learnBtn.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
				learnBtn.Pressed += () => OnSkillLearnPressed(abilityIndex);
				frame.AddChild(learnBtn);
				_skillLearnButtons[i] = learnBtn;

				var levelLabel = CreateLabel("0/4", compact ? 9 : 10, new Color(0.96f, 0.90f, 0.72f));
				levelLabel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
				levelLabel.OffsetLeft = 4;
				levelLabel.OffsetTop = compact ? -18 : -20;
				levelLabel.OffsetRight = -4;
				levelLabel.OffsetBottom = -3;
				levelLabel.HorizontalAlignment = HorizontalAlignment.Right;
				levelLabel.VerticalAlignment = VerticalAlignment.Center;
				levelLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
				frame.AddChild(levelLabel);
				_skillLevelLabels[i] = levelLabel;
			}

			var hotkey = CreateLabel(labels[i], compact ? 10 : 11, new Color(0.93f, 0.92f, 0.85f));
			hotkey.HorizontalAlignment = HorizontalAlignment.Center;
			slot.AddChild(hotkey);
			_abilityNameLabels[i] = hotkey;

			_abilityCooldowns[i] = CreateLabel("", compact ? 10 : 11, new Color(1f, 0.72f, 0.25f));
			_abilityCooldowns[i].HorizontalAlignment = HorizontalAlignment.Center;
			slot.AddChild(_abilityCooldowns[i]);
		}
	}

	void BuildCompactInventoryWing(HBoxContainer layout)
	{
		var wing = new VBoxContainer();
		wing.CustomMinimumSize = new Vector2(242, 0);
		wing.AddThemeConstantOverride("separation", 3);
		wing.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		layout.AddChild(wing);

		var header = CreateLabel("INVENTORY", 9, new Color(0.88f, 0.80f, 0.52f));
		wing.AddChild(header);

		var invPanel = new PanelContainer();
		invPanel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0.085f, 0.09f, 0.105f, 0.96f),
			new Color(0.38f, 0.32f, 0.18f, 0.55f),
			4, 4, 4, 4,
			1, 1, 1, 1,
			4, 4, 4, 4));
		wing.AddChild(invPanel);

		var content = new VBoxContainer();
		content.AddThemeConstantOverride("separation", 4);
		invPanel.AddChild(content);

		// Main 6 items - 2 rows x 3
		var mainGrid = new GridContainer();
		mainGrid.Columns = 3;
		mainGrid.AddThemeConstantOverride("h_separation", 3);
		mainGrid.AddThemeConstantOverride("v_separation", 3);
		content.AddChild(mainGrid);

		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot1, "1", new Vector2(ItemSlotSize, ItemSlotSize), false));
		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot2, "2", new Vector2(ItemSlotSize, ItemSlotSize), false));
		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot3, "3", new Vector2(ItemSlotSize, ItemSlotSize), false));
		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot4, "4", new Vector2(ItemSlotSize, ItemSlotSize), false));
		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot5, "5", new Vector2(ItemSlotSize, ItemSlotSize), false));
		mainGrid.AddChild(CreateItemSlot(ItemSlot.Slot6, "6", new Vector2(ItemSlotSize, ItemSlotSize), false));

		// TP + Neutral + backpack label
		var support = new HBoxContainer();
		support.AddThemeConstantOverride("separation", 3);
		content.AddChild(support);

		support.AddChild(CreateItemSlot(ItemSlot.TPSlot, "TP", new Vector2(42, 28), true));
		support.AddChild(CreateItemSlot(ItemSlot.NeutralSlot, "N", new Vector2(42, 28), true));

		var bpLabel = CreateLabel("BP", 8, new Color(0.65f, 0.65f, 0.62f));
		support.AddChild(bpLabel);

		var bpRow = new HBoxContainer();
		bpRow.AddThemeConstantOverride("separation", 2);
		content.AddChild(bpRow);
		bpRow.AddChild(CreateItemSlot(ItemSlot.Backpack1, "7", new Vector2(BackpackSlotSize, 26), true));
		bpRow.AddChild(CreateItemSlot(ItemSlot.Backpack2, "8", new Vector2(BackpackSlotSize, 26), true));
		bpRow.AddChild(CreateItemSlot(ItemSlot.Backpack3, "9", new Vector2(BackpackSlotSize, 26), true));
	}

	Control CreateItemSlot(ItemSlot slot, string emptyLabel, Vector2 size, bool dimmed)
	{
		var panel = new PanelContainer();
		panel.CustomMinimumSize = size;
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			dimmed ? new Color(0.13f, 0.13f, 0.15f, 0.95f) : new Color(0.16f, 0.16f, 0.19f, 0.98f),
			dimmed ? new Color(0.28f, 0.26f, 0.20f, 0.35f) : new Color(0.46f, 0.38f, 0.22f, 0.50f),
			10, 10, 10, 10,
			1, 1, 1, 1,
			0, 0, 0, 0));
		_itemSlotPanels[slot] = panel;

		var content = new VBoxContainer();
		content.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		content.Alignment = BoxContainer.AlignmentMode.Center;
		content.AddThemeConstantOverride("separation", 2);
		panel.AddChild(content);

		var text = CreateLabel(emptyLabel, size.Y >= 60 ? 18 : 13, dimmed ? new Color(0.60f, 0.60f, 0.58f) : new Color(0.93f, 0.92f, 0.86f));
		text.HorizontalAlignment = HorizontalAlignment.Center;
		content.AddChild(text);
		_itemSlotLabels[slot] = text;

		var icon = new TextureRect();
		icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
		icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
		icon.Visible = false;
		icon.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.AddChild(icon);
		_itemSlotIcons[slot] = icon;

		var cooldownOverlay = new RadialCooldownOverlay();
		cooldownOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		cooldownOverlay.OverlayColor = new Color(0f, 0f, 0f, 0.72f);
		panel.AddChild(cooldownOverlay);
		_itemCooldownOverlays[slot] = cooldownOverlay;

		var cooldownLabel = CreateLabel("", size.Y >= 60 ? 18 : 14, Colors.White);
		cooldownLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		cooldownLabel.HorizontalAlignment = HorizontalAlignment.Center;
		cooldownLabel.VerticalAlignment = VerticalAlignment.Center;
		cooldownLabel.Visible = false;
		cooldownLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.AddChild(cooldownLabel);
		_itemCooldownLabels[slot] = cooldownLabel;

		var meta = CreateLabel("", 10, new Color(0.90f, 0.78f, 0.38f));
		meta.HorizontalAlignment = HorizontalAlignment.Center;
		content.AddChild(meta);
		_itemSlotMetaLabels[slot] = meta;

		var clickButton = new Button();
		clickButton.Flat = true;
		clickButton.Text = "";
		clickButton.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		clickButton.FocusMode = Control.FocusModeEnum.None;
		clickButton.Modulate = new Color(1f, 1f, 1f, 0f);
		clickButton.Pressed += () => EmitSignal(SignalName.ItemSlotRequested, (int)slot);
		panel.AddChild(clickButton);
		return panel;
	}

	Label CreateStatChip(string text, Color accent)
	{
		var label = CreateLabel(text, 13, Colors.White);
		label.AddThemeStyleboxOverride("normal", MakePanelStyle(
			accent.Darkened(0.65f),
			accent,
			10, 10, 10, 10,
			1, 1, 1, 1,
			8, 8, 4, 4));
		return label;
	}

	Label CreateSectionHeader(string text)
	{
		var label = CreateLabel(text, 12, new Color(0.94f, 0.86f, 0.58f));
		label.AddThemeConstantOverride("outline_size", 0);
		return label;
	}

	static Label CreateHeaderStatLabel(string text, int size, Color color)
	{
		var label = new Label();
		label.Text = text;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	static Label CreateHeaderTeamLabel(string text, Color color)
	{
		var label = CreateHeaderStatLabel(text, 16, color);
		return label;
	}

	static Control CreateFlexibleSpacer()
	{
		var spacer = new Control();
		spacer.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		return spacer;
	}

	static Label CreateLabel(string text, int fontSize, Color color)
	{
		var label = new Label();
		label.Text = text;
		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	static Button CreateHudButton(string text, Vector2 minSize, Color color)
	{
		var button = new Button();
		button.Text = text;
		button.CustomMinimumSize = minSize;
		button.AddThemeStyleboxOverride("normal", MakePanelStyle(
			color,
			color.Lightened(0.18f),
			10, 10, 10, 10,
			1, 1, 1, 1,
			0, 0, 0, 0));
		button.AddThemeStyleboxOverride("hover", MakePanelStyle(
			color.Lightened(0.12f),
			color.Lightened(0.24f),
			10, 10, 10, 10,
			1, 1, 1, 1,
			0, 0, 0, 0));
		button.AddThemeFontSizeOverride("font_size", 14);
		button.AddThemeColorOverride("font_color", Colors.White);
		return button;
	}

	static StyleBoxFlat MakePanelStyle(
		Color bg,
		Color border,
		int radiusTl,
		int radiusTr,
		int radiusBl,
		int radiusBr,
		int borderTop,
		int borderRight,
		int borderBottom,
		int borderLeft,
		int marginLeft,
		int marginRight,
		int marginTop,
		int marginBottom)
	{
		var style = new StyleBoxFlat();
		style.BgColor = bg;
		style.BorderColor = border;
		style.CornerRadiusTopLeft = radiusTl;
		style.CornerRadiusTopRight = radiusTr;
		style.CornerRadiusBottomLeft = radiusBl;
		style.CornerRadiusBottomRight = radiusBr;
		style.BorderWidthTop = borderTop;
		style.BorderWidthRight = borderRight;
		style.BorderWidthBottom = borderBottom;
		style.BorderWidthLeft = borderLeft;
		style.ContentMarginLeft = marginLeft;
		style.ContentMarginRight = marginRight;
		style.ContentMarginTop = marginTop;
		style.ContentMarginBottom = marginBottom;
		return style;
	}

	static ProgressBar CreateBar(Color color)
	{
		var bar = new ProgressBar();
		bar.ShowPercentage = false;
		bar.MinValue = 0;
		bar.MaxValue = 100;
		bar.Value = 100;

		var bgStyle = new StyleBoxFlat();
		bgStyle.BgColor = color.Darkened(0.75f);
		bgStyle.CornerRadiusTopLeft = 5;
		bgStyle.CornerRadiusTopRight = 5;
		bgStyle.CornerRadiusBottomLeft = 5;
		bgStyle.CornerRadiusBottomRight = 5;
		bar.AddThemeStyleboxOverride("background", bgStyle);

		var fillStyle = new StyleBoxFlat();
		fillStyle.BgColor = color;
		fillStyle.CornerRadiusTopLeft = 5;
		fillStyle.CornerRadiusTopRight = 5;
		fillStyle.CornerRadiusBottomLeft = 5;
		fillStyle.CornerRadiusBottomRight = 5;
		bar.AddThemeStyleboxOverride("fill", fillStyle);

		return bar;
	}

	void BuildRespawnOverlay(Control root)
	{
		_respawnLabel = CreateLabel("", 48, new Color(1f, 0.3f, 0.3f));
		_respawnLabel.SetAnchorsPreset(Control.LayoutPreset.Center);
		_respawnLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_respawnLabel.VerticalAlignment = VerticalAlignment.Center;
		_respawnLabel.Visible = false;
		root.AddChild(_respawnLabel);
	}

	void BuildGameOverOverlay(Control root)
	{
		_gameOverPanel = new Panel();
		_gameOverPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_gameOverPanel.Visible = false;
		_gameOverPanel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(0, 0, 0, 0.72f),
			new Color(0, 0, 0, 0),
			0, 0, 0, 0,
			0, 0, 0, 0,
			0, 0, 0, 0));
		root.AddChild(_gameOverPanel);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_gameOverPanel.AddChild(center);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 20);
		center.AddChild(vbox);

		_gameOverLabel = CreateLabel("VICTORY!", 72, new Color(1f, 0.85f, 0.2f));
		_gameOverLabel.HorizontalAlignment = HorizontalAlignment.Center;
		vbox.AddChild(_gameOverLabel);

		var menuBtn = MainMenuUI.CreateMenuButton("MAIN MENU", new Color(0.3f, 0.4f, 0.6f, 1));
		menuBtn.Pressed += () => GameManager.Instance?.LoadMainMenu();
		vbox.AddChild(menuBtn);
	}

	void BuildMobileControls(Control root)
	{
		_mobileControls = new Control();
		_mobileControls.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.AddChild(_mobileControls);

		var moveArea = new ColorRect();
		moveArea.Color = new Color(1, 1, 1, 0.05f);
		moveArea.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
		moveArea.CustomMinimumSize = new Vector2(150, 150);
		moveArea.Position = new Vector2(20, -280);
		_mobileControls.AddChild(moveArea);

		var moveLabel = CreateLabel("TAP TO MOVE", 12, new Color(1, 1, 1, 0.3f));
		moveLabel.HorizontalAlignment = HorizontalAlignment.Center;
		moveLabel.VerticalAlignment = VerticalAlignment.Center;
		moveArea.AddChild(moveLabel);

		var attackBtn = new Button();
		attackBtn.Text = "ATK";
		attackBtn.CustomMinimumSize = new Vector2(80, 80);
		attackBtn.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
		attackBtn.Position = new Vector2(-200, -280);
		attackBtn.AddThemeStyleboxOverride("normal", MakePanelStyle(
			new Color(0.7f, 0.2f, 0.2f, 0.8f),
			new Color(1f, 0.6f, 0.6f, 0.6f),
			40, 40, 40, 40,
			1, 1, 1, 1,
			0, 0, 0, 0));
		attackBtn.AddThemeFontSizeOverride("font_size", 18);
		attackBtn.AddThemeColorOverride("font_color", Colors.White);
		_mobileControls.AddChild(attackBtn);
	}

	void OnHealthChanged(float current, float max)
	{
		UpdateObservedVitals();
	}

	void OnManaChanged(float current, float max)
	{
		UpdateObservedVitals();
	}

	void UpdateObservedVitals()
	{
		var observed = _observedEntity ?? _hero;
		if (observed == null)
			return;

		if (_mpBar != null)
		{
			_mpBar.MaxValue = Mathf.Max(1f, observed.MaxMana);
			_mpBar.Value = observed.CurrentMana;
		}
		if (_hpBar != null)
		{
			_hpBar.MaxValue = Mathf.Max(1f, observed.MaxHealth);
			_hpBar.Value = observed.CurrentHealth;
		}
		if (_hpText != null)
			_hpText.Text = $"{(int)observed.CurrentHealth}";
		if (_mpText != null)
			_mpText.Text = $"{(int)observed.CurrentMana}";
	}

	void UpdateObservedStatusEffects()
	{
		if (_buffEffectsRow == null || _debuffEffectsRow == null || _overlayStatusEffectsRow == null)
			return;

		var observed = _observedEntity ?? _hero;
		if (observed == null)
		{
			if (_statusEffectsSignature.Length > 0)
			{
				RebuildStatusEffects(
					System.Array.Empty<CombatEntity.VisibleStatusEffect>(),
					System.Array.Empty<CombatEntity.VisibleStatusEffect>());
				_statusEffectsSignature = "";
			}
			return;
		}

		var effects = observed.GetVisibleStatusEffects();
		var signatureBuilder = new StringBuilder();
		foreach (var effect in effects)
		{
			signatureBuilder
				.Append(effect.IsDebuff ? 'D' : 'B')
				.Append(effect.Id)
				.Append(':')
				.Append(float.IsInfinity(effect.RemainingTime) ? "INF" : Mathf.CeilToInt(effect.RemainingTime * 10f))
				.Append('|');
		}

		string signature = signatureBuilder.ToString();
		if (signature == _statusEffectsSignature)
			return;

		_statusEffectsSignature = signature;
		var buffs = new List<CombatEntity.VisibleStatusEffect>();
		var debuffs = new List<CombatEntity.VisibleStatusEffect>();
		foreach (var effect in effects)
		{
			if (effect.IsDebuff)
				debuffs.Add(effect);
			else
				buffs.Add(effect);
		}

		RebuildStatusEffects(buffs.ToArray(), debuffs.ToArray());
	}

	void RebuildStatusEffects(CombatEntity.VisibleStatusEffect[] buffs, CombatEntity.VisibleStatusEffect[] debuffs)
	{
		if (_buffEffectsRow == null || _debuffEffectsRow == null || _overlayStatusEffectsRow == null)
			return;

		RebuildStatusEffectsRow(_buffEffectsRow, buffs, "BUFF", true);   // compact for the tight Dota-style bar
		RebuildStatusEffectsRow(_debuffEffectsRow, debuffs, "DEBUFF", true);
		var combined = new List<CombatEntity.VisibleStatusEffect>(debuffs.Length + buffs.Length);
		combined.AddRange(debuffs);
		combined.AddRange(buffs);
		RebuildOverlayStatusEffectsRow(_overlayStatusEffectsRow, combined);
	}

	void RebuildStatusEffectsRow(HBoxContainer row, CombatEntity.VisibleStatusEffect[] effects, string prefix, bool compact)
	{
		foreach (Node child in row.GetChildren())
		{
			row.RemoveChild(child);
			child.QueueFree();
		}

		row.Visible = effects.Length > 0;
		foreach (var effect in effects)
			row.AddChild(CreateStatusChip(prefix, effect, compact));
	}

	Control CreateStatusChip(string prefix, CombatEntity.VisibleStatusEffect effect, bool compact = false)
	{
		var panel = new PanelContainer();
		panel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(effect.Color.R * 0.16f, effect.Color.G * 0.16f, effect.Color.B * 0.16f, 0.94f),
			new Color(effect.Color.R, effect.Color.G, effect.Color.B, 0.85f),
			compact ? 5 : 8, compact ? 5 : 8, compact ? 5 : 8, compact ? 5 : 8,
			compact ? 1 : 1, compact ? 1 : 1, compact ? 1 : 1, compact ? 1 : 1,
			compact ? 4 : 6, compact ? 3 : 4, compact ? 4 : 6, compact ? 3 : 4));

		string timeSuffix = float.IsInfinity(effect.RemainingTime) ? "" : compact
			? $" {effect.RemainingTime:0.0}"
			: $" {effect.RemainingTime:0.0}s";
		string text = compact
			? $"{effect.Label}{timeSuffix}"
			: $"{prefix} {effect.Label}{timeSuffix}";
		var label = CreateLabel(text, compact ? 9 : 11, Colors.White);
		label.HorizontalAlignment = HorizontalAlignment.Center;
		panel.AddChild(label);
		return panel;
	}

	void RebuildOverlayStatusEffectsRow(HBoxContainer row, List<CombatEntity.VisibleStatusEffect> effects)
	{
		foreach (Node child in row.GetChildren())
		{
			row.RemoveChild(child);
			child.QueueFree();
		}

		row.Visible = effects.Count > 0;
		foreach (var effect in effects)
			row.AddChild(CreateOverlayStatusIcon(effect));
	}

	Control CreateOverlayStatusIcon(CombatEntity.VisibleStatusEffect effect)
	{
		var panel = new PanelContainer();
		panel.CustomMinimumSize = new Vector2(22, 22);   // smaller for compact Dota-style bar
		panel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
		panel.AddThemeStyleboxOverride("panel", MakePanelStyle(
			new Color(effect.Color.R * 0.14f, effect.Color.G * 0.14f, effect.Color.B * 0.14f, 0.96f),
			new Color(effect.Color.R, effect.Color.G, effect.Color.B, 0.95f),
			4, 4, 4, 4,
			1, 1, 1, 1,
			0, 0, 0, 0));

		var icon = new TextureRect();
		icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
		icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
		icon.Texture = HudIconFactory.CreateStatusEffectIcon(effect.Label, effect.Color, effect.IsDebuff);
		icon.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.AddChild(icon);

		return panel;
	}

	void OnGoldChanged(float gold)
	{
		if (_goldLabel != null)
			_goldLabel.Text = $"Gold: {(int)gold}";
	}

	void OnLevelUp(int level)
	{
		UpdateLevel();
		UpdateHeroStats();
	}

	void UpdateHeroIdentity()
	{
		var observed = _observedEntity ?? _hero;
		if (observed == null)
			return;

		string heroName = GetObservedDisplayName(observed);
		string heroTitle = GetObservedSubtitle(observed);

		if (_heroNameLabel != null)
			_heroNameLabel.Text = heroName;
		if (_heroTitleLabel != null)
			_heroTitleLabel.Text = heroTitle;

		if (_portraitTexture != null)
		{
			bool hasLivePortrait = EnsureLivePortrait(observed);
			if (!hasLivePortrait)
			{
				_portraitTexture.Texture = observed is HeroController hero ? hero.Definition?.Portrait : null;
				_portraitTexture.Visible = _portraitTexture.Texture != null;
			}
			else
			{
				_portraitTexture.Texture = _portraitViewport?.GetTexture();
				_portraitTexture.Visible = _portraitTexture.Texture != null;
			}
		}

		if (_portraitFallbackLabel != null)
		{
			_portraitFallbackLabel.Text = string.IsNullOrWhiteSpace(heroName)
				? "?"
				: heroName[..1].ToUpperInvariant();
			_portraitFallbackLabel.Visible = !(_portraitTexture?.Visible ?? false);
		}
	}

	bool EnsureLivePortrait(CombatEntity observed)
	{
		if (_portraitViewport == null || _portraitSceneRoot == null || _portraitCamera == null)
			return false;

		if (observed is not HeroController hero || hero.Definition == null || string.IsNullOrWhiteSpace(hero.Definition.ModelPath))
		{
			ClearLivePortrait();
			return false;
		}

        if (!hero.Definition.PortraitSettings.UseLivePortrait)
        {
            ClearLivePortrait();
            return false;
        }

		string portraitKey = $"{hero.Definition.HeroId}:{hero.Definition.ModelPath}";
		if (_portraitModelRoot != null && _portraitModelKey == portraitKey && IsInstanceValid(_portraitModelRoot))
			return true;

		ClearLivePortrait();

		if (!ResourceLoader.Exists(hero.Definition.ModelPath))
			return false;

		var scene = GD.Load<PackedScene>(hero.Definition.ModelPath);
		if (scene == null)
			return false;

		_portraitModelRoot = scene.Instantiate<Node3D>();
		_portraitModelRoot.Name = "PortraitModel";
		_portraitSceneRoot.AddChild(_portraitModelRoot);
		HeroPortraitRig.ApplyTransform(_portraitModelRoot, hero.Definition);
		HeroPortraitRig.PlayAnimation(_portraitModelRoot, hero.Definition.IdleAnimations);
		HeroPortraitRig.FitCamera(_portraitCamera, hero.Definition, _portraitModelRoot);
		_portraitModelKey = portraitKey;
		_portraitSpinAngle = 0f;
		return true;
	}

	void ClearLivePortrait()
	{
		if (_portraitModelRoot != null && IsInstanceValid(_portraitModelRoot))
			_portraitModelRoot.QueueFree();

		_portraitModelRoot = null;
		_portraitModelKey = "";
		_portraitSpinAngle = 0f;
	}

	void FitPortraitCamera(HeroDefinition definition, Node3D modelRoot, float fallbackHeight)
	{
		if (_portraitCamera == null)
			return;

        var portraitSettings = definition.PortraitSettings;
        bool hasCustomCamera = portraitSettings.CameraFov > 0f ||
            portraitSettings.CameraOffset != Vector3.Zero ||
            portraitSettings.LookAtOffset != Vector3.Zero;

        if (hasCustomCamera)
        {
            _portraitCamera.Fov = portraitSettings.CameraFov > 0f ? portraitSettings.CameraFov : 14f;
            _portraitCamera.Position = portraitSettings.CameraOffset;
            _portraitCamera.LookAt(portraitSettings.LookAtOffset, Vector3.Up);
            return;
        }

		float targetHeight = Mathf.Max(1.2f, fallbackHeight);
		if (TryGetPortraitBounds(modelRoot, out var bounds))
		{
			targetHeight = Mathf.Max(targetHeight, bounds.Size.Y);
			Vector3 center = bounds.GetCenter();
			Vector3 portraitFocus = new Vector3(center.X, bounds.Position.Y + targetHeight * 0.78f, center.Z);
			_portraitCamera.Fov = 14f;
			_portraitCamera.Position = portraitFocus + new Vector3(0f, 0f, targetHeight * 0.78f);
			_portraitCamera.LookAt(portraitFocus, Vector3.Up);
			return;
		}

		_portraitCamera.Fov = 14f;
		_portraitCamera.Position = new Vector3(0f, targetHeight * 0.82f, targetHeight * 0.78f);
		_portraitCamera.LookAt(new Vector3(0f, targetHeight * 0.82f, 0f), Vector3.Up);
	}

	static void PlayPortraitAnimation(Node root, string[] preferredAnimations)
	{
		var player = FindAnimationPlayer(root);
		if (player == null)
			return;

		string[] animations = player.GetAnimationList();
		if (animations.Length == 0)
			return;

		string selected = animations[0];
		foreach (string preferred in preferredAnimations)
		{
			foreach (string candidate in animations)
			{
				if (candidate == preferred || candidate.EndsWith("/" + preferred) || candidate.Contains(preferred))
				{
					selected = candidate;
					goto PlayAnimation;
				}
			}
		}

		foreach (string candidate in animations)
		{
			if (candidate.ToLowerInvariant().Contains("idle"))
			{
				selected = candidate;
				break;
			}
		}

	PlayAnimation:
		var animation = player.GetAnimation(selected);
		if (animation != null)
			animation.LoopMode = Animation.LoopModeEnum.Linear;
		player.Play(selected);
		player.Advance(0);
	}

	static AnimationPlayer? FindAnimationPlayer(Node root)
	{
		if (root is AnimationPlayer player)
			return player;

		foreach (Node child in root.GetChildren())
		{
			var found = FindAnimationPlayer(child);
			if (found != null)
				return found;
		}

		return null;
	}

	static bool TryGetPortraitBounds(Node root, out Aabb bounds)
	{
		bool hasBounds = false;
		bounds = default;
		CollectPortraitBounds(root, Transform3D.Identity, ref hasBounds, ref bounds);
		return hasBounds;
	}

	static void CollectPortraitBounds(Node node, Transform3D parentTransform, ref bool hasBounds, ref Aabb bounds)
	{
		Transform3D currentTransform = parentTransform;
		if (node is Node3D node3D)
			currentTransform = currentTransform * node3D.Transform;

		if (node is MeshInstance3D meshInstance && meshInstance.Mesh != null)
		{
			Aabb localAabb = meshInstance.Mesh.GetAabb();
			Vector3[] corners =
			{
				localAabb.Position,
				localAabb.Position + new Vector3(localAabb.Size.X, 0f, 0f),
				localAabb.Position + new Vector3(0f, localAabb.Size.Y, 0f),
				localAabb.Position + new Vector3(0f, 0f, localAabb.Size.Z),
				localAabb.Position + new Vector3(localAabb.Size.X, localAabb.Size.Y, 0f),
				localAabb.Position + new Vector3(localAabb.Size.X, 0f, localAabb.Size.Z),
				localAabb.Position + new Vector3(0f, localAabb.Size.Y, localAabb.Size.Z),
				localAabb.End
			};

			foreach (Vector3 corner in corners)
			{
				Vector3 worldCorner = currentTransform * corner;
				if (!hasBounds)
				{
					bounds = new Aabb(worldCorner, Vector3.Zero);
					hasBounds = true;
				}
				else
				{
					bounds = bounds.Expand(worldCorner);
				}
			}
		}

		foreach (Node child in node.GetChildren())
			CollectPortraitBounds(child, currentTransform, ref hasBounds, ref bounds);
	}

	void UpdateHeroStats()
	{
		var observed = _observedEntity ?? _hero;
		if (observed == null)
			return;

		if (observed is HeroController observedHero)
		{
			if (_strengthLabel != null)
				_strengthLabel.Text = $"STR {(int)observedHero.Strength}";
			if (_agilityLabel != null)
				_agilityLabel.Text = $"AGI {(int)observedHero.Agility}";
			if (_intelligenceLabel != null)
				_intelligenceLabel.Text = $"INT {(int)observedHero.Intelligence}";
			if (_kdaLabel != null)
				_kdaLabel.Text = $"K/D/A: {observedHero.Kills}/{observedHero.Deaths}/{observedHero.Assists}";
			if (_portraitLevelBadge != null)
			{
				_portraitLevelBadge.Text = $"{observedHero.Level}";
				_portraitLevelBadge.Visible = true;
			}
			if (_levelLabel != null)
				_levelLabel.Text = $"LEVEL {observedHero.Level}";
		}
		else
		{
			if (_strengthLabel != null)
				_strengthLabel.Text = $"DMG {(int)observed.AttackDamage}";
			if (_agilityLabel != null)
				_agilityLabel.Text = $"ARM {observed.Armor:F0}";
			if (_intelligenceLabel != null)
				_intelligenceLabel.Text = $"SPD {observed.EffectiveMoveSpeed:F1}";
			if (_kdaLabel != null)
				_kdaLabel.Text = $"TEAM: {observed.Team}  ATK: {observed.AttackType}";
			if (_portraitLevelBadge != null)
				_portraitLevelBadge.Visible = false;
			if (_levelLabel != null)
				_levelLabel.Text = observed is TowerController tower
					? tower.TowerType.ToString().ToUpperInvariant()
					: "UNIT";
		}

		if (_hero == null)
			return;

		if (_skillPointsLabel != null)
			_skillPointsLabel.Text = $"PTS {_hero.AbilityPoints}";

		var abilities = _hero.GetAbilities();
		for (int i = 0; i < _skillLevelLabels.Length; i++)
		{
			if (i >= abilities.Count)
			{
				if (_skillLevelLabels[i] != null)
					_skillLevelLabels[i].Visible = false;
				if (_skillLearnButtons[i] != null)
					_skillLearnButtons[i].Visible = false;
				continue;
			}

			var ability = abilities[i];
			if (_skillLevelLabels[i] != null)
			{
				_skillLevelLabels[i].Text = $"{ability.CurrentLevel}/{ability.MaxLevel}";
				_skillLevelLabels[i].Visible = true;
			}

			if (_skillLearnButtons[i] != null)
			{
				bool canLevelUp = _hero.AbilityPoints > 0 && ability.CurrentLevel < ability.MaxLevel;
				_skillLearnButtons[i].Disabled = !canLevelUp;
				_skillLearnButtons[i].Visible = canLevelUp;
			}

			if (_skillIcons[i] != null)
				_skillIcons[i].Texture = ability.Icon ?? GetDefaultAbilityIcon(i);
			if (_skillNameLabels[i] != null)
			{
				_skillNameLabels[i].Text = ability.AbilityName;
				_skillNameLabels[i].Visible = true;
			}
		}
	}

	void UpdateLevel()
	{
		if (_levelLabel != null && _hero != null && (_observedEntity == null || _observedEntity == _hero))
			_levelLabel.Text = $"LV{_hero.Level}";
	}

	static string GetObservedDisplayName(CombatEntity entity)
	{
		if (entity is HeroController hero)
			return hero.Definition?.DisplayName ?? hero.Data?.HeroName ?? "Hero";

		return entity switch
		{
			TowerController tower => $"{tower.Team} Tower",
			AncientController ancient => $"{ancient.Team} Ancient",
			BarracksController barracks => $"{barracks.Team} Barracks",
			_ => entity.Name.ToString().Replace('_', ' ')
		};
	}

	static string GetObservedSubtitle(CombatEntity entity)
	{
		if (entity is HeroController hero)
			return hero.Definition?.Title ?? "Battle Ready";

		return entity switch
		{
			TowerController tower => $"{tower.Lane} lane {tower.TowerType}",
			AncientController => "Main base structure",
			BarracksController => "Lane barracks",
			_ => $"{entity.Team} unit"
		};
	}

	void OnXpChanged(float current, float required)
	{
		if (_xpBar != null)
		{
			_xpBar.MaxValue = required;
			_xpBar.Value = current;
		}
	}

	void OnInventoryChanged()
	{
		UpdateInventoryView();
	}

	void OnRespawnTimer(float remaining)
	{
		if (_respawnLabel == null)
			return;

		if (remaining > 0)
		{
			_respawnLabel.Visible = true;
			_respawnLabel.Text = $"RESPAWN IN {(int)remaining}s";
		}
		else
		{
			_respawnLabel.Visible = false;
		}
	}

	void OnGameOver(int winningTeam)
	{
		if (_gameOverPanel == null || _gameOverLabel == null)
			return;

		_gameOverPanel.Visible = true;
		var team = (Team)winningTeam;
		bool playerWon = _hero?.Team == team;
		_gameOverLabel.Text = playerWon ? "VICTORY!" : "DEFEAT";
		_gameOverLabel.AddThemeColorOverride("font_color",
			playerWon ? new Color(0.3f, 0.9f, 0.3f) : new Color(0.9f, 0.3f, 0.3f));
	}

	void OnKillScored(int team, int kills)
	{
		if (_killsLabel == null)
			return;

		int rKills = GameManager.Instance?.GetKills(Team.Radiant) ?? 0;
		int dKills = GameManager.Instance?.GetKills(Team.Dire) ?? 0;
		_killsLabel.Text = $"{rKills} - {dKills}";
	}

	void UpdateClock()
	{
		if (_clockLabel != null)
		{
			double time = GameManager.Instance?.GameTime ?? 0;
			int minutes = (int)(time / 60);
			int seconds = (int)(time % 60);
			_clockLabel.Text = $"{minutes:D2}:{seconds:D2}";
		}

		if (_dayNightLabel != null)
		{
			bool isNight = GameManager.Instance?.IsNight ?? false;
			_dayNightLabel.Text = isNight ? "NIGHT" : "DAY";
			_dayNightLabel.AddThemeColorOverride("font_color",
				isNight ? new Color(0.62f, 0.76f, 1f) : new Color(1f, 0.86f, 0.45f));
		}
	}

	void UpdateAbilityCooldowns()
	{
		if (_hero == null)
			return;

		var abilities = _hero.GetAbilities();
		for (int i = 0; i < _abilityButtons.Length; i++)
		{
			if (_abilityButtons[i] == null || _abilityCooldowns[i] == null)
				continue;

			if (i >= abilities.Count)
			{
				_abilityButtons[i].Disabled = true;
				_abilityCooldowns[i].Text = "EMPTY";
				if (_abilityNameLabels[i] != null)
					_abilityNameLabels[i].Text = GetDefaultAbilityLabel(i);
				if (_abilityIcons[i] != null)
					_abilityIcons[i].Texture = HudIconFactory.CreateAbilityIcon("empty");
				if (_abilityCooldownOverlays[i] != null)
					_abilityCooldownOverlays[i].SetFill(0f);
				if (_abilityCooldownOverlayLabels[i] != null)
					_abilityCooldownOverlayLabels[i].Visible = false;
				if (i < _skillLevelLabels.Length && _skillLevelLabels[i] != null)
					_skillLevelLabels[i].Visible = false;
				if (i < _skillNameLabels.Length && _skillNameLabels[i] != null)
					_skillNameLabels[i].Text = GetDefaultAbilityLabel(i);
				if (i < _skillLearnButtons.Length && _skillLearnButtons[i] != null)
					_skillLearnButtons[i].Visible = false;
				continue;
			}

			var ability = abilities[i];
			if (_abilityNameLabels[i] != null)
				_abilityNameLabels[i].Text = ability.AbilityName;
			if (i < _skillNameLabels.Length && _skillNameLabels[i] != null)
				_skillNameLabels[i].Text = ability.AbilityName;
			if (_abilityIcons[i] != null)
				_abilityIcons[i].Texture = ability.Icon ?? GetDefaultAbilityIcon(i);
			if (i < _skillIcons.Length && _skillIcons[i] != null)
				_skillIcons[i].Texture = ability.Icon ?? GetDefaultAbilityIcon(i);
			if (_abilityFrames[i] != null)
				_abilityFrames[i].AddThemeStyleboxOverride("panel", GetAbilityFrameStyle(i, ability));
			if (ability.IsOnCooldown)
			{
				_abilityCooldowns[i].Text = $"{ability.CooldownRemaining:F1}s";
				_abilityButtons[i].Disabled = true;
				if (_abilityCooldownOverlays[i] != null)
					_abilityCooldownOverlays[i].SetFill(ability.Cooldown > 0f ? ability.CooldownRemaining / ability.Cooldown : 0f);
				if (_abilityCooldownOverlayLabels[i] != null)
				{
					_abilityCooldownOverlayLabels[i].Visible = true;
					_abilityCooldownOverlayLabels[i].Text = $"{Mathf.CeilToInt(ability.CooldownRemaining)}";
				}
			}
			else
			{
				_abilityCooldowns[i].Text = ability.IsLearned ? "READY" : "LEARN";
				_abilityButtons[i].Disabled = !ability.CanCast();
				if (_abilityCooldownOverlays[i] != null)
					_abilityCooldownOverlays[i].SetFill(0f);
				if (_abilityCooldownOverlayLabels[i] != null)
					_abilityCooldownOverlayLabels[i].Visible = false;
			}
		}
	}

	void UpdateInventoryView()
	{
		if (_hero == null)
			return;

		foreach (var pair in _itemSlotLabels)
		{
			var slot = pair.Key;
			var item = _hero.GetItem(slot);
			pair.Value.Text = item?.ShortLabel ?? GetEmptySlotLabel(slot);
			pair.Value.Visible = item?.Icon == null;

			if (_itemSlotMetaLabels.TryGetValue(slot, out var meta))
				meta.Text = item != null ? $"{item.Cost}g" : GetSlotHotkeyLabel(slot);

			if (_itemSlotIcons.TryGetValue(slot, out var icon))
			{
				icon.Texture = item?.Icon;
				icon.Visible = item?.Icon != null;
			}

			if (_itemSlotPanels.TryGetValue(slot, out var panel))
			{
				panel.AddThemeStyleboxOverride("panel", GetItemSlotStyle(slot, item));
				panel.TooltipText = item != null
					? $"{item.Name}\n{item.Description}"
					: $"{GetEmptySlotLabel(slot)} slot";
			}

			float cooldownRemaining = _hero.GetItemCooldownRemaining(slot);
			if (_itemCooldownOverlays.TryGetValue(slot, out var overlay))
			{
				float total = _hero.GetItemCooldownTotal(slot);
				overlay.SetFill(total > 0f ? cooldownRemaining / total : 0f);
			}
			if (_itemCooldownLabels.TryGetValue(slot, out var cooldownLabel))
			{
				cooldownLabel.Visible = cooldownRemaining > 0f;
				cooldownLabel.Text = cooldownRemaining > 0f ? $"{Mathf.CeilToInt(cooldownRemaining)}" : "";
			}
		}
	}

	void OnSkillLearnPressed(int index)
	{
		if (_hero == null)
			return;

		_hero.LevelUpAbility(index);
		UpdateHeroStats();
		UpdateAbilityCooldowns();
	}

	static StyleBoxFlat GetAbilityFrameStyle(int index, AbilityBase ability)
	{
		Color border = index == 3
			? new Color(0.92f, 0.74f, 0.22f, 0.82f)
			: ability.IsLearned
				? new Color(0.68f, 0.52f, 0.22f, 0.74f)
				: new Color(0.28f, 0.26f, 0.22f, 0.45f);

		Color bg = index switch
		{
			0 => new Color(0.16f, 0.24f, 0.34f, 1f),
			1 => new Color(0.12f, 0.25f, 0.18f, 1f),
			2 => new Color(0.28f, 0.18f, 0.12f, 1f),
			3 => new Color(0.32f, 0.22f, 0.08f, 1f),
			_ => new Color(0.14f, 0.14f, 0.16f, 1f)
		};

		if (!ability.IsLearned)
			bg = bg.Darkened(0.38f);

		return MakePanelStyle(bg, border, 10, 10, 10, 10, 2, 2, 2, 2, 0, 0, 0, 0);
	}

	static StyleBoxFlat GetItemSlotStyle(ItemSlot slot, InventoryItem? item)
	{
		Color bg = new Color(0.14f, 0.14f, 0.16f, 0.96f);
		Color border = new Color(0.36f, 0.30f, 0.20f, 0.35f);

		if (slot == ItemSlot.TPSlot)
		{
			bg = new Color(0.18f, 0.10f, 0.22f, 0.98f);
			border = new Color(0.86f, 0.56f, 1f, 0.78f);
		}
		else if (slot == ItemSlot.NeutralSlot)
		{
			bg = new Color(0.10f, 0.18f, 0.12f, 0.98f);
			border = new Color(0.72f, 1f, 0.62f, 0.80f);
		}
		else if (slot is ItemSlot.Backpack1 or ItemSlot.Backpack2 or ItemSlot.Backpack3)
		{
			bg = new Color(0.12f, 0.12f, 0.13f, 0.96f);
			border = new Color(0.30f, 0.30f, 0.30f, 0.38f);
		}
		else if (item != null)
		{
			border = item.Cost switch
			{
				>= 2600 => new Color(1f, 0.60f, 0.18f, 0.82f),
				>= 1500 => new Color(0.74f, 0.46f, 1f, 0.78f),
				>= 500 => new Color(0.50f, 0.78f, 1f, 0.76f),
				_ => new Color(0.68f, 0.68f, 0.72f, 0.68f)
			};
			bg = item.Cost switch
			{
				>= 2600 => new Color(0.26f, 0.14f, 0.08f, 0.98f),
				>= 1500 => new Color(0.16f, 0.10f, 0.22f, 0.98f),
				>= 500 => new Color(0.10f, 0.14f, 0.22f, 0.98f),
				_ => new Color(0.18f, 0.18f, 0.20f, 0.98f)
			};
		}

		return MakePanelStyle(bg, border, 10, 10, 10, 10, 1, 1, 1, 1, 0, 0, 0, 0);
	}

	static Texture2D GetDefaultAbilityIcon(int index) => index switch
	{
		0 => HudIconFactory.CreateAbilityIcon("cleave"),
		1 => HudIconFactory.CreateAbilityIcon("stone"),
		2 => HudIconFactory.CreateAbilityIcon("slam"),
		3 => HudIconFactory.CreateAbilityIcon("fury"),
		_ => HudIconFactory.CreateAbilityIcon("empty")
	};

	static string GetDefaultAbilityLabel(int index) => index switch
	{
		0 => "Q",
		1 => "W",
		2 => "E",
		3 => "R",
		4 => "D",
		5 => "F",
		_ => ""
	};

	static string GetEmptySlotLabel(ItemSlot slot) => slot switch
	{
		ItemSlot.Slot1 => "1",
		ItemSlot.Slot2 => "2",
		ItemSlot.Slot3 => "3",
		ItemSlot.Slot4 => "4",
		ItemSlot.Slot5 => "5",
		ItemSlot.Slot6 => "6",
		ItemSlot.TPSlot => "TP",
		ItemSlot.NeutralSlot => "NEUTRAL",
		ItemSlot.Backpack1 => "B1",
		ItemSlot.Backpack2 => "B2",
		ItemSlot.Backpack3 => "B3",
		_ => "?"
	};

	static string GetSlotHotkeyLabel(ItemSlot slot) => slot switch
	{
		ItemSlot.Slot1 => "1",
		ItemSlot.Slot2 => "2",
		ItemSlot.Slot3 => "3",
		ItemSlot.Slot4 => "4",
		ItemSlot.Slot5 => "5",
		ItemSlot.Slot6 => "6",
		ItemSlot.TPSlot => "T",
		ItemSlot.NeutralSlot => "N",
		ItemSlot.Backpack1 => "7",
		ItemSlot.Backpack2 => "8",
		ItemSlot.Backpack3 => "9",
		_ => ""
	};

	void OnAbilityPressed(int index)
	{
		_hero?.CastAbility(index, _hero.GlobalPosition + _hero.Transform.Basis.Z * 5f);
	}
}
