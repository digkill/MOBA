using Godot;
using System;

namespace AetherSurge.Heroes;

public enum HeroAnimState { Idle, Run, Jump, Landing, Attack, Death, Skill1, Skill2, Skill3, Ultimate, Spawn, Recall, Stun, Taunt }

/// <summary>
/// Drives AnimationPlayer based on hero state, cycling through animation variants.
/// </summary>
public partial class HeroAnimationController : Node
{
    AnimationPlayer? _player;
    HeroDefinition? _def;
    HeroAnimState _currentState = HeroAnimState.Idle;
    int _attackIndex;
    readonly Random _rng = new();

    public HeroAnimState CurrentState => _currentState;

    public void Setup(AnimationPlayer player, HeroDefinition definition)
    {
        _player = player;
        _def = definition;

        if (_player != null)
            _player.AnimationFinished += OnAnimationFinished;

        Play(HeroAnimState.Idle);
    }

    public void Play(HeroAnimState state, bool force = false)
    {
        if (_player == null || _def == null) return;
        if (_currentState == state && !force && _player.IsPlaying()) return;
        if (_currentState == HeroAnimState.Death && state != HeroAnimState.Spawn) return;

        _currentState = state;
        string animName = PickAnimation(state);
        if (string.IsNullOrEmpty(animName)) return;

        if (!_player.HasAnimation(animName))
        {
            GD.PrintErr($"[HeroAnim] Animation not found: {animName}");
            return;
        }

        bool looping = state is HeroAnimState.Idle or HeroAnimState.Run;
        var anim = _player.GetAnimation(animName);
        if (anim != null)
            anim.LoopMode = looping ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;

        _player.Play(animName);
    }

    public bool CanPlay(HeroAnimState state)
    {
        if (_player == null || _def == null)
            return false;

        string animName = PeekAnimation(state);
        return !string.IsNullOrEmpty(animName) && _player.HasAnimation(animName);
    }

    string PickAnimation(HeroAnimState state)
    {
        if (_def == null) return "";

        return state switch
        {
            HeroAnimState.Idle => PickRandom(_def.IdleAnimations),
            HeroAnimState.Run => PickRandom(_def.RunAnimations),
            HeroAnimState.Jump => PickRandom(_def.JumpAnimations),
            HeroAnimState.Landing => PickRandom(_def.LandingAnimations),
            HeroAnimState.Attack => PickSequential(_def.AttackAnimations, ref _attackIndex),
            HeroAnimState.Death => _def.DeathAnimation,
            HeroAnimState.Skill1 => PickRandom(_def.Skill1Animations),
            HeroAnimState.Skill2 => PickRandom(_def.Skill2Animations),
            HeroAnimState.Skill3 => PickRandom(_def.Skill3Animations),
            HeroAnimState.Ultimate => PickRandom(_def.UltimateAnimations),
            HeroAnimState.Spawn => _def.SpawnAnimation,
            HeroAnimState.Recall => _def.RecallAnimation,
            HeroAnimState.Stun => _def.StunAnimation,
            HeroAnimState.Taunt => _def.TauntAnimation,
            _ => ""
        };
    }

    string PeekAnimation(HeroAnimState state)
    {
        if (_def == null) return "";

        return state switch
        {
            HeroAnimState.Idle => _def.IdleAnimations.Length > 0 ? _def.IdleAnimations[0] : "",
            HeroAnimState.Run => _def.RunAnimations.Length > 0 ? _def.RunAnimations[0] : "",
            HeroAnimState.Jump => _def.JumpAnimations.Length > 0 ? _def.JumpAnimations[0] : "",
            HeroAnimState.Landing => _def.LandingAnimations.Length > 0 ? _def.LandingAnimations[0] : "",
            HeroAnimState.Attack => _def.AttackAnimations.Length > 0 ? _def.AttackAnimations[0] : "",
            HeroAnimState.Death => _def.DeathAnimation,
            HeroAnimState.Skill1 => _def.Skill1Animations.Length > 0 ? _def.Skill1Animations[0] : "",
            HeroAnimState.Skill2 => _def.Skill2Animations.Length > 0 ? _def.Skill2Animations[0] : "",
            HeroAnimState.Skill3 => _def.Skill3Animations.Length > 0 ? _def.Skill3Animations[0] : "",
            HeroAnimState.Ultimate => _def.UltimateAnimations.Length > 0 ? _def.UltimateAnimations[0] : "",
            HeroAnimState.Spawn => _def.SpawnAnimation,
            HeroAnimState.Recall => _def.RecallAnimation,
            HeroAnimState.Stun => _def.StunAnimation,
            HeroAnimState.Taunt => _def.TauntAnimation,
            _ => ""
        };
    }

    string PickRandom(string[] anims)
    {
        if (anims.Length == 0) return "";
        return anims[_rng.Next(anims.Length)];
    }

    string PickSequential(string[] anims, ref int index)
    {
        if (anims.Length == 0) return "";
        string anim = anims[index % anims.Length];
        index++;
        return anim;
    }

    void OnAnimationFinished(StringName animName)
    {
        if (_currentState is HeroAnimState.Attack or HeroAnimState.Skill1
            or HeroAnimState.Skill2 or HeroAnimState.Skill3
            or HeroAnimState.Ultimate or HeroAnimState.Taunt
            or HeroAnimState.Jump or HeroAnimState.Landing
            or HeroAnimState.Spawn)
        {
            Play(HeroAnimState.Idle, true);
        }
    }

    public bool IsOneShot() => _currentState is HeroAnimState.Attack or HeroAnimState.Skill1
        or HeroAnimState.Skill2 or HeroAnimState.Skill3 or HeroAnimState.Ultimate
        or HeroAnimState.Jump or HeroAnimState.Landing;
}
