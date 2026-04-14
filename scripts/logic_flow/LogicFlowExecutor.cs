using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AetherSurge.LogicFlow;

/// <summary>
/// Interprets and executes block programs assembled in the workspace.
/// Walks block chains from event blocks, evaluating conditions and executing actions.
/// </summary>
public partial class LogicFlowExecutor : Node
{
    BlockWorkspace? _workspace;
    bool _running;
    bool _stopRequested;
    readonly Dictionary<string, float> _variables = new();

    [Signal] public delegate void LogMessageEventHandler(string message);
    [Signal] public delegate void ExecutionStartedEventHandler();
    [Signal] public delegate void ExecutionFinishedEventHandler();
    [Signal] public delegate void BlockExecutingEventHandler(int blockId);

    public void Execute(BlockWorkspace workspace)
    {
        _workspace = workspace;
        _running = true;
        _stopRequested = false;
        _variables.Clear();

        EmitSignal(SignalName.ExecutionStarted);

        var eventBlocks = workspace.GetEventBlocks();
        if (eventBlocks.Count == 0)
        {
            Log("[color=yellow]⚠ Нет блоков событий (зелёные шляпные блоки). Добавьте блок \"Когда ▶ нажат\"[/color]");
            EmitSignal(SignalName.ExecutionFinished);
            return;
        }

        // Execute each event block chain
        foreach (var eventBlock in eventBlocks)
        {
            if (eventBlock.BlockId == "event_start")
            {
                _ = ExecuteChainAsync(eventBlock);
            }
            else if (eventBlock.BlockId == "event_timer")
            {
                float interval = eventBlock.GetParamFloat("Секунды", 5f);
                _ = ExecuteTimerLoop(eventBlock, interval);
            }
            else if (eventBlock.BlockId == "event_enemy_near")
            {
                _ = ExecuteConditionalLoop(eventBlock, () =>
                {
                    Log("[color=cyan]👁 Проверка: враг рядом[/color]");
                    return true; // Simulated
                });
            }
            else if (eventBlock.BlockId == "event_low_hp")
            {
                float threshold = eventBlock.GetParamFloat("%", 30f);
                _ = ExecuteConditionalLoop(eventBlock, () =>
                {
                    Log($"[color=cyan]❤ Проверка: HP < {threshold}%[/color]");
                    return false; // Simulated
                });
            }
        }
    }

    public void Stop()
    {
        _stopRequested = true;
        _running = false;
    }

    async Task ExecuteChainAsync(LogicBlock startBlock)
    {
        var chain = _workspace!.GetBlockChain(startBlock);

        Log($"[color=green]⚡ Запуск цепочки из {chain.Count} блоков[/color]");

        // Skip the hat block itself, execute from next
        for (int i = 1; i < chain.Count; i++)
        {
            if (_stopRequested) break;

            var block = chain[i];
            EmitSignal(SignalName.BlockExecuting, block.UniqueId);

            await ExecuteBlock(block);

            // Small delay between blocks for visual feedback
            await WaitSeconds(0.15);
        }

        if (!_stopRequested)
        {
            EmitSignal(SignalName.BlockExecuting, -1);
            EmitSignal(SignalName.ExecutionFinished);
        }
    }

    async Task ExecuteTimerLoop(LogicBlock eventBlock, float interval)
    {
        Log($"[color=green]⏱ Таймер: каждые {interval}с[/color]");

        while (_running && !_stopRequested)
        {
            await WaitSeconds(interval);
            if (_stopRequested) break;

            var chain = _workspace!.GetBlockChain(eventBlock);
            for (int i = 1; i < chain.Count; i++)
            {
                if (_stopRequested) break;
                EmitSignal(SignalName.BlockExecuting, chain[i].UniqueId);
                await ExecuteBlock(chain[i]);
                await WaitSeconds(0.1);
            }
        }
    }

    async Task ExecuteConditionalLoop(LogicBlock eventBlock, System.Func<bool> condition)
    {
        while (_running && !_stopRequested)
        {
            await WaitSeconds(1.0);
            if (_stopRequested) break;

            if (condition())
            {
                var chain = _workspace!.GetBlockChain(eventBlock);
                for (int i = 1; i < chain.Count; i++)
                {
                    if (_stopRequested) break;
                    EmitSignal(SignalName.BlockExecuting, chain[i].UniqueId);
                    await ExecuteBlock(chain[i]);
                    await WaitSeconds(0.1);
                }
            }
        }
    }

    async Task ExecuteBlock(LogicBlock block)
    {
        string id = block.BlockId;

        switch (id)
        {
            // ── Actions ──
            case "action_move_forward":
                float steps = block.GetParamFloat("Шагов", 5f);
                Log($"[color=#2196F3]→ Двигаться вперёд на {steps} шагов[/color]");
                await WaitSeconds(0.5);
                break;

            case "action_move_to_enemy":
                Log("[color=#2196F3]⚔ Идти к ближайшему врагу[/color]");
                await WaitSeconds(0.5);
                break;

            case "action_attack":
                Log("[color=#F44336]⚔ Атаковать ближайшего врага![/color]");
                await WaitSeconds(0.3);
                break;

            case "action_cast":
                string abilityNum = block.GetParamValue("Номер");
                Log($"[color=#9C27B0]✦ Применить способность {abilityNum}[/color]");
                await WaitSeconds(0.5);
                break;

            case "action_wait":
                float waitTime = block.GetParamFloat("Секунд", 1f);
                Log($"[color=gray]⏳ Ждать {waitTime}с...[/color]");
                await WaitSeconds(waitTime);
                break;

            case "action_stop":
                Log("[color=#FF9800]⏹ Остановиться[/color]");
                break;

            case "action_heal":
                Log("[color=#4CAF50]💚 Лечиться[/color]");
                await WaitSeconds(0.3);
                break;

            case "action_retreat":
                Log("[color=#2196F3]🏠 Отступить на базу[/color]");
                await WaitSeconds(0.5);
                break;

            case "action_patrol":
                string lane = block.GetParamValue("Линия");
                Log($"[color=#2196F3]🔄 Патрулировать линию {lane}[/color]");
                await WaitSeconds(0.5);
                break;

            case "action_say":
                string text = block.GetParamValue("Текст");
                Log($"[color=white]💬 \"{text}\"[/color]");
                await WaitSeconds(0.3);
                break;

            // ── Control ──
            case "control_if":
                bool condition = EvaluateCondition(block.ConditionBlock);
                Log($"[color=#FF9800]❓ Если → {(condition ? "ИСТИНА" : "ЛОЖЬ")}[/color]");
                if (condition)
                    await ExecuteInnerBlocks(block);
                break;

            case "control_if_else":
                bool cond2 = EvaluateCondition(block.ConditionBlock);
                Log($"[color=#FF9800]❓ Если/Иначе → {(cond2 ? "ИСТИНА" : "ЛОЖЬ")}[/color]");
                if (cond2)
                    await ExecuteInnerBlocks(block);
                else
                    Log("[color=#FF9800]  → Ветка ИНАЧЕ[/color]");
                break;

            case "control_repeat":
                int times = block.GetParamInt("Раз", 10);
                Log($"[color=#FF9800]🔁 Повторить {times} раз[/color]");
                for (int i = 0; i < times && !_stopRequested; i++)
                {
                    Log($"[color=#FF9800]  Итерация {i + 1}/{times}[/color]");
                    await ExecuteInnerBlocks(block);
                }
                break;

            case "control_while":
                Log("[color=#FF9800]🔁 Цикл ПОКА[/color]");
                int maxIter = 100;
                int iter = 0;
                while (EvaluateCondition(block.ConditionBlock) && !_stopRequested && iter < maxIter)
                {
                    iter++;
                    Log($"[color=#FF9800]  Итерация {iter}[/color]");
                    await ExecuteInnerBlocks(block);
                    await WaitSeconds(0.1);
                }
                if (iter >= maxIter)
                    Log("[color=yellow]⚠ Достигнут лимит итераций (100)[/color]");
                break;

            case "control_forever":
                Log("[color=#FF9800]♾ Бесконечный цикл[/color]");
                int foreverIter = 0;
                while (!_stopRequested && foreverIter < 200)
                {
                    foreverIter++;
                    await ExecuteInnerBlocks(block);
                    await WaitSeconds(0.2);
                }
                break;

            // ── Variables ──
            case "var_set":
                string varName = block.GetParamValue("Имя");
                float varValue = block.GetParamFloat("Значение");
                _variables[varName] = varValue;
                Log($"[color=#E91E63]📝 {varName} = {varValue}[/color]");
                break;

            case "var_change":
                string chgName = block.GetParamValue("Имя");
                float chgBy = block.GetParamFloat("На", 1f);
                _variables.TryGetValue(chgName, out float current);
                _variables[chgName] = current + chgBy;
                Log($"[color=#E91E63]📝 {chgName} += {chgBy} → {_variables[chgName]}[/color]");
                break;

            default:
                Log($"[color=gray]  Блок: {block.Definition.Label}[/color]");
                break;
        }
    }

    async Task ExecuteInnerBlocks(LogicBlock cblock)
    {
        foreach (var inner in cblock.InnerBlocks)
        {
            if (_stopRequested) break;
            EmitSignal(SignalName.BlockExecuting, inner.UniqueId);
            await ExecuteBlock(inner);
            await WaitSeconds(0.1);
        }
    }

    bool EvaluateCondition(LogicBlock? condBlock)
    {
        if (condBlock == null) return true; // default true if no condition set

        return condBlock.BlockId switch
        {
            "cond_hp_below" => SimulateHpCheck(condBlock.GetParamFloat("%", 50f)),
            "cond_mana_above" => SimulateManaCheck(condBlock.GetParamFloat("%", 30f)),
            "cond_enemy_in_range" => SimulateEnemyCheck(condBlock.GetParamFloat("Радиус", 20f)),
            "cond_is_alive" => true,
            "cond_has_target" => GD.Randf() > 0.3f,
            "cond_ability_ready" => GD.Randf() > 0.2f,
            "op_and" => EvaluateCondition(condBlock.ConditionBlock) && GD.Randf() > 0.4f,
            "op_or" => EvaluateCondition(condBlock.ConditionBlock) || GD.Randf() > 0.6f,
            "op_not" => !EvaluateCondition(condBlock.ConditionBlock),
            _ => true
        };
    }

    // Simulated condition checks — in real game these would query the actual hero state
    bool SimulateHpCheck(float threshold)
    {
        float hp = GD.Randf() * 100f;
        Log($"[color=#00BCD4]  HP = {hp:F0}% (порог: {threshold}%)[/color]");
        return hp < threshold;
    }

    bool SimulateManaCheck(float threshold)
    {
        float mana = GD.Randf() * 100f;
        Log($"[color=#00BCD4]  Мана = {mana:F0}% (порог: {threshold}%)[/color]");
        return mana > threshold;
    }

    bool SimulateEnemyCheck(float range)
    {
        bool found = GD.Randf() > 0.4f;
        Log($"[color=#00BCD4]  Враг в радиусе {range}: {(found ? "ДА" : "НЕТ")}[/color]");
        return found;
    }

    void Log(string msg)
    {
        EmitSignal(SignalName.LogMessage, msg);
    }

    async Task WaitSeconds(double seconds)
    {
        if (_stopRequested) return;

        var timer = GetTree().CreateTimer(seconds);
        await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
    }
}
