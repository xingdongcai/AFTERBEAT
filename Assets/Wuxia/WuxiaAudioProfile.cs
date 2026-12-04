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
    public enum WuxiaMusicState { Title, Battle, Victory, Defeat, Exploration }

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

        [Header("Music — title/exploration can share a track; battle is a separate variation")]
        public AudioClip titleMusic;
        public AudioClip explorationMusic;
        public AudioClip battleMusic;
        [Tooltip("For exports aligned at sample zero with identical length/rate. Both tracks keep running in sync.")]
        public bool synchronizeExplorationAndBattle;
        public AudioClip victoryMusic;
        public AudioClip defeatMusic;
        [Min(.05f)] public float musicFadeSeconds = 1.2f;
        [Min(.05f)] public float combatFadeInSeconds = 1.5f;
        [Min(.05f)] public float combatFadeOutSeconds = 3f;
        [Min(0)] public float combatExitHoldSeconds = 4f;
        [Header("Mix")]
        [Range(0, 1)] public float masterVolume = .8f;
        [Range(0, 1)] public float effectsVolume = .8f;
        [Range(0, 1)] public float musicVolume = .4f;
        [Range(0, 1)] public float ambienceVolume = .12f;
        [Range(0, 1)] public float uiVolume = .55f;
        [Header("Seamless ambience")]
        public AudioClip waterLoop;
        public AudioClip windLoop;
        public AudioClip leavesLoop;
        [Range(0, 1)] public float waterVolume = .32f;
        [Range(0, 1)] public float windVolume = .45f;
        [Range(0, 1)] public float leavesVolume = .2f;
        [Range(0, 1)] public float combatAmbienceMultiplier = .55f;
        [Range(0, 1)] public float menuAmbienceMultiplier = .2f;
        [Header("Sound bank — variants are picked without immediate repetition")]
        public Cue[] cues = Array.Empty<Cue>();

        public AudioClip Music(WuxiaMusicState state) => state switch
        {
            WuxiaMusicState.Title => titleMusic,
            WuxiaMusicState.Exploration => explorationMusic ? explorationMusic : titleMusic,
            WuxiaMusicState.Battle => battleMusic ? battleMusic : explorationMusic ? explorationMusic : titleMusic,
            WuxiaMusicState.Victory => victoryMusic,
            _ => defeatMusic
        };
    }
}
