using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    public enum DuelCue
    {
        SlashLight, SlashHeavy, EnemySlash, EnemyThrust, EnemyHeavy,
        HitLight, HitHeavy, GuardRaise, BladeClash, PerfectParry, GuardBreak,
        Dodge, DodgeLand, StepWater, StepStone, Hurt, LowHealth, PlayerDeath, BossDeath,
        AttackWarning, DangerWarning, DuelStart, Restart, Victory, Defeat,
        UiHover, UiConfirm, UiCancel, PauseOpen, PauseClose
    }
    public enum WuxiaMusicState { Title, Battle, Victory, Defeat }

    [CreateAssetMenu(menuName = "AFTERBEAT/Wuxia Audio Profile")]
    public sealed class WuxiaAudioProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Cue
        {
            public DuelCue id;
            public AudioClip[] clips;
            [Range(0, 1)] public float volume = .7f;
            [Range(0, .2f)] public float pitchVariation = .04f;
            [Range(0, 1)] public float cooldown = .06f;
            [Range(0, 255)] public int priority = 100;
            public bool ui;
        }

        [Header("Music slots — drop the future Suno track here; empty is valid")]
        public AudioClip titleMusic;
        public AudioClip battleMusic;
        public AudioClip victoryMusic;
        public AudioClip defeatMusic;
        [Min(.05f)] public float musicFadeSeconds = 1.2f;
        [Header("Mix")]
        [Range(0, 1)] public float masterVolume = .8f;
        [Range(0, 1)] public float effectsVolume = .8f;
        [Range(0, 1)] public float musicVolume = .4f;
        [Range(0, 1)] public float ambienceVolume = .22f;
        [Range(0, 1)] public float uiVolume = .55f;
        [Header("Seamless ambience")]
        public AudioClip waterLoop;
        public AudioClip windLoop;
        public AudioClip leavesLoop;
        [Header("Sound bank — variants are picked without immediate repetition")]
        public Cue[] cues = Array.Empty<Cue>();

        public AudioClip Music(WuxiaMusicState state) => state switch
        {
            WuxiaMusicState.Title => titleMusic,
            WuxiaMusicState.Battle => battleMusic,
            WuxiaMusicState.Victory => victoryMusic,
            _ => defeatMusic
        };
    }
}
