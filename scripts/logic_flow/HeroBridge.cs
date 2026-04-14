using Godot;
using AetherSurge.Core;
using AetherSurge.Heroes;

namespace AetherSurge.LogicFlow;

/// <summary>
/// Bridges the Logic Flow executor with the actual game hero.
/// Translates block commands into real hero actions.
/// </summary>
public partial class HeroBridge : Node
{
    HeroController? _hero;

    public void SetHero(HeroController hero) => _hero = hero;

    public void ExecuteAction(string blockId, LogicBlock block)
    {
        if (_hero == null || !_hero.IsAlive) return;

        switch (blockId)
        {
            case "action_move_forward":
                float steps = block.GetParamFloat("Шагов", 5f);
                var forward = -_hero.Transform.Basis.Z.Normalized();
                _hero.CommandMoveTo(_hero.GlobalPosition + forward * steps);
                break;

            case "action_move_to_enemy":
                var enemy = GameManager.Instance?.GetNearestEnemy(
                    _hero.GlobalPosition, _hero.Team, 50f);
                if (enemy != null)
                    _hero.CommandMoveTo(enemy.GlobalPosition);
                break;

            case "action_attack":
                var target = GameManager.Instance?.GetNearestEnemy(
                    _hero.GlobalPosition, _hero.Team, 30f);
                if (target != null)
                    _hero.CommandAttack(target);
                break;

            case "action_cast":
                int abilityNum = block.GetParamInt("Номер", 1) - 1;
                var ability = _hero.GetAbility(abilityNum);
                if (ability != null && ability.CanCast())
                {
                    var abilTarget = GameManager.Instance?.GetNearestEnemy(
                        _hero.GlobalPosition, _hero.Team, ability.CastRange);
                    Vector3 targetPos = abilTarget?.GlobalPosition ?? _hero.GlobalPosition + -_hero.Transform.Basis.Z * 10f;
                    _hero.CastAbility(abilityNum, targetPos, abilTarget);
                }
                break;

            case "action_stop":
                _hero.CommandStop();
                break;

            case "action_heal":
                var healAbility = _hero.GetAbility(2); // Inner Vitality
                if (healAbility != null && healAbility.CanCast())
                    _hero.CastAbility(2, _hero.GlobalPosition);
                break;

            case "action_retreat":
                var gm = GameManager.Instance;
                Vector3 fountain = _hero.Team == Team.Radiant
                    ? (gm?.RadiantSpawnPosition ?? GameConfig.RadiantFountain)
                    : (gm?.DireSpawnPosition ?? GameConfig.DireFountain);
                _hero.CommandMoveTo(fountain);
                break;

            case "action_patrol":
                string lane = block.GetParamValue("Линия");
                int laneIdx = lane switch { "Top" => 0, "Mid" => 1, "Bot" => 2, _ => 1 };
                var waypoints = _hero.Team == Team.Radiant
                    ? GameConfig.RadiantLaneWaypoints[laneIdx]
                    : GameConfig.DireLaneWaypoints[laneIdx];
                if (waypoints.Length > 0)
                    _hero.CommandMoveTo(waypoints[0]);
                break;
        }
    }

    public bool EvaluateCondition(string blockId, LogicBlock block)
    {
        if (_hero == null) return false;

        return blockId switch
        {
            "cond_hp_below" =>
                (_hero.CurrentHealth / _hero.MaxHealth * 100f) < block.GetParamFloat("%", 50f),
            "cond_mana_above" =>
                (_hero.CurrentMana / Mathf.Max(1, _hero.MaxMana) * 100f) > block.GetParamFloat("%", 30f),
            "cond_enemy_in_range" =>
                GameManager.Instance?.GetNearestEnemy(
                    _hero.GlobalPosition, _hero.Team, block.GetParamFloat("Радиус", 20f)) != null,
            "cond_is_alive" => _hero.IsAlive,
            "cond_has_target" => false,
            "cond_ability_ready" =>
                _hero.GetAbility(block.GetParamInt("Номер", 1) - 1)?.CanCast() ?? false,
            _ => true
        };
    }
}
