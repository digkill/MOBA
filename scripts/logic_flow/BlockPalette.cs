using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AetherSurge.LogicFlow;

/// <summary>
/// Side panel with categorized blocks. Blocks are dragged from here into the workspace.
/// Supports collapsible categories and search.
/// </summary>
public partial class BlockPalette : PanelContainer
{
    readonly Dictionary<BlockCategory, List<BlockDefinition>> _categories = new();
    readonly Dictionary<BlockCategory, VBoxContainer> _categoryContainers = new();
    readonly Dictionary<BlockCategory, bool> _expanded = new();
    LineEdit? _searchField;
    VBoxContainer? _blockList;

    [Signal]
    public delegate void BlockDragStartedEventHandler(string blockId);

    public override void _Ready()
    {
        // Group blocks by category
        foreach (var block in BlockDefinition.GetAll())
        {
            if (!_categories.ContainsKey(block.Category))
                _categories[block.Category] = new List<BlockDefinition>();
            _categories[block.Category].Add(block);
            _expanded[block.Category] = true;
        }

        BuildUI();
    }

    void BuildUI()
    {
        CustomMinimumSize = new Vector2(240, 0);

        var style = new StyleBoxFlat();
        style.BgColor = new Color(0.12f, 0.13f, 0.17f, 1);
        style.ContentMarginLeft = 8;
        style.ContentMarginRight = 8;
        style.ContentMarginTop = 8;
        style.ContentMarginBottom = 8;
        AddThemeStyleboxOverride("panel", style);

        var mainVBox = new VBoxContainer();
        mainVBox.AddThemeConstantOverride("separation", 6);
        AddChild(mainVBox);

        // Title
        var title = new Label();
        title.Text = "БЛОКИ";
        title.AddThemeFontSizeOverride("font_size", 18);
        title.AddThemeColorOverride("font_color", new Color(0.7f, 0.75f, 0.85f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        mainVBox.AddChild(title);

        // Search
        _searchField = new LineEdit();
        _searchField.PlaceholderText = "Поиск блоков...";
        _searchField.CustomMinimumSize = new Vector2(0, 32);
        _searchField.AddThemeFontSizeOverride("font_size", 13);
        var searchStyle = new StyleBoxFlat();
        searchStyle.BgColor = new Color(0.18f, 0.19f, 0.24f);
        searchStyle.CornerRadiusTopLeft = 6;
        searchStyle.CornerRadiusTopRight = 6;
        searchStyle.CornerRadiusBottomLeft = 6;
        searchStyle.CornerRadiusBottomRight = 6;
        searchStyle.ContentMarginLeft = 8;
        searchStyle.ContentMarginRight = 8;
        _searchField.AddThemeStyleboxOverride("normal", searchStyle);
        _searchField.AddThemeColorOverride("font_color", Colors.White);
        _searchField.AddThemeColorOverride("font_placeholder_color", new Color(1, 1, 1, 0.3f));
        _searchField.TextChanged += OnSearchChanged;
        mainVBox.AddChild(_searchField);

        // Scrollable block list
        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        mainVBox.AddChild(scroll);

        _blockList = new VBoxContainer();
        _blockList.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _blockList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_blockList);

        // Build categories
        foreach (var cat in _categories.Keys.OrderBy(c => c))
        {
            BuildCategory(cat, _categories[cat]);
        }
    }

    void BuildCategory(BlockCategory category, List<BlockDefinition> blocks)
    {
        Color catColor = BlockDefinition.CategoryColors[category];
        string catName = GetCategoryName(category);

        // Category header button
        var header = new Button();
        header.Text = $"▼ {catName}";
        header.CustomMinimumSize = new Vector2(0, 32);
        header.AddThemeFontSizeOverride("font_size", 14);
        header.Alignment = HorizontalAlignment.Left;

        var headerStyle = new StyleBoxFlat();
        headerStyle.BgColor = catColor.Darkened(0.5f);
        headerStyle.CornerRadiusTopLeft = 4;
        headerStyle.CornerRadiusTopRight = 4;
        headerStyle.CornerRadiusBottomLeft = 4;
        headerStyle.CornerRadiusBottomRight = 4;
        headerStyle.ContentMarginLeft = 8;
        header.AddThemeStyleboxOverride("normal", headerStyle);

        var headerHover = (StyleBoxFlat)headerStyle.Duplicate();
        headerHover.BgColor = catColor.Darkened(0.35f);
        header.AddThemeStyleboxOverride("hover", headerHover);
        header.AddThemeColorOverride("font_color", Colors.White);

        header.Pressed += () => ToggleCategory(category, header);
        _blockList!.AddChild(header);

        // Block items container
        var container = new VBoxContainer();
        container.AddThemeConstantOverride("separation", 3);
        _blockList.AddChild(container);
        _categoryContainers[category] = container;

        foreach (var blockDef in blocks)
        {
            CreatePaletteItem(container, blockDef);
        }
    }

    void CreatePaletteItem(VBoxContainer parent, BlockDefinition def)
    {
        var item = new PanelContainer();
        item.CustomMinimumSize = new Vector2(0, 36);
        item.MouseFilter = MouseFilterEnum.Stop;
        item.TooltipText = def.Description;

        var style = new StyleBoxFlat();
        style.BgColor = def.Color;
        style.CornerRadiusTopLeft = 5;
        style.CornerRadiusTopRight = 5;
        style.CornerRadiusBottomLeft = 5;
        style.CornerRadiusBottomRight = 5;
        style.BorderWidthBottom = 2;
        style.BorderColor = def.Color.Darkened(0.3f);
        style.ContentMarginLeft = 10;
        style.ContentMarginRight = 10;
        style.ContentMarginTop = 3;
        style.ContentMarginBottom = 3;
        item.AddThemeStyleboxOverride("panel", style);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 6);
        item.AddChild(hbox);

        // Shape indicator
        string shapeIcon = def.Shape switch
        {
            BlockShape.Hat => "⚡",
            BlockShape.CBlock => "⊂",
            BlockShape.Condition => "◇",
            BlockShape.Cap => "⊥",
            _ => "▬"
        };
        var iconLabel = new Label();
        iconLabel.Text = shapeIcon;
        iconLabel.AddThemeFontSizeOverride("font_size", 14);
        iconLabel.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.7f));
        hbox.AddChild(iconLabel);

        var label = new Label();
        label.Text = def.Label;
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hbox.AddChild(label);

        // Store block ID in metadata
        item.SetMeta("block_id", def.Id);
        hbox.MouseFilter = MouseFilterEnum.Ignore;

        parent.AddChild(item);
    }

    // Palette items support Godot's built-in drag-and-drop
    public override Variant _GetDragData(Vector2 atPosition)
    {
        // Find which palette item is under the cursor
        var item = FindPaletteItemAt(atPosition);
        if (item == null) return default;

        string blockId = item.GetMeta("block_id").AsString();
        var def = BlockDefinition.GetAll().FirstOrDefault(b => b.Id == blockId);
        if (def == null) return default;

        // Create drag preview
        var preview = new PanelContainer();
        preview.CustomMinimumSize = new Vector2(160, 36);
        var previewStyle = new StyleBoxFlat();
        previewStyle.BgColor = def.Color;
        previewStyle.BgColor = new Color(previewStyle.BgColor.R, previewStyle.BgColor.G, previewStyle.BgColor.B, 0.8f);
        previewStyle.CornerRadiusTopLeft = 5;
        previewStyle.CornerRadiusTopRight = 5;
        previewStyle.CornerRadiusBottomLeft = 5;
        previewStyle.CornerRadiusBottomRight = 5;
        preview.AddThemeStyleboxOverride("panel", previewStyle);

        var previewLabel = new Label();
        previewLabel.Text = def.Label;
        previewLabel.AddThemeFontSizeOverride("font_size", 13);
        previewLabel.AddThemeColorOverride("font_color", Colors.White);
        previewLabel.HorizontalAlignment = HorizontalAlignment.Center;
        previewLabel.VerticalAlignment = VerticalAlignment.Center;
        preview.AddChild(previewLabel);

        SetDragPreview(preview);

        EmitSignal(SignalName.BlockDragStarted, blockId);

        return new Godot.Collections.Dictionary
        {
            { "source", "palette" },
            { "block_id", blockId }
        };
    }

    PanelContainer? FindPaletteItemAt(Vector2 position)
    {
        // Walk through all palette items to find which one contains this position
        foreach (var catContainer in _categoryContainers.Values)
        {
            foreach (var child in catContainer.GetChildren())
            {
                if (child is PanelContainer panel && panel.HasMeta("block_id"))
                {
                    var rect = panel.GetGlobalRect();
                    var localPos = GetGlobalRect().Position + position;
                    if (rect.HasPoint(localPos))
                        return panel;
                }
            }
        }
        return null;
    }

    void ToggleCategory(BlockCategory category, Button header)
    {
        _expanded[category] = !_expanded[category];
        bool expanded = _expanded[category];

        if (_categoryContainers.TryGetValue(category, out var container))
            container.Visible = expanded;

        string catName = GetCategoryName(category);
        header.Text = expanded ? $"▼ {catName}" : $"▶ {catName}";
    }

    void OnSearchChanged(string text)
    {
        string search = text.ToLower().Trim();

        foreach (var kvp in _categoryContainers)
        {
            bool anyVisible = false;
            foreach (var child in kvp.Value.GetChildren())
            {
                if (child is PanelContainer panel && panel.HasMeta("block_id"))
                {
                    string blockId = panel.GetMeta("block_id").AsString();
                    var def = BlockDefinition.GetAll().FirstOrDefault(b => b.Id == blockId);
                    bool visible = string.IsNullOrEmpty(search) ||
                        (def?.Label.ToLower().Contains(search) ?? false) ||
                        (def?.Description.ToLower().Contains(search) ?? false);
                    panel.Visible = visible;
                    if (visible) anyVisible = true;
                }
            }
            kvp.Value.Visible = anyVisible || string.IsNullOrEmpty(search);
        }
    }

    static string GetCategoryName(BlockCategory cat) => cat switch
    {
        BlockCategory.Events => "События",
        BlockCategory.Actions => "Действия",
        BlockCategory.Control => "Управление",
        BlockCategory.Conditions => "Условия",
        BlockCategory.Operators => "Операторы",
        BlockCategory.Variables => "Переменные",
        _ => cat.ToString()
    };
}
