using Godot;
using System;

namespace AetherSurge.Heroes;

/// <summary>
/// Manages hero sound effects with 3D spatial audio.
/// </summary>
public partial class HeroSoundController : Node
{
    HeroDefinition? _def;
    AudioStreamPlayer3D? _voicePlayer;
    AudioStreamPlayer3D? _sfxPlayer;
    AudioStreamPlayer3D? _footstepPlayer;
    readonly Random _rng = new();

    float _footstepTimer;
    const float FootstepInterval = 0.35f;
    bool _isMoving;

    public void Setup(HeroDefinition definition, Node3D parent)
    {
        _def = definition;

        _voicePlayer = new AudioStreamPlayer3D { Name = "VoicePlayer", MaxDb = 5, UnitSize = 10 };
        _sfxPlayer = new AudioStreamPlayer3D { Name = "SfxPlayer", MaxDb = 3, UnitSize = 15 };
        _footstepPlayer = new AudioStreamPlayer3D { Name = "FootstepPlayer", MaxDb = -5, UnitSize = 5 };

        parent.AddChild(_voicePlayer);
        parent.AddChild(_sfxPlayer);
        parent.AddChild(_footstepPlayer);
    }

    public override void _Process(double delta)
    {
        if (!_isMoving || _def == null) return;

        _footstepTimer -= (float)delta;
        if (_footstepTimer <= 0)
        {
            PlayRandomSound(_footstepPlayer, _def.FootstepSounds);
            _footstepTimer = FootstepInterval;
        }
    }

    public void SetMoving(bool moving)
    {
        _isMoving = moving;
        if (!moving) _footstepTimer = 0;
    }

    public void PlayAttackSound() => PlayRandomSound(_sfxPlayer, _def?.AttackSounds);
    public void PlaySkill1Sound() => PlayRandomSound(_sfxPlayer, _def?.Skill1Sounds);
    public void PlaySkill2Sound() => PlayRandomSound(_sfxPlayer, _def?.Skill2Sounds);
    public void PlaySkill3Sound() => PlayRandomSound(_sfxPlayer, _def?.Skill3Sounds);
    public void PlayUltimateSound() => PlayRandomSound(_sfxPlayer, _def?.UltimateSounds);
    public void PlayDeathSound() => PlayRandomSound(_voicePlayer, _def?.DeathSounds);
    public void PlaySpawnSound() => PlayRandomSound(_voicePlayer, _def?.SpawnSounds);
    public void PlayTauntSound() => PlayRandomSound(_voicePlayer, _def?.TauntSounds);

    void PlayRandomSound(AudioStreamPlayer3D? player, string[]? sounds)
    {
        if (player == null || sounds == null || sounds.Length == 0) return;

        string path = sounds[_rng.Next(sounds.Length)];
        if (string.IsNullOrEmpty(path)) return;

        var stream = GD.Load<AudioStream>(path);
        if (stream == null) return;

        player.Stream = stream;
        player.Play();
    }
}
