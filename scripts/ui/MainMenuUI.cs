using Godot;
using AetherSurge.Core;

namespace AetherSurge.UI;

/// <summary>
/// Main menu with responsive layout for desktop and mobile.
/// </summary>
public partial class MainMenuUI : Control
{
    Button? _playButton;
    Button? _logicFlowButton;
    Button? _settingsButton;
    Button? _exitButton;
    VBoxContainer? _menuContainer;
    Control? _settingsPanel;
    bool _settingsVisible;

    public override void _Ready()
    {
        BuildUI();
    }

    void BuildUI()
    {
        // Full-screen background
        var bg = new ColorRect();
        bg.Color = new Color(0.03f, 0.04f, 0.06f, 1);
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        // Animated background particles effect
        var bgPanel = new Panel();
        bgPanel.SetAnchorsPreset(LayoutPreset.FullRect);
        var bgStyle = new StyleBoxFlat();
        bgStyle.BgColor = new Color(0.05f, 0.06f, 0.1f, 0.8f);
        bgPanel.AddThemeStyleboxOverride("panel", bgStyle);
        AddChild(bgPanel);

        // Center container
        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        _menuContainer = new VBoxContainer();
        _menuContainer.CustomMinimumSize = new Vector2(400, 0);
        _menuContainer.AddThemeConstantOverride("separation", 20);
        center.AddChild(_menuContainer);

        // Title
        var title = new Label();
        title.Text = "AETHER SURGE";
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddThemeFontSizeOverride("font_size", 64);
        title.AddThemeColorOverride("font_color", new Color(0.4f, 0.7f, 1f, 1));
        _menuContainer.AddChild(title);

        // Subtitle
        var subtitle = new Label();
        subtitle.Text = "Battle Arena";
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        subtitle.AddThemeFontSizeOverride("font_size", 24);
        subtitle.AddThemeColorOverride("font_color", new Color(0.6f, 0.65f, 0.7f, 1));
        _menuContainer.AddChild(subtitle);

        // Spacer
        var spacer = new Control();
        spacer.CustomMinimumSize = new Vector2(0, 40);
        _menuContainer.AddChild(spacer);

        // Play button
        _playButton = CreateMenuButton("PLAY", new Color(0.2f, 0.6f, 0.3f, 1));
        _playButton.Pressed += OnPlayPressed;
        _menuContainer.AddChild(_playButton);

        // Logic Flow button
        _logicFlowButton = CreateMenuButton("LOGIC FLOW", new Color(0.45f, 0.3f, 0.65f, 1));
        _logicFlowButton.Pressed += OnLogicFlowPressed;
        _menuContainer.AddChild(_logicFlowButton);

        // Settings button
        _settingsButton = CreateMenuButton("SETTINGS", new Color(0.3f, 0.4f, 0.6f, 1));
        _settingsButton.Pressed += OnSettingsPressed;
        _menuContainer.AddChild(_settingsButton);

        // Exit button
        _exitButton = CreateMenuButton("EXIT", new Color(0.6f, 0.25f, 0.25f, 1));
        _exitButton.Pressed += OnExitPressed;
        _menuContainer.AddChild(_exitButton);

        // Version label
        var version = new Label();
        version.Text = "v0.1.0 — Alpha";
        version.HorizontalAlignment = HorizontalAlignment.Center;
        version.AddThemeFontSizeOverride("font_size", 14);
        version.AddThemeColorOverride("font_color", new Color(0.4f, 0.4f, 0.5f, 1));
        _menuContainer.AddChild(version);

        BuildSettingsPanel();
    }

    public static Button CreateMenuButton(string text, Color color)
    {
        var button = new Button();
        button.Text = text;
        button.CustomMinimumSize = new Vector2(300, 60);

        var style = new StyleBoxFlat();
        style.BgColor = color;
        style.CornerRadiusTopLeft = 8;
        style.CornerRadiusTopRight = 8;
        style.CornerRadiusBottomLeft = 8;
        style.CornerRadiusBottomRight = 8;
        style.ContentMarginLeft = 20;
        style.ContentMarginRight = 20;
        style.ContentMarginTop = 10;
        style.ContentMarginBottom = 10;
        button.AddThemeStyleboxOverride("normal", style);

        var hoverStyle = (StyleBoxFlat)style.Duplicate();
        hoverStyle.BgColor = color.Lightened(0.2f);
        button.AddThemeStyleboxOverride("hover", hoverStyle);

        var pressedStyle = (StyleBoxFlat)style.Duplicate();
        pressedStyle.BgColor = color.Darkened(0.2f);
        button.AddThemeStyleboxOverride("pressed", pressedStyle);

        button.AddThemeFontSizeOverride("font_size", 22);
        button.AddThemeColorOverride("font_color", Colors.White);

        return button;
    }

    void BuildSettingsPanel()
    {
        _settingsPanel = new PanelContainer();
        _settingsPanel.SetAnchorsPreset(LayoutPreset.Center);
        _settingsPanel.CustomMinimumSize = new Vector2(500, 400);
        _settingsPanel.Position = new Vector2(-250, -200);
        _settingsPanel.Visible = false;

        var style = new StyleBoxFlat();
        style.BgColor = new Color(0.1f, 0.12f, 0.18f, 0.95f);
        style.CornerRadiusTopLeft = 12;
        style.CornerRadiusTopRight = 12;
        style.CornerRadiusBottomLeft = 12;
        style.CornerRadiusBottomRight = 12;
        style.ContentMarginLeft = 30;
        style.ContentMarginRight = 30;
        style.ContentMarginTop = 20;
        style.ContentMarginBottom = 20;
        _settingsPanel.AddThemeStyleboxOverride("panel", style);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 15);
        _settingsPanel.AddChild(vbox);

        var settingsTitle = new Label();
        settingsTitle.Text = "Settings";
        settingsTitle.HorizontalAlignment = HorizontalAlignment.Center;
        settingsTitle.AddThemeFontSizeOverride("font_size", 28);
        settingsTitle.AddThemeColorOverride("font_color", Colors.White);
        vbox.AddChild(settingsTitle);

        // Graphics quality
        AddSettingRow(vbox, "Graphics", new string[] { "Low", "Medium", "High" });

        // Audio volume
        var audioRow = new HBoxContainer();
        var audioLabel = new Label();
        audioLabel.Text = "Volume";
        audioLabel.CustomMinimumSize = new Vector2(150, 0);
        audioLabel.AddThemeColorOverride("font_color", Colors.White);
        audioRow.AddChild(audioLabel);
        var slider = new HSlider();
        slider.MinValue = 0;
        slider.MaxValue = 100;
        slider.Value = 80;
        slider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        audioRow.AddChild(slider);
        vbox.AddChild(audioRow);

        // Close button
        var closeBtn = CreateMenuButton("CLOSE", new Color(0.5f, 0.3f, 0.3f, 1));
        closeBtn.Pressed += () =>
        {
            _settingsPanel!.Visible = false;
            _settingsVisible = false;
        };
        vbox.AddChild(closeBtn);

        AddChild(_settingsPanel);
    }

    void AddSettingRow(VBoxContainer parent, string label, string[] options)
    {
        var row = new HBoxContainer();
        var lbl = new Label();
        lbl.Text = label;
        lbl.CustomMinimumSize = new Vector2(150, 0);
        lbl.AddThemeColorOverride("font_color", Colors.White);
        row.AddChild(lbl);
        var optionBtn = new OptionButton();
        foreach (var opt in options)
            optionBtn.AddItem(opt);
        optionBtn.Selected = 1;
        optionBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(optionBtn);
        parent.AddChild(row);
    }

    void OnPlayPressed()
    {
        GameManager.Instance?.LoadHeroSelectScene();
    }

    void OnLogicFlowPressed()
    {
        GetTree().ChangeSceneToFile("res://scenes/LogicFlowEditor.tscn");
    }

    void OnSettingsPressed()
    {
        if (_settingsPanel == null) return;
        _settingsVisible = !_settingsVisible;
        _settingsPanel.Visible = _settingsVisible;
    }

    void OnExitPressed()
    {
        GetTree().Quit();
    }
}
