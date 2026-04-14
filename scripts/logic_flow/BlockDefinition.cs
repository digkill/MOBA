using Godot;
using System.Collections.Generic;

namespace AetherSurge.LogicFlow;

public enum BlockCategory
{
    Events,
    Actions,
    Control,
    Conditions,
    Operators,
    Variables
}

public enum BlockShape
{
    Stack,      // regular connectable block
    Hat,        // top-only (event triggers)
    Condition,  // diamond-shaped boolean reporter
    CBlock,     // wraps inner blocks (if/while/repeat)
    Cap         // bottom-only (stop/end)
}

public enum ParamType
{
    None,
    Number,
    String,
    Dropdown,
    Condition
}

public class BlockParam
{
    public string Name { get; set; } = "";
    public ParamType Type { get; set; } = ParamType.None;
    public string DefaultValue { get; set; } = "";
    public string[] Options { get; set; } = System.Array.Empty<string>();
}

public class BlockDefinition
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public BlockCategory Category { get; set; }
    public BlockShape Shape { get; set; } = BlockShape.Stack;
    public Color Color { get; set; }
    public List<BlockParam> Params { get; set; } = new();
    public string Description { get; set; } = "";

    public static readonly Dictionary<BlockCategory, Color> CategoryColors = new()
    {
        { BlockCategory.Events,     new Color(0.30f, 0.69f, 0.31f) },  // green
        { BlockCategory.Actions,    new Color(0.13f, 0.59f, 0.95f) },  // blue
        { BlockCategory.Control,    new Color(1.00f, 0.60f, 0.00f) },  // orange
        { BlockCategory.Conditions, new Color(0.00f, 0.74f, 0.83f) },  // cyan
        { BlockCategory.Operators,  new Color(0.61f, 0.15f, 0.69f) },  // purple
        { BlockCategory.Variables,  new Color(0.91f, 0.30f, 0.24f) },  // red
    };

    public static List<BlockDefinition> GetAll()
    {
        var list = new List<BlockDefinition>();

        // ── Events ──
        list.Add(new BlockDefinition
        {
            Id = "event_start", Label = "Когда ▶ нажат",
            Category = BlockCategory.Events, Shape = BlockShape.Hat,
            Description = "Запускает программу"
        });
        list.Add(new BlockDefinition
        {
            Id = "event_enemy_near", Label = "Когда враг рядом",
            Category = BlockCategory.Events, Shape = BlockShape.Hat,
            Params = new() { new BlockParam { Name = "Дистанция", Type = ParamType.Number, DefaultValue = "15" } },
            Description = "Срабатывает когда враг ближе указанной дистанции"
        });
        list.Add(new BlockDefinition
        {
            Id = "event_low_hp", Label = "Когда HP ниже",
            Category = BlockCategory.Events, Shape = BlockShape.Hat,
            Params = new() { new BlockParam { Name = "%", Type = ParamType.Number, DefaultValue = "30" } },
            Description = "Срабатывает когда HP героя ниже порога"
        });
        list.Add(new BlockDefinition
        {
            Id = "event_timer", Label = "Каждые N секунд",
            Category = BlockCategory.Events, Shape = BlockShape.Hat,
            Params = new() { new BlockParam { Name = "Секунды", Type = ParamType.Number, DefaultValue = "5" } },
            Description = "Срабатывает периодически"
        });

        // ── Actions ──
        list.Add(new BlockDefinition
        {
            Id = "action_move_forward", Label = "Двигаться вперёд",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Params = new() { new BlockParam { Name = "Шагов", Type = ParamType.Number, DefaultValue = "5" } },
            Description = "Перемещает героя вперёд"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_move_to_enemy", Label = "Идти к ближайшему врагу",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Description = "Перемещает героя к ближайшему врагу"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_attack", Label = "Атаковать ближайшего",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Description = "Атакует ближайшего врага в радиусе"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_cast", Label = "Применить способность",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Params = new() { new BlockParam { Name = "Номер", Type = ParamType.Dropdown, DefaultValue = "1", Options = new[] { "1", "2", "3", "4" } } },
            Description = "Применяет выбранную способность"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_wait", Label = "Ждать",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Params = new() { new BlockParam { Name = "Секунд", Type = ParamType.Number, DefaultValue = "1" } },
            Description = "Пауза на указанное время"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_stop", Label = "Остановиться",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Description = "Прекращает движение"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_heal", Label = "Лечиться",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Description = "Использует лечение"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_retreat", Label = "Отступить на базу",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Description = "Движение к фонтану"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_patrol", Label = "Патрулировать линию",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Params = new() { new BlockParam { Name = "Линия", Type = ParamType.Dropdown, DefaultValue = "Mid", Options = new[] { "Top", "Mid", "Bot" } } },
            Description = "Патрулирует указанную линию"
        });
        list.Add(new BlockDefinition
        {
            Id = "action_say", Label = "Сказать",
            Category = BlockCategory.Actions, Shape = BlockShape.Stack,
            Params = new() { new BlockParam { Name = "Текст", Type = ParamType.String, DefaultValue = "Привет!" } },
            Description = "Показывает текстовое сообщение"
        });

        // ── Control ──
        list.Add(new BlockDefinition
        {
            Id = "control_if", Label = "Если",
            Category = BlockCategory.Control, Shape = BlockShape.CBlock,
            Params = new() { new BlockParam { Name = "Условие", Type = ParamType.Condition } },
            Description = "Выполняет вложенные блоки если условие истинно"
        });
        list.Add(new BlockDefinition
        {
            Id = "control_if_else", Label = "Если / Иначе",
            Category = BlockCategory.Control, Shape = BlockShape.CBlock,
            Params = new() { new BlockParam { Name = "Условие", Type = ParamType.Condition } },
            Description = "Ветвление: истина / ложь"
        });
        list.Add(new BlockDefinition
        {
            Id = "control_repeat", Label = "Повторить",
            Category = BlockCategory.Control, Shape = BlockShape.CBlock,
            Params = new() { new BlockParam { Name = "Раз", Type = ParamType.Number, DefaultValue = "10" } },
            Description = "Повторяет вложенные блоки N раз"
        });
        list.Add(new BlockDefinition
        {
            Id = "control_while", Label = "Пока",
            Category = BlockCategory.Control, Shape = BlockShape.CBlock,
            Params = new() { new BlockParam { Name = "Условие", Type = ParamType.Condition } },
            Description = "Повторяет пока условие истинно"
        });
        list.Add(new BlockDefinition
        {
            Id = "control_forever", Label = "Всегда",
            Category = BlockCategory.Control, Shape = BlockShape.CBlock,
            Description = "Бесконечный цикл"
        });

        // ── Conditions ──
        list.Add(new BlockDefinition
        {
            Id = "cond_hp_below", Label = "HP <",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Params = new() { new BlockParam { Name = "%", Type = ParamType.Number, DefaultValue = "50" } },
            Description = "Истинно когда HP ниже порога"
        });
        list.Add(new BlockDefinition
        {
            Id = "cond_mana_above", Label = "Мана >",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Params = new() { new BlockParam { Name = "%", Type = ParamType.Number, DefaultValue = "30" } },
            Description = "Истинно когда мана выше порога"
        });
        list.Add(new BlockDefinition
        {
            Id = "cond_enemy_in_range", Label = "Враг в радиусе",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Params = new() { new BlockParam { Name = "Радиус", Type = ParamType.Number, DefaultValue = "20" } },
            Description = "Истинно когда враг в указанном радиусе"
        });
        list.Add(new BlockDefinition
        {
            Id = "cond_is_alive", Label = "Жив",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Description = "Истинно когда герой жив"
        });
        list.Add(new BlockDefinition
        {
            Id = "cond_has_target", Label = "Есть цель",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Description = "Истинно когда выбрана цель"
        });
        list.Add(new BlockDefinition
        {
            Id = "cond_ability_ready", Label = "Способность готова",
            Category = BlockCategory.Conditions, Shape = BlockShape.Condition,
            Params = new() { new BlockParam { Name = "Номер", Type = ParamType.Dropdown, DefaultValue = "1", Options = new[] { "1", "2", "3", "4" } } },
            Description = "Истинно когда способность не на кулдауне"
        });

        // ── Operators ──
        list.Add(new BlockDefinition
        {
            Id = "op_and", Label = "И",
            Category = BlockCategory.Operators, Shape = BlockShape.Condition,
            Params = new()
            {
                new BlockParam { Name = "A", Type = ParamType.Condition },
                new BlockParam { Name = "B", Type = ParamType.Condition }
            },
            Description = "Логическое И"
        });
        list.Add(new BlockDefinition
        {
            Id = "op_or", Label = "ИЛИ",
            Category = BlockCategory.Operators, Shape = BlockShape.Condition,
            Params = new()
            {
                new BlockParam { Name = "A", Type = ParamType.Condition },
                new BlockParam { Name = "B", Type = ParamType.Condition }
            },
            Description = "Логическое ИЛИ"
        });
        list.Add(new BlockDefinition
        {
            Id = "op_not", Label = "НЕ",
            Category = BlockCategory.Operators, Shape = BlockShape.Condition,
            Params = new() { new BlockParam { Name = "A", Type = ParamType.Condition } },
            Description = "Логическое НЕ"
        });

        // ── Variables ──
        list.Add(new BlockDefinition
        {
            Id = "var_set", Label = "Установить",
            Category = BlockCategory.Variables, Shape = BlockShape.Stack,
            Params = new()
            {
                new BlockParam { Name = "Имя", Type = ParamType.String, DefaultValue = "x" },
                new BlockParam { Name = "Значение", Type = ParamType.Number, DefaultValue = "0" }
            },
            Description = "Устанавливает значение переменной"
        });
        list.Add(new BlockDefinition
        {
            Id = "var_change", Label = "Изменить",
            Category = BlockCategory.Variables, Shape = BlockShape.Stack,
            Params = new()
            {
                new BlockParam { Name = "Имя", Type = ParamType.String, DefaultValue = "x" },
                new BlockParam { Name = "На", Type = ParamType.Number, DefaultValue = "1" }
            },
            Description = "Изменяет переменную на указанное значение"
        });

        // Apply category colors
        foreach (var block in list)
            block.Color = CategoryColors[block.Category];

        return list;
    }
}
