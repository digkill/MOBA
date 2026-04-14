using Godot;

namespace AetherSurge.Input;

/// <summary>
/// Autoload that ensures all input actions are registered.
/// Actions defined in project.godot are used as primary; this adds any missing ones at runtime.
/// </summary>
public partial class InputActions : Node
{
    public override void _Ready()
    {
        BindKeyAction("camera_up", Key.Up);
        BindKeyAction("camera_down", Key.Down);
        BindKeyAction("camera_left", Key.Left);
        BindKeyAction("camera_right", Key.Right);
        EnsureAction("ability_1", Key.Q);
        EnsureAction("ability_2", Key.W);
        EnsureAction("ability_3", Key.E);
        EnsureAction("ability_ultimate", Key.R);
        EnsureAction("attack_move", Key.A);
        EnsureAction("stop", Key.S);
        EnsureAction("open_shop", Key.B);
        BindKeyAction("center_hero", Key.F1);
        EnsureAction("scoreboard", Key.Tab);
        EnsureAction("level_up_ability", Key.Ctrl);
    }

    static void BindKeyAction(string actionName, Key key)
    {
        if (!InputMap.HasAction(actionName))
            InputMap.AddAction(actionName);

        foreach (var existingEvent in InputMap.ActionGetEvents(actionName))
        {
            if (existingEvent is InputEventKey)
                InputMap.ActionEraseEvent(actionName, existingEvent);
        }

        var ev = new InputEventKey { PhysicalKeycode = key };
        InputMap.ActionAddEvent(actionName, ev);
    }

    static void EnsureAction(string actionName, Key key)
    {
        if (InputMap.HasAction(actionName)) return;

        InputMap.AddAction(actionName);
        var ev = new InputEventKey { PhysicalKeycode = key };
        InputMap.ActionAddEvent(actionName, ev);
    }
}
