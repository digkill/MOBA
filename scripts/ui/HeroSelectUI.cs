using Godot;
using System.Collections.Generic;
using System.Linq;
using AetherSurge.Core;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

public partial class HeroSelectUI : Control
{
    HeroDefinition[] _heroes = System.Array.Empty<HeroDefinition>();
    HeroDefinition? _selectedHero;
    VBoxContainer? _detailsPanel;
    HeroLivePortraitView? _detailPortrait;
    Label? _heroNameLabel;
    Label? _heroTitleLabel;
    RichTextLabel? _heroDescriptionLabel;
    Label? _heroRolesLabel;
    Button? _lockInButton;
    readonly Dictionary<string, PanelContainer> _heroCards = new();
    readonly Dictionary<string, HeroLivePortraitView> _cardPortraits = new();

    public override void _Ready()
    {
        HeroRegistry.EnsureLoaded();
        _heroes = HeroRegistry.GetAll().OrderBy(hero => hero.DisplayName).ToArray();
        _selectedHero = _heroes.FirstOrDefault(hero => hero.HeroId == GameManager.Instance?.SelectedHeroId)
            ?? _heroes.FirstOrDefault(hero => hero.HeroId == HeroRegistry.DefaultPlayerHeroId)
            ?? _heroes.FirstOrDefault();

        BuildUi();
        RefreshDetails();
        UpdateCardSelectionStyles();
    }

    void BuildUi()
    {
        var background = new ColorRect
        {
            Color = new Color(0.04f, 0.05f, 0.07f, 1f)
        };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var atmosphere = new Panel();
        atmosphere.SetAnchorsPreset(LayoutPreset.FullRect);
        var atmosphereStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.13f, 0.76f)
        };
        atmosphere.AddThemeStyleboxOverride("panel", atmosphereStyle);
        AddChild(atmosphere);

        var root = new MarginContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("margin_left", 32);
        root.AddThemeConstantOverride("margin_top", 24);
        root.AddThemeConstantOverride("margin_right", 32);
        root.AddThemeConstantOverride("margin_bottom", 24);
        AddChild(root);

        var layout = new HBoxContainer();
        layout.AddThemeConstantOverride("separation", 24);
        root.AddChild(layout);

        var left = new VBoxContainer();
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddThemeConstantOverride("separation", 18);
        layout.AddChild(left);

        left.AddChild(CreateTitleBlock());
        left.AddChild(CreateHeroGrid());

        _detailsPanel = new VBoxContainer();
        _detailsPanel.CustomMinimumSize = new Vector2(420, 0);
        _detailsPanel.AddThemeConstantOverride("separation", 16);
        layout.AddChild(WrapPanel(_detailsPanel, new Color(0.10f, 0.11f, 0.16f, 0.96f), 18));

        _detailPortrait = new HeroLivePortraitView
        {
            CustomMinimumSize = new Vector2(0, 360),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ViewportPixelSize = 512,
            SpinEnabled = true,
            SpinSpeedDegrees = 12f
        };
        _detailsPanel.AddChild(WrapPanel(_detailPortrait, new Color(0.06f, 0.07f, 0.10f, 1f), 14));

        _heroNameLabel = CreateLabel("", 36, new Color(0.92f, 0.96f, 1f, 1f));
        _detailsPanel.AddChild(_heroNameLabel);

        _heroTitleLabel = CreateLabel("", 18, new Color(0.88f, 0.70f, 0.34f, 1f));
        _detailsPanel.AddChild(_heroTitleLabel);

        _heroRolesLabel = CreateLabel("", 16, new Color(0.70f, 0.82f, 0.92f, 1f));
        _detailsPanel.AddChild(_heroRolesLabel);

        _heroDescriptionLabel = new RichTextLabel
        {
            FitContent = true,
            ScrollActive = false,
            BbcodeEnabled = false
        };
        _heroDescriptionLabel.AddThemeFontSizeOverride("normal_font_size", 16);
        _detailsPanel.AddChild(_heroDescriptionLabel);

        var spacer = new Control
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _detailsPanel.AddChild(spacer);

        _lockInButton = MainMenuUI.CreateMenuButton("LOCK IN", new Color(0.72f, 0.24f, 0.18f, 1f));
        _lockInButton.CustomMinimumSize = new Vector2(0, 72);
        _lockInButton.Pressed += OnLockInPressed;
        _detailsPanel.AddChild(_lockInButton);

        var backButton = MainMenuUI.CreateMenuButton("BACK", new Color(0.24f, 0.34f, 0.52f, 1f));
        backButton.Pressed += () => GameManager.Instance?.LoadMainMenu();
        _detailsPanel.AddChild(backButton);
    }

    Control CreateTitleBlock()
    {
        var wrapper = new VBoxContainer();
        wrapper.AddThemeConstantOverride("separation", 8);

        wrapper.AddChild(CreateLabel("HERO SELECTION", 42, new Color(0.96f, 0.96f, 1f, 1f)));
        wrapper.AddChild(CreateLabel("Pick your hero, lock it in, then the battlefield opens after a 10-second countdown.", 16, new Color(0.72f, 0.78f, 0.88f, 1f)));
        return wrapper;
    }

    Control CreateHeroGrid()
    {
        var panel = new VBoxContainer();
        panel.AddThemeConstantOverride("separation", 12);

        var grid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);

        _heroCards.Clear();
        _cardPortraits.Clear();
        foreach (HeroDefinition hero in _heroes)
            grid.AddChild(CreateHeroCard(hero));

        panel.AddChild(WrapPanel(grid, new Color(0.09f, 0.10f, 0.15f, 0.94f), 18));
        return panel;
    }

    Control CreateHeroCard(HeroDefinition hero)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(220, 0),
            MouseFilter = MouseFilterEnum.Stop
        };
        ApplyCardStyle(card, hero == _selectedHero);
        _heroCards[hero.HeroId] = card;

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        content.MouseFilter = MouseFilterEnum.Ignore;
        card.AddChild(content);

        var portrait = new HeroLivePortraitView
        {
            CustomMinimumSize = new Vector2(0, 150),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ViewportPixelSize = 256,
            SpinEnabled = true,
            SpinSpeedDegrees = hero == _selectedHero ? 10f : 4f
        };
        portrait.SetHero(hero);
        content.AddChild(portrait);
        _cardPortraits[hero.HeroId] = portrait;

        var nameLabel = CreateLabel(hero.DisplayName, 18, Colors.White);
        nameLabel.MouseFilter = MouseFilterEnum.Ignore;
        content.AddChild(nameLabel);

        var titleLabel = CreateLabel(hero.Title, 13, new Color(0.72f, 0.78f, 0.88f, 1f));
        titleLabel.MouseFilter = MouseFilterEnum.Ignore;
        content.AddChild(titleLabel);

        card.GuiInput += inputEvent =>
        {
            if (inputEvent is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                SelectHero(hero);
        };

        return card;
    }

    void SelectHero(HeroDefinition hero)
    {
        if (_selectedHero?.HeroId == hero.HeroId)
            return;

        _selectedHero = hero;
        UpdateCardSelectionStyles();
        RefreshDetails();
    }

    void UpdateCardSelectionStyles()
    {
        foreach (HeroDefinition hero in _heroes)
        {
            if (!_heroCards.TryGetValue(hero.HeroId, out PanelContainer? card))
                continue;

            ApplyCardStyle(card, hero == _selectedHero);

            if (_cardPortraits.TryGetValue(hero.HeroId, out HeroLivePortraitView? portrait))
                portrait.SpinSpeedDegrees = hero == _selectedHero ? 10f : 4f;
        }
    }

    static void ApplyCardStyle(PanelContainer card, bool selected)
    {
        var style = new StyleBoxFlat
        {
            BgColor = selected ? new Color(0.62f, 0.20f, 0.14f, 1f) : new Color(0.14f, 0.16f, 0.22f, 1f),
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            ContentMarginLeft = 12,
            ContentMarginTop = 12,
            ContentMarginRight = 12,
            ContentMarginBottom = 12,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            BorderColor = selected ? new Color(1f, 0.72f, 0.46f, 1f) : new Color(0.26f, 0.30f, 0.38f, 1f)
        };
        card.AddThemeStyleboxOverride("panel", style);
    }

    PanelContainer WrapPanel(Control child, Color background, int radius)
    {
        var panel = new PanelContainer();
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;

        var style = new StyleBoxFlat
        {
            BgColor = background,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = 18,
            ContentMarginTop = 18,
            ContentMarginRight = 18,
            ContentMarginBottom = 18,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.34f, 0.30f, 0.22f, 0.75f)
        };
        panel.AddThemeStyleboxOverride("panel", style);
        panel.AddChild(child);
        return panel;
    }

    Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    void RefreshDetails()
    {
        if (_selectedHero == null)
            return;

        _detailPortrait?.SetHero(_selectedHero);

        if (_heroNameLabel != null)
            _heroNameLabel.Text = _selectedHero.DisplayName;
        if (_heroTitleLabel != null)
            _heroTitleLabel.Text = _selectedHero.Title;
        if (_heroRolesLabel != null)
            _heroRolesLabel.Text = $"Roles: {string.Join(", ", _selectedHero.Roles.Select(role => role.ToString()))}";
        if (_heroDescriptionLabel != null)
            _heroDescriptionLabel.Text = _selectedHero.Description;
        if (_lockInButton != null)
            _lockInButton.Text = $"LOCK IN {_selectedHero.DisplayName.ToUpperInvariant()}";
    }

    void OnLockInPressed()
    {
        if (_selectedHero == null)
            return;

        GameManager.Instance?.SetSelectedHero(_selectedHero.HeroId);
        GameManager.Instance?.LoadGameScene();
    }
}
