using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AetherSurge.LogicFlow;

/// <summary>
/// Workspace where blocks are placed, connected and arranged.
/// Supports drag-and-drop from palette, block snapping, and connection drawing.
/// </summary>
public partial class BlockWorkspace : Control
{
    readonly List<LogicBlock> _blocks = new();
    int _nextBlockId = 1;
    const float SnapDistance = 30f;
    const float GridSize = 20f;

    LogicBlock? _highlightTarget;
    bool _showGrid = true;

    [Signal]
    public delegate void BlockCountChangedEventHandler(int count);
    [Signal]
    public delegate void ProgramChangedEventHandler();

    public override void _Ready()
    {
        ClipContents = true;
        CustomMinimumSize = new Vector2(600, 400);
    }

    public override void _Draw()
    {
        // Background
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.16f, 0.17f, 0.21f));

        // Grid
        if (_showGrid)
            DrawGrid();

        // Connection lines between blocks
        DrawConnections();

        // Drop zone hint
        if (_blocks.Count == 0)
            DrawEmptyHint();
    }

    void DrawGrid()
    {
        Color gridColor = new(0.2f, 0.21f, 0.25f);

        for (float x = 0; x < Size.X; x += GridSize)
            DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), gridColor, 1f);

        for (float y = 0; y < Size.Y; y += GridSize)
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), gridColor, 1f);
    }

    void DrawConnections()
    {
        foreach (var block in _blocks)
        {
            if (block.NextBlock != null && _blocks.Contains(block.NextBlock))
            {
                Vector2 from = block.GetBottomConnector();
                Vector2 to = block.NextBlock.GetTopConnector();

                // Draw notch connector
                DrawConnectionLine(from, to, block.Definition.Color);
            }

            // Draw lines to inner blocks (for C-blocks)
            if (block.Definition.Shape == BlockShape.CBlock && block.InnerBlocks.Count > 0)
            {
                var first = block.InnerBlocks[0];
                Vector2 innerFrom = new(block.Position.X + 20, block.Position.Y + 50);
                Vector2 innerTo = first.GetTopConnector();
                DrawConnectionLine(innerFrom, innerTo, block.Definition.Color.Darkened(0.2f));
            }
        }
    }

    void DrawConnectionLine(Vector2 from, Vector2 to, Color color)
    {
        // Draw notch shape
        float notchW = 10;
        float notchH = 4;

        // From bottom notch
        DrawLine(from - new Vector2(notchW, 0), from + new Vector2(notchW, 0), color, 2f);
        DrawLine(from - new Vector2(notchW, 0), from - new Vector2(notchW, -notchH), color, 2f);
        DrawLine(from + new Vector2(notchW, 0), from + new Vector2(notchW, notchH), color, 2f);

        // Connecting line
        if (Mathf.Abs(from.Y - to.Y) > 2)
        {
            float midY = (from.Y + to.Y) / 2;
            DrawLine(from + new Vector2(0, notchH), new Vector2(from.X, midY), color, 2f);
            DrawLine(new Vector2(from.X, midY), new Vector2(to.X, midY), color, 2f);
            DrawLine(new Vector2(to.X, midY), to, color, 2f);
        }
    }

    void DrawEmptyHint()
    {
        var font = ThemeDB.FallbackFont;
        if (font == null) return;

        string text = "Перетащите блоки из палитры сюда";
        int fontSize = 18;
        Vector2 textSize = font.GetStringSize(text, HorizontalAlignment.Center, -1, fontSize);
        Vector2 pos = (Size - textSize) / 2;
        DrawString(font, pos + new Vector2(0, textSize.Y), text, HorizontalAlignment.Center,
            -1, fontSize, new Color(1, 1, 1, 0.2f));
    }

    // ── Drop handling ──

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        if (data.VariantType != Variant.Type.Dictionary) return false;
        var dict = data.AsGodotDictionary();
        return dict.ContainsKey("block_id");
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        var dict = data.AsGodotDictionary();
        if (!dict.ContainsKey("block_id")) return;

        string blockId = dict["block_id"].AsString();
        var def = BlockDefinition.GetAll().FirstOrDefault(b => b.Id == blockId);
        if (def == null) return;

        CreateBlockAt(def, atPosition);
    }

    public LogicBlock CreateBlockAt(BlockDefinition def, Vector2 position)
    {
        var block = LogicBlock.Create(def, _nextBlockId++);
        block.Position = SnapToGrid(position - new Vector2(block.CustomMinimumSize.X / 2, 0));

        block.BlockMoved += OnBlockMoved;
        block.BlockDropped += OnBlockDropped;
        block.BlockDeleteRequested += OnBlockDeleteRequested;

        _blocks.Add(block);
        AddChild(block);

        EmitSignal(SignalName.BlockCountChanged, _blocks.Count);
        EmitSignal(SignalName.ProgramChanged);
        QueueRedraw();

        return block;
    }

    void OnBlockMoved(LogicBlock block)
    {
        // Check for snap targets
        ClearHighlights();

        var snapTarget = FindSnapTarget(block);
        if (snapTarget != null)
        {
            snapTarget.SetHighlight(true);
            _highlightTarget = snapTarget;
        }

        QueueRedraw();
    }

    void OnBlockDropped(LogicBlock block)
    {
        ClearHighlights();

        // Check for snap connection
        var snapTarget = FindSnapTarget(block);
        if (snapTarget != null)
        {
            ConnectBlocks(snapTarget, block);
        }
        else
        {
            // Check if dropped on a C-block's inner area
            var cblock = FindCBlockTarget(block);
            if (cblock != null)
            {
                AddToCBlock(cblock, block);
            }
        }

        // Snap to grid
        block.Position = SnapToGrid(block.Position);

        // Delete if dragged to far left (back to palette area)
        if (block.Position.X < -50)
        {
            DeleteBlock(block);
        }

        EmitSignal(SignalName.ProgramChanged);
        QueueRedraw();
    }

    void OnBlockDeleteRequested(LogicBlock block)
    {
        DeleteBlock(block);
    }

    // ── Snap logic ──

    LogicBlock? FindSnapTarget(LogicBlock dragged)
    {
        if (dragged.Definition.Shape == BlockShape.Hat) return null;

        Vector2 dragTop = dragged.GetTopConnector();

        foreach (var block in _blocks)
        {
            if (block == dragged || block == dragged.NextBlock) continue;
            if (block.Definition.Shape == BlockShape.Condition) continue;

            Vector2 bottom = block.GetBottomConnector();
            if (dragTop.DistanceTo(bottom) < SnapDistance && block.NextBlock == null)
            {
                return block;
            }
        }
        return null;
    }

    LogicBlock? FindCBlockTarget(LogicBlock dragged)
    {
        foreach (var block in _blocks)
        {
            if (block == dragged) continue;
            if (block.Definition.Shape != BlockShape.CBlock) continue;

            var innerContainer = block.GetInnerContainer();
            if (innerContainer == null) continue;

            var innerRect = innerContainer.GetGlobalRect();
            var blockGlobal = dragged.GetGlobalRect();

            if (innerRect.Intersects(blockGlobal))
                return block;
        }
        return null;
    }

    void ConnectBlocks(LogicBlock top, LogicBlock bottom)
    {
        // Disconnect old connections
        if (top.NextBlock != null)
            top.NextBlock.PreviousBlock = null;
        if (bottom.PreviousBlock != null)
            bottom.PreviousBlock.NextBlock = null;

        top.NextBlock = bottom;
        bottom.PreviousBlock = top;

        // Snap position
        bottom.Position = new Vector2(
            top.Position.X,
            top.Position.Y + top.Size.Y + 2
        );
    }

    void AddToCBlock(LogicBlock cblock, LogicBlock inner)
    {
        // Remove from workspace direct placement and add to inner container
        if (inner.PreviousBlock != null)
        {
            inner.PreviousBlock.NextBlock = null;
            inner.PreviousBlock = null;
        }

        cblock.AddInnerBlock(inner);

        var container = cblock.GetInnerContainer();
        if (container != null)
        {
            // Reparent the block
            inner.GetParent()?.RemoveChild(inner);
            container.AddChild(inner);
            inner.Position = Vector2.Zero;
        }
    }

    void ClearHighlights()
    {
        _highlightTarget?.SetHighlight(false);
        _highlightTarget = null;
    }

    // ── Public API ──

    public void DeleteBlock(LogicBlock block)
    {
        // Disconnect
        if (block.PreviousBlock != null)
            block.PreviousBlock.NextBlock = null;
        if (block.NextBlock != null)
            block.NextBlock.PreviousBlock = null;

        // Remove inner blocks from C-blocks
        foreach (var parent in _blocks)
        {
            if (parent.InnerBlocks.Contains(block))
                parent.RemoveInnerBlock(block);
        }

        _blocks.Remove(block);
        block.QueueFree();
        EmitSignal(SignalName.BlockCountChanged, _blocks.Count);
        EmitSignal(SignalName.ProgramChanged);
        QueueRedraw();
    }

    public void ClearAll()
    {
        foreach (var block in _blocks.ToList())
        {
            block.QueueFree();
        }
        _blocks.Clear();
        _nextBlockId = 1;
        EmitSignal(SignalName.BlockCountChanged, 0);
        EmitSignal(SignalName.ProgramChanged);
        QueueRedraw();
    }

    public List<LogicBlock> GetBlocks() => _blocks;

    public List<LogicBlock> GetEventBlocks() =>
        _blocks.Where(b => b.Definition.Shape == BlockShape.Hat).ToList();

    public List<LogicBlock> GetBlockChain(LogicBlock startBlock)
    {
        var chain = new List<LogicBlock>();
        var current = startBlock;
        while (current != null)
        {
            chain.Add(current);
            current = current.NextBlock;
        }
        return chain;
    }

    static Vector2 SnapToGrid(Vector2 pos)
    {
        return new Vector2(
            Mathf.Round(pos.X / GridSize) * GridSize,
            Mathf.Round(pos.Y / GridSize) * GridSize
        );
    }

    public override void _Process(double delta)
    {
        QueueRedraw();
    }

    // ── Serialization ──

    public Godot.Collections.Array<Godot.Collections.Dictionary> Serialize()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (var block in _blocks)
        {
            var dict = new Godot.Collections.Dictionary
            {
                { "id", block.UniqueId },
                { "block_id", block.BlockId },
                { "x", block.Position.X },
                { "y", block.Position.Y },
                { "next_id", block.NextBlock?.UniqueId ?? -1 },
                { "prev_id", block.PreviousBlock?.UniqueId ?? -1 }
            };

            var paramsDict = new Godot.Collections.Dictionary();
            foreach (var kvp in block.ParamValues)
                paramsDict[kvp.Key] = kvp.Value;
            dict["params"] = paramsDict;

            var innerIds = new Godot.Collections.Array<int>();
            foreach (var inner in block.InnerBlocks)
                innerIds.Add(inner.UniqueId);
            dict["inner_ids"] = innerIds;

            result.Add(dict);
        }
        return result;
    }

    public void Deserialize(Godot.Collections.Array<Godot.Collections.Dictionary> data)
    {
        ClearAll();

        var allDefs = BlockDefinition.GetAll();
        var idMap = new Dictionary<int, LogicBlock>();

        // First pass: create blocks
        foreach (var dict in data)
        {
            int uid = dict["id"].AsInt32();
            string blockId = dict["block_id"].AsString();
            float x = dict["x"].AsSingle();
            float y = dict["y"].AsSingle();

            var def = allDefs.FirstOrDefault(d => d.Id == blockId);
            if (def == null) continue;

            var block = CreateBlockAt(def, new Vector2(x, y));
            block.UniqueId = uid;
            block.Position = new Vector2(x, y);
            _nextBlockId = Mathf.Max(_nextBlockId, uid + 1);

            if (dict.ContainsKey("params") && dict["params"].VariantType == Variant.Type.Dictionary)
            {
                var paramsDict = dict["params"].AsGodotDictionary();
                foreach (var key in paramsDict.Keys)
                    block.ParamValues[key.AsString()] = paramsDict[key].AsString();
            }

            idMap[uid] = block;
        }

        // Second pass: connect blocks
        foreach (var dict in data)
        {
            int uid = dict["id"].AsInt32();
            int nextId = dict["next_id"].AsInt32();

            if (idMap.TryGetValue(uid, out var block) && nextId >= 0 &&
                idMap.TryGetValue(nextId, out var nextBlock))
            {
                block.NextBlock = nextBlock;
                nextBlock.PreviousBlock = block;
            }
        }
    }
}
