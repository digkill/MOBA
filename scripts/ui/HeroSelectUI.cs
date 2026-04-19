using Godot;
using System.Linq;
using AetherSurge.Core;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

public partial class HeroSelectUI : Control
{
    HeroDefinition[] _heroes = System.Array.Empty<HeroDefinition>();
    HeroDefinition? _selectedHero;
    VBoxContainer? _detailsPanel;
    Label? _heroNameLabel;
    Label? _heroTitleLabel;
    RichTextLabel? _heroDescriptionLabel;
    Label? _heroRolesLabel;
    Button? _lockInButton;

    public override void _Ready()
    {
        HeroRegistry.EnsureLoaded();
        _heroes = HeroRegistry.GetAll().OrderBy(hero => hero.DisplayName).ToArray();
        _selectedHero = _heroes.FirstOrDefault(hero => hero.HeroId == GameManager.Instance?.SelectedHeroId)
            ?? _heroes.FirstOrDefault(hero => hero.HeroId == HeroRegistry.DefaultPlayerHeroId)
            ?? _heroes.FirstOrDefault();

        BuildUi();
        RefreshDetails();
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
        _detailsPanel.CustomMinimumSize = new Vector2(380, 0);
        _detailsPanel.AddThemeConstantOverride("separation", 16);
        layout.AddChild(WrapPanel(_detailsPanel, new Color(0.10f, 0.11f, 0.16f, 0.96f), 18));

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
            Columns = 3,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);

        foreach (HeroDefinition hero in _heroes)
            grid.AddChild(CreateHeroCard(hero));

        panel.AddChild(WrapPanel(grid, new Color(0.09f, 0.10f, 0.15f, 0.94f), 18));
        return panel;
    }

    Button CreateHeroCard(HeroDefinition hero)
    {
        var button = new Button
        {
            Text = $"{hero.DisplayName}\n{hero.Title}",
            ClipText = true,
            CustomMinimumSize = new Vector2(0, 120),
            Alignment = HorizontalAlignment.Left,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };

        var normal = new StyleBoxFlat
        {
            BgColor = hero == _selectedHero ? new Color(0.62f, 0.20f, 0.14f, 1f) : new Color(0.14f, 0.16f, 0.22f, 1f),
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            ContentMarginLeft = 18,
            ContentMarginTop = 16,
            ContentMarginRight = 18,
            ContentMarginBottom = 16,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = hero == _selectedHero ? new Color(1f, 0.72f, 0.46f, 1f) : new Color(0.26f, 0.30f, 0.38f, 1f)
        };
        button.AddThemeStyleboxOverride("normal", normal);

        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = normal.BgColor.Lightened(0.12f);
        button.AddThemeStyleboxOverride("hover", hover);

        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = normal.BgColor.Darkened(0.08f);
        button.AddThemeStyleboxOverride("pressed", pressed);

        button.AddThemeFontSizeOverride("font_size", 18);
        button.AddThemeColorOverride("font_color", Colors.White);
        button.Pressed += () =>
        {
            _selectedHero = hero;
            RebuildUi();
        };
        return button;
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

    void RebuildUi()
    {
        foreach (Node child in GetChildren().OfType<Node>().ToArray())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        BuildUi();
        RefreshDetails();
    }

    void OnLockInPressed()
    {
        if (_selectedHero == null)
            return;

        GameManager.Instance?.SetSelectedHero(_selectedHero.HeroId);
        GameManager.Instance?.LoadGameScene();
    }
}
