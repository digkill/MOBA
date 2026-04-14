using Godot;
using System.Collections.Generic;

namespace AetherSurge.LogicFlow;

/// <summary>
/// A single visual block in the workspace. Draggable, connectable, configurable.
/// </summary>
public partial class LogicBlock : PanelContainer
{
    public BlockDefinition Definition { get; private set; } = null!;
    public string BlockId => Definition.Id;
    public int UniqueId { get; set; }

    // Connections
    public LogicBlock? PreviousBlock { get; set; }
    public LogicBlock? NextBlock { get; set; }
    public List<LogicBlock> InnerBlocks { get; } = new();
    public LogicBlock? ConditionBlock { get; set; }

    // Parameter values (indexed by param name)
    public Dictionary<string, string> ParamValues { get; } = new();

    // Drag state
    bool _isDragging;
    Vector2 _dragOffset;

    // Visuals
    Label? _label;
    readonly List<Control> _paramControls = new();
    VBoxContainer? _innerContainer;
    Color _blockColor;

    const float BlockMinWidth = 180f;
    const float BlockHeight = 44f;
    const float NotchWidth = 20f;
    const float NotchHeight = 6f;
    const float InnerMinHeight = 40f;
    const float CornerRadius = 6f;

    [Signal]
    public delegate void BlockMovedEventHandler(LogicBlock block);
    [Signal]
    public delegate void BlockDroppedEventHandler(LogicBlock block);
    [Signal]
    public delegate void BlockDeleteRequestedEventHandler(LogicBlock block);

    public static LogicBlock Create(BlockDefinition def, int uniqueId)
    {
        var block = new LogicBlock();
        block.Definition = def;
        block.UniqueId = uniqueId;
        block._blockColor = def.Color;

        foreach (var p in def.Params)
            block.ParamValues[p.Name] = p.DefaultValue;

        block.MouseFilter = MouseFilterEnum.Stop;
        block.CustomMinimumSize = new Vector2(BlockMinWidth, BlockHeight);

        block.BuildVisuals();
        return block;
    }

    void BuildVisuals()
    {
        // Main style
        var style = new StyleBoxFlat();
        style.BgColor = _blockColor;
        style.CornerRadiusTopLeft = (int)CornerRadius;
        style.CornerRadiusTopRight = (int)CornerRadius;
        style.CornerRadiusBottomLeft = (int)CornerRadius;
        style.CornerRadiusBottomRight = (int)CornerRadius;
        style.BorderWidthBottom = 3;
        style.BorderWidthLeft = 1;
        style.BorderWidthRight = 1;
        style.BorderWidthTop = 1;
        style.BorderColor = _blockColor.Darkened(0.3f);
        style.ContentMarginLeft = 12;
        style.ContentMarginRight = 12;
        style.ContentMarginTop = 4;
        style.ContentMarginBottom = 4;

        if (Definition.Shape == BlockShape.Hat)
        {
            style.CornerRadiusTopLeft = 16;
            style.CornerRadiusTopRight = 16;
        }

        AddThemeStyleboxOverride("panel", style);

        var mainVBox = new VBoxContainer();
        mainVBox.AddThemeConstantOverride("separation", 4);
        AddChild(mainVBox);

        // Top row: label + params
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 6);
        mainVBox.AddChild(topRow);

        // Category icon (small colored circle)
        var icon = new ColorRect();
        icon.CustomMinimumSize = new Vector2(8, 8);
        icon.Color = _blockColor.Lightened(0.4f);
        topRow.AddChild(icon);

        _label = new Label();
        _label.Text = Definition.Label;
        _label.AddThemeColorOverride("font_color", Colors.White);
        _label.AddThemeFontSizeOverride("font_size", 14);
        _label.VerticalAlignment = VerticalAlignment.Center;
        topRow.AddChild(_label);

        // Parameter inputs
        foreach (var param in Definition.Params)
        {
            if (param.Type == ParamType.Condition)
            {
                var condSlot = new PanelContainer();
                condSlot.CustomMinimumSize = new Vector2(60, 24);
                var condStyle = new StyleBoxFlat();
                condStyle.BgColor = _blockColor.Darkened(0.3f);
                condStyle.CornerRadiusTopLeft = 12;
                condStyle.CornerRadiusTopRight = 12;
                condStyle.CornerRadiusBottomLeft = 12;
                condStyle.CornerRadiusBottomRight = 12;
                condSlot.AddThemeStyleboxOverride("panel", condStyle);
                var condLabel = new Label();
                condLabel.Text = param.Name;
                condLabel.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.5f));
                condLabel.AddThemeFontSizeOverride("font_size", 11);
                condLabel.HorizontalAlignment = HorizontalAlignment.Center;
                condSlot.AddChild(condLabel);
                topRow.AddChild(condSlot);
                _paramControls.Add(condSlot);
                continue;
            }

            if (param.Type == ParamType.Number || param.Type == ParamType.String)
            {
                var input = new LineEdit();
                input.Text = param.DefaultValue;
                input.CustomMinimumSize = new Vector2(50, 26);
                input.AddThemeFontSizeOverride("font_size", 12);

                var inputStyle = new StyleBoxFlat();
                inputStyle.BgColor = Colors.White;
                inputStyle.CornerRadiusTopLeft = 10;
                inputStyle.CornerRadiusTopRight = 10;
                inputStyle.CornerRadiusBottomLeft = 10;
                inputStyle.CornerRadiusBottomRight = 10;
                inputStyle.ContentMarginLeft = 6;
                inputStyle.ContentMarginRight = 6;
                input.AddThemeStyleboxOverride("normal", inputStyle);
                input.AddThemeColorOverride("font_color", new Color(0.1f, 0.1f, 0.1f));

                string paramName = param.Name;
                input.TextChanged += text => ParamValues[paramName] = text;
                topRow.AddChild(input);
                _paramControls.Add(input);
            }
            else if (param.Type == ParamType.Dropdown)
            {
                var dropdown = new OptionButton();
                dropdown.CustomMinimumSize = new Vector2(60, 26);
                dropdown.AddThemeFontSizeOverride("font_size", 12);
                foreach (var opt in param.Options)
                    dropdown.AddItem(opt);
                int idx = System.Array.IndexOf(param.Options, param.DefaultValue);
                if (idx >= 0) dropdown.Selected = idx;

                string paramName = param.Name;
                dropdown.ItemSelected += i =>
                {
                    if (i < param.Options.Length)
                        ParamValues[paramName] = param.Options[i];
                };
                topRow.AddChild(dropdown);
                _paramControls.Add(dropdown);
            }
        }

        // Delete button
        var deleteBtn = new Button();
        deleteBtn.Text = "×";
        deleteBtn.CustomMinimumSize = new Vector2(24, 24);
        deleteBtn.AddThemeFontSizeOverride("font_size", 16);
        deleteBtn.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.6f));
        var delStyle = new StyleBoxFlat();
        delStyle.BgColor = new Color(0, 0, 0, 0);
        deleteBtn.AddThemeStyleboxOverride("normal", delStyle);
        deleteBtn.AddThemeStyleboxOverride("hover", delStyle);
        deleteBtn.AddThemeStyleboxOverride("pressed", delStyle);
        deleteBtn.Pressed += () => EmitSignal(SignalName.BlockDeleteRequested, this);
        topRow.AddChild(deleteBtn);

        // C-block inner container
        if (Definition.Shape == BlockShape.CBlock)
        {
            _innerContainer = new VBoxContainer();
            _innerContainer.CustomMinimumSize = new Vector2(BlockMinWidth - 24, InnerMinHeight);
            _innerContainer.AddThemeConstantOverride("separation", 2);

            var innerPanel = new PanelContainer();
            var innerStyle = new StyleBoxFlat();
            innerStyle.BgColor = _blockColor.Darkened(0.4f);
            innerStyle.CornerRadiusTopLeft = 4;
            innerStyle.CornerRadiusTopRight = 4;
            innerStyle.CornerRadiusBottomLeft = 4;
            innerStyle.CornerRadiusBottomRight = 4;
            innerStyle.ContentMarginLeft = 16;
            innerStyle.ContentMarginRight = 4;
            innerStyle.ContentMarginTop = 6;
            innerStyle.ContentMarginBottom = 6;
            innerPanel.AddThemeStyleboxOverride("panel", innerStyle);
            innerPanel.AddChild(_innerContainer);

            mainVBox.AddChild(innerPanel);

            var dropHint = new Label();
            dropHint.Text = "⤵ перетащите блоки сюда";
            dropHint.AddThemeFontSizeOverride("font_size", 11);
            dropHint.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.3f));
            dropHint.HorizontalAlignment = HorizontalAlignment.Center;
            _innerContainer.AddChild(dropHint);
        }
    }

    // ── Drag & Drop ──

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    _isDragging = true;
                    _dragOffset = mb.Position;
                    ZIndex = 100;
                }
                else
                {
                    _isDragging = false;
                    ZIndex = 0;
                    EmitSignal(SignalName.BlockDropped, this);
                }
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion mm && _isDragging)
        {
            Position += mm.Relative;
            EmitSignal(SignalName.BlockMoved, this);
            GetViewport().SetInputAsHandled();
        }
    }

    // ── Connector geometry ──

    public Vector2 GetTopConnector()
    {
        return new Vector2(Position.X + Size.X / 2, Position.Y);
    }

    public Vector2 GetBottomConnector()
    {
        return new Vector2(Position.X + Size.X / 2, Position.Y + Size.Y);
    }

    public Rect2 GetSnapRect(float margin = 20f)
    {
        return new Rect2(
            Position.X - margin,
            Position.Y - margin,
            Size.X + margin * 2,
            Size.Y + margin * 2
        );
    }

    // ── Visual state ──

    public void SetHighlight(bool highlight)
    {
        var style = GetThemeStylebox("panel") as StyleBoxFlat;
        if (style == null) return;
        var s = (StyleBoxFlat)style.Duplicate();
        s.BorderColor = highlight ? Colors.White : _blockColor.Darkened(0.3f);
        s.BorderWidthBottom = highlight ? 3 : 3;
        s.BorderWidthTop = highlight ? 3 : 1;
        s.BorderWidthLeft = highlight ? 3 : 1;
        s.BorderWidthRight = highlight ? 3 : 1;
        AddThemeStyleboxOverride("panel", s);
    }

    public void SetError(bool error)
    {
        Modulate = error ? new Color(1, 0.5f, 0.5f) : Colors.White;
    }

    public void SetRunning(bool running)
    {
        Modulate = running ? new Color(1, 1, 0.7f) : Colors.White;
    }

    // ── Inner blocks (for C-blocks) ──

    public VBoxContainer? GetInnerContainer() => _innerContainer;

    public void AddInnerBlock(LogicBlock block)
    {
        if (_innerContainer == null) return;
        // Remove placeholder text if present
        foreach (var child in _innerContainer.GetChildren())
        {
            if (child is Label lbl && lbl.Text.Contains("перетащите"))
            {
                lbl.QueueFree();
                break;
            }
        }
        InnerBlocks.Add(block);
    }

    public void RemoveInnerBlock(LogicBlock block)
    {
        InnerBlocks.Remove(block);
        if (InnerBlocks.Count == 0 && _innerContainer != null)
        {
            var hint = new Label();
            hint.Text = "⤵ перетащите блоки сюда";
            hint.AddThemeFontSizeOverride("font_size", 11);
            hint.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.3f));
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            _innerContainer.AddChild(hint);
        }
    }

    public string GetParamValue(string name) =>
        ParamValues.GetValueOrDefault(name, "");

    public float GetParamFloat(string name, float defaultVal = 0f)
    {
        if (ParamValues.TryGetValue(name, out var val) && float.TryParse(val, out float result))
            return result;
        return defaultVal;
    }

    public int GetParamInt(string name, int defaultVal = 0)
    {
        if (ParamValues.TryGetValue(name, out var val) && int.TryParse(val, out int result))
            return result;
        return defaultVal;
    }
}
