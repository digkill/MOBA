using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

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
        string animName = ResolveAnimationName(state);
        if (string.IsNullOrEmpty(animName)) return;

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

        return !string.IsNullOrEmpty(ResolveAnimationName(state));
    }

    string ResolveAnimationName(HeroAnimState state)
    {
        if (_player == null || _def == null)
            return "";

        string[] existing = GetAnimationCandidates(state)
            .Where(name => !string.IsNullOrWhiteSpace(name) && _player.HasAnimation(name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (existing.Length == 0)
            return "";

        return state switch
        {
            HeroAnimState.Attack => PickSequential(existing, ref _attackIndex),
            HeroAnimState.Death => existing[0],
            HeroAnimState.Spawn => existing[0],
            HeroAnimState.Recall => existing[0],
            HeroAnimState.Stun => existing[0],
            HeroAnimState.Taunt => existing[0],
            _ => PickRandom(existing)
        };
    }

    IEnumerable<string> GetAnimationCandidates(HeroAnimState state)
    {
        if (_def == null) return Array.Empty<string>();

        return state switch
        {
            HeroAnimState.Idle => _def.IdleAnimations,
            HeroAnimState.Run => _def.RunAnimations,
            HeroAnimState.Jump => _def.JumpAnimations,
            HeroAnimState.Landing => _def.LandingAnimations,
            HeroAnimState.Attack => _def.AttackAnimations,
            HeroAnimState.Death => string.IsNullOrWhiteSpace(_def.DeathAnimation) ? Array.Empty<string>() : new[] { _def.DeathAnimation },
            HeroAnimState.Skill1 => _def.Skill1Animations,
            HeroAnimState.Skill2 => _def.Skill2Animations,
            HeroAnimState.Skill3 => _def.Skill3Animations,
            HeroAnimState.Ultimate => _def.UltimateAnimations,
            HeroAnimState.Spawn => string.IsNullOrWhiteSpace(_def.SpawnAnimation) ? Array.Empty<string>() : new[] { _def.SpawnAnimation },
            HeroAnimState.Recall => string.IsNullOrWhiteSpace(_def.RecallAnimation) ? Array.Empty<string>() : new[] { _def.RecallAnimation },
            HeroAnimState.Stun => string.IsNullOrWhiteSpace(_def.StunAnimation) ? Array.Empty<string>() : new[] { _def.StunAnimation },
            HeroAnimState.Taunt => string.IsNullOrWhiteSpace(_def.TauntAnimation) ? Array.Empty<string>() : new[] { _def.TauntAnimation },
            _ => Array.Empty<string>()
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
