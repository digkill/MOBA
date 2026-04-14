using Godot;

namespace AetherSurge.LogicFlow;

/// <summary>
/// Top-level Logic Flow editor scene. Combines toolbar, palette and workspace.
/// Full-screen editor accessible from main menu or in-game.
/// </summary>
public partial class LogicFlowEditor : Control
{
    BlockPalette? _palette;
    BlockWorkspace? _workspace;
    LogicFlowExecutor? _executor;

    Button? _runButton;
    Button? _stopButton;
    Button? _clearButton;
    Button? _saveButton;
    Button? _loadButton;
    Button? _backButton;
    Label? _statusLabel;
    Label? _blockCountLabel;
    Panel? _executionOverlay;
    RichTextLabel? _consoleOutput;

    bool _isRunning;

    const string SavePath = "user://logic_flow_save.dat";

    public override void _Ready()
    {
        BuildUI();
    }

    void BuildUI()
    {
        // Full-screen background
        var bg = new ColorRect();
        bg.Color = new Color(0.1f, 0.1f, 0.14f);
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var mainVBox = new VBoxContainer();
        mainVBox.SetAnchorsPreset(LayoutPreset.FullRect);
        mainVBox.AddThemeConstantOverride("separation", 0);
        AddChild(mainVBox);

        // ── Toolbar ──
        BuildToolbar(mainVBox);

        // ── Main content: palette + workspace + console ──
        var contentSplit = new HSplitContainer();
        contentSplit.SizeFlagsVertical = SizeFlags.ExpandFill;
        contentSplit.SplitOffset = 240;
        mainVBox.AddChild(contentSplit);

        // Palette (left)
        _palette = new BlockPalette();
        _palette.CustomMinimumSize = new Vector2(240, 0);
        contentSplit.AddChild(_palette);

        // Right side: workspace + console
        var rightVBox = new VBoxContainer();
        rightVBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rightVBox.AddThemeConstantOverride("separation", 0);
        contentSplit.AddChild(rightVBox);

        // Workspace
        var workspaceScroll = new ScrollContainer();
        workspaceScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        workspaceScroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rightVBox.AddChild(workspaceScroll);

        _workspace = new BlockWorkspace();
        _workspace.CustomMinimumSize = new Vector2(2000, 1500);
        _workspace.BlockCountChanged += OnBlockCountChanged;
        workspaceScroll.AddChild(_workspace);

        // Console output
        BuildConsole(rightVBox);

        // Execution overlay (shown when running)
        BuildExecutionOverlay();

        // Executor
        _executor = new LogicFlowExecutor();
        _executor.LogMessage += OnLogMessage;
        _executor.ExecutionStarted += OnExecutionStarted;
        _executor.ExecutionFinished += OnExecutionFinished;
        _executor.BlockExecuting += OnBlockExecuting;
        AddChild(_executor);
    }

    void BuildToolbar(VBoxContainer parent)
    {
        var toolbar = new PanelContainer();
        toolbar.CustomMinimumSize = new Vector2(0, 50);

        var toolbarStyle = new StyleBoxFlat();
        toolbarStyle.BgColor = new Color(0.08f, 0.09f, 0.12f);
        toolbarStyle.BorderWidthBottom = 2;
        toolbarStyle.BorderColor = new Color(0.2f, 0.25f, 0.35f, 0.5f);
        toolbarStyle.ContentMarginLeft = 12;
        toolbarStyle.ContentMarginRight = 12;
        toolbar.AddThemeStyleboxOverride("panel", toolbarStyle);
        parent.AddChild(toolbar);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);
        toolbar.AddChild(hbox);

        // Back button
        _backButton = CreateToolbarButton("← Назад", new Color(0.4f, 0.4f, 0.5f));
        _backButton.Pressed += OnBackPressed;
        hbox.AddChild(_backButton);

        // Separator
        var sep = new VSeparator();
        sep.CustomMinimumSize = new Vector2(2, 0);
        hbox.AddChild(sep);

        // Title
        var title = new Label();
        title.Text = "Поток Логики";
        title.AddThemeFontSizeOverride("font_size", 22);
        title.AddThemeColorOverride("font_color", new Color(0.6f, 0.75f, 1f));
        hbox.AddChild(title);

        var sep2 = new VSeparator();
        sep2.CustomMinimumSize = new Vector2(2, 0);
        hbox.AddChild(sep2);

        // Run
        _runButton = CreateToolbarButton("▶ Запуск", new Color(0.2f, 0.65f, 0.3f));
        _runButton.Pressed += OnRunPressed;
        hbox.AddChild(_runButton);

        // Stop
        _stopButton = CreateToolbarButton("⏹ Стоп", new Color(0.7f, 0.25f, 0.25f));
        _stopButton.Pressed += OnStopPressed;
        _stopButton.Disabled = true;
        hbox.AddChild(_stopButton);

        var sep3 = new VSeparator();
        sep3.CustomMinimumSize = new Vector2(2, 0);
        hbox.AddChild(sep3);

        // Clear
        _clearButton = CreateToolbarButton("🗑 Очистить", new Color(0.5f, 0.35f, 0.25f));
        _clearButton.Pressed += OnClearPressed;
        hbox.AddChild(_clearButton);

        // Save
        _saveButton = CreateToolbarButton("💾 Сохранить", new Color(0.3f, 0.4f, 0.6f));
        _saveButton.Pressed += OnSavePressed;
        hbox.AddChild(_saveButton);

        // Load
        _loadButton = CreateToolbarButton("📂 Загрузить", new Color(0.35f, 0.45f, 0.55f));
        _loadButton.Pressed += OnLoadPressed;
        hbox.AddChild(_loadButton);

        // Spacer
        var spacer = new Control();
        spacer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hbox.AddChild(spacer);

        // Block count
        _blockCountLabel = new Label();
        _blockCountLabel.Text = "Блоков: 0";
        _blockCountLabel.AddThemeFontSizeOverride("font_size", 14);
        _blockCountLabel.AddThemeColorOverride("font_color", new Color(0.6f, 0.65f, 0.7f));
        hbox.AddChild(_blockCountLabel);

        // Status
        _statusLabel = new Label();
        _statusLabel.Text = "Готов";
        _statusLabel.AddThemeFontSizeOverride("font_size", 14);
        _statusLabel.AddThemeColorOverride("font_color", new Color(0.5f, 0.8f, 0.5f));
        hbox.AddChild(_statusLabel);
    }

    void BuildConsole(VBoxContainer parent)
    {
        var consolePanel = new PanelContainer();
        consolePanel.CustomMinimumSize = new Vector2(0, 120);

        var consoleStyle = new StyleBoxFlat();
        consoleStyle.BgColor = new Color(0.06f, 0.06f, 0.08f);
        consoleStyle.BorderWidthTop = 1;
        consoleStyle.BorderColor = new Color(0.2f, 0.25f, 0.3f);
        consoleStyle.ContentMarginLeft = 8;
        consoleStyle.ContentMarginRight = 8;
        consoleStyle.ContentMarginTop = 4;
        consoleStyle.ContentMarginBottom = 4;
        consolePanel.AddThemeStyleboxOverride("panel", consoleStyle);
        parent.AddChild(consolePanel);

        var consoleVBox = new VBoxContainer();
        consoleVBox.AddThemeConstantOverride("separation", 2);
        consolePanel.AddChild(consoleVBox);

        var consoleHeader = new HBoxContainer();
        var consoleTitle = new Label();
        consoleTitle.Text = "Консоль";
        consoleTitle.AddThemeFontSizeOverride("font_size", 13);
        consoleTitle.AddThemeColorOverride("font_color", new Color(0.5f, 0.55f, 0.6f));
        consoleHeader.AddChild(consoleTitle);

        var consoleSpacer = new Control();
        consoleSpacer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        consoleHeader.AddChild(consoleSpacer);

        var clearConsoleBtn = new Button();
        clearConsoleBtn.Text = "Очистить";
        clearConsoleBtn.AddThemeFontSizeOverride("font_size", 11);
        var clearStyle = new StyleBoxFlat();
        clearStyle.BgColor = new Color(0.15f, 0.15f, 0.2f);
        clearStyle.CornerRadiusTopLeft = 3;
        clearStyle.CornerRadiusTopRight = 3;
        clearStyle.CornerRadiusBottomLeft = 3;
        clearStyle.CornerRadiusBottomRight = 3;
        clearConsoleBtn.AddThemeStyleboxOverride("normal", clearStyle);
        clearConsoleBtn.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.7f));
        clearConsoleBtn.Pressed += () => _consoleOutput?.Clear();
        consoleHeader.AddChild(clearConsoleBtn);
        consoleVBox.AddChild(consoleHeader);

        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        consoleVBox.AddChild(scroll);

        _consoleOutput = new RichTextLabel();
        _consoleOutput.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _consoleOutput.SizeFlagsVertical = SizeFlags.ExpandFill;
        _consoleOutput.BbcodeEnabled = true;
        _consoleOutput.AddThemeFontSizeOverride("normal_font_size", 12);
        _consoleOutput.AddThemeColorOverride("default_color", new Color(0.7f, 0.8f, 0.7f));
        _consoleOutput.ScrollFollowing = true;
        scroll.AddChild(_consoleOutput);
    }

    void BuildExecutionOverlay()
    {
        _executionOverlay = new Panel();
        _executionOverlay.SetAnchorsPreset(LayoutPreset.TopRight);
        _executionOverlay.CustomMinimumSize = new Vector2(200, 40);
        _executionOverlay.Position = new Vector2(-210, 55);
        _executionOverlay.Visible = false;

        var overlayStyle = new StyleBoxFlat();
        overlayStyle.BgColor = new Color(0.2f, 0.6f, 0.3f, 0.9f);
        overlayStyle.CornerRadiusTopLeft = 6;
        overlayStyle.CornerRadiusTopRight = 6;
        overlayStyle.CornerRadiusBottomLeft = 6;
        overlayStyle.CornerRadiusBottomRight = 6;
        _executionOverlay.AddThemeStyleboxOverride("panel", overlayStyle);

        var overlayLabel = new Label();
        overlayLabel.Text = "⚡ Выполняется...";
        overlayLabel.SetAnchorsPreset(LayoutPreset.Center);
        overlayLabel.HorizontalAlignment = HorizontalAlignment.Center;
        overlayLabel.AddThemeFontSizeOverride("font_size", 15);
        overlayLabel.AddThemeColorOverride("font_color", Colors.White);
        _executionOverlay.AddChild(overlayLabel);

        AddChild(_executionOverlay);
    }

    static Button CreateToolbarButton(string text, Color color)
    {
        var btn = new Button();
        btn.Text = text;
        btn.CustomMinimumSize = new Vector2(0, 34);

        var style = new StyleBoxFlat();
        style.BgColor = color;
        style.CornerRadiusTopLeft = 5;
        style.CornerRadiusTopRight = 5;
        style.CornerRadiusBottomLeft = 5;
        style.CornerRadiusBottomRight = 5;
        style.ContentMarginLeft = 12;
        style.ContentMarginRight = 12;
        btn.AddThemeStyleboxOverride("normal", style);

        var hover = (StyleBoxFlat)style.Duplicate();
        hover.BgColor = color.Lightened(0.15f);
        btn.AddThemeStyleboxOverride("hover", hover);

        var pressed = (StyleBoxFlat)style.Duplicate();
        pressed.BgColor = color.Darkened(0.15f);
        btn.AddThemeStyleboxOverride("pressed", pressed);

        var disabled = (StyleBoxFlat)style.Duplicate();
        disabled.BgColor = color.Darkened(0.5f);
        btn.AddThemeStyleboxOverride("disabled", disabled);

        btn.AddThemeFontSizeOverride("font_size", 14);
        btn.AddThemeColorOverride("font_color", Colors.White);

        return btn;
    }

    // ── Button handlers ──

    void OnRunPressed()
    {
        if (_workspace == null || _executor == null) return;

        _isRunning = true;
        _runButton!.Disabled = true;
        _stopButton!.Disabled = false;
        _statusLabel!.Text = "Выполняется...";
        _statusLabel.AddThemeColorOverride("font_color", new Color(1, 0.85f, 0.3f));
        _executionOverlay!.Visible = true;

        LogToConsole("[color=cyan]▶ Запуск программы...[/color]");

        _executor.Execute(_workspace);
    }

    void OnStopPressed()
    {
        _executor?.Stop();
        StopExecution();
        LogToConsole("[color=red]⏹ Программа остановлена[/color]");
    }

    void StopExecution()
    {
        _isRunning = false;
        _runButton!.Disabled = false;
        _stopButton!.Disabled = true;
        _statusLabel!.Text = "Готов";
        _statusLabel.AddThemeColorOverride("font_color", new Color(0.5f, 0.8f, 0.5f));
        _executionOverlay!.Visible = false;

        // Clear running state on blocks
        if (_workspace != null)
        {
            foreach (var block in _workspace.GetBlocks())
                block.SetRunning(false);
        }
    }

    void OnClearPressed()
    {
        if (_isRunning) OnStopPressed();
        _workspace?.ClearAll();
        LogToConsole("[color=gray]🗑 Рабочая область очищена[/color]");
    }

    void OnSavePressed()
    {
        if (_workspace == null) return;

        var data = _workspace.Serialize();
        var file = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
        if (file != null)
        {
            file.StoreString(Json.Stringify(data));
            file.Close();
            LogToConsole("[color=green]💾 Программа сохранена[/color]");
            _statusLabel!.Text = "Сохранено";
        }
        else
        {
            LogToConsole("[color=red]Ошибка сохранения[/color]");
        }
    }

    void OnLoadPressed()
    {
        if (_workspace == null) return;

        if (!Godot.FileAccess.FileExists(SavePath))
        {
            LogToConsole("[color=yellow]Нет сохранённой программы[/color]");
            return;
        }

        var file = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Read);
        if (file != null)
        {
            string json = file.GetAsText();
            file.Close();

            var parseResult = Json.ParseString(json);
            if (parseResult.VariantType == Variant.Type.Array)
            {
                var data = new Godot.Collections.Array<Godot.Collections.Dictionary>();
                foreach (var item in parseResult.AsGodotArray())
                {
                    if (item.VariantType == Variant.Type.Dictionary)
                        data.Add(item.AsGodotDictionary());
                }
                _workspace.Deserialize(data);
                LogToConsole("[color=green]📂 Программа загружена[/color]");
            }
        }
    }

    void OnBackPressed()
    {
        if (_isRunning) OnStopPressed();

        var tree = GetTree();
        tree.ChangeSceneToFile("res://scenes/MainMenu.tscn");
    }

    // ── Execution callbacks ──

    void OnLogMessage(string message)
    {
        LogToConsole(message);
    }

    void OnExecutionStarted()
    {
        LogToConsole("[color=cyan]Программа запущена[/color]");
    }

    void OnExecutionFinished()
    {
        StopExecution();
        LogToConsole("[color=cyan]✓ Программа завершена[/color]");
    }

    void OnBlockExecuting(int blockId)
    {
        if (_workspace == null) return;
        foreach (var block in _workspace.GetBlocks())
        {
            block.SetRunning(block.UniqueId == blockId);
        }
    }

    void OnBlockCountChanged(int count)
    {
        if (_blockCountLabel != null)
            _blockCountLabel.Text = $"Блоков: {count}";
    }

    void LogToConsole(string bbcodeText)
    {
        _consoleOutput?.AppendText(bbcodeText + "\n");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed)
        {
            if (key.Keycode == Key.F5)
            {
                if (_isRunning) OnStopPressed();
                else OnRunPressed();
            }
            else if (key.Keycode == Key.Escape)
            {
                if (_isRunning) OnStopPressed();
            }
        }
    }
}
