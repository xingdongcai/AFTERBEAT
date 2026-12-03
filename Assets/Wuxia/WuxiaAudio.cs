using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Scene-owned, bounded voice pool. Music never controls combat timing.</summary>
    public sealed class WuxiaAudio : MonoBehaviour
    {
        const int VoiceCount = 20;
        sealed class Voice
        {
            public AudioSource source;
            public WuxiaAudioProfile.Cue cue;
            public float endAt;
            public bool uiPool;
        }
        public WuxiaAudioProfile Profile { get; private set; }
        public bool Paused { get; private set; }
        public WuxiaMusicState MusicState { get; private set; }
        public DuelCue LastCue { get; private set; }
        public int PlayedCount { get; private set; }
        public int MusicSourceCount => music.Length;
        public int ActiveVoices
        {
            get { int count = 0; foreach (var v in voices) if (v.source.isPlaying) count++; return count; }
        }
        readonly Dictionary<DuelCue, WuxiaAudioProfile.Cue> bank = new();
        readonly Dictionary<DuelCue, int> lastVariant = new();
        readonly Dictionary<DuelCue, float> lastPlay = new();
        readonly List<Voice> voices = new();
        readonly List<AudioSource> ambience = new();
        readonly AudioSource[] music = new AudioSource[2];
        readonly float[] musicGain = new float[2];
        int currentMusic;
        bool initialized, explicitPause, lowHealth;
        float nextHeartbeat, duckUntil, master = 1, effects = 1, score = 1, environment = 1, ui = 1;

        public void Initialize(WuxiaAudioProfile profile = null)
        {
            if (initialized) return;
            Profile = profile ? profile : Resources.Load<WuxiaAudioProfile>("Wuxia/Audio/WuxiaAudioProfile");
            if (!Profile) { Debug.LogError("Wuxia audio profile is missing.", this); return; }
            initialized = true;
            foreach (var cue in Profile.cues) bank[cue.id] = cue;
            for (int i = 0; i < VoiceCount; i++)
                voices.Add(new Voice { source = Source("SFX " + i), uiPool = i >= VoiceCount - 4 });
            for (int i = 0; i < music.Length; i++)
            {
                music[i] = Source("Music " + i);
                music[i].priority = 64;
            }
            Loop("Water", Profile.waterLoop);
            Loop("Wind", Profile.windLoop);
            Loop("Leaves", Profile.leavesLoop);
        }

        AudioSource Source(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.dopplerLevel = 0;
            source.volume = 0;
            return source;
        }

        void Loop(string label, AudioClip clip)
        {
            if (!clip) return;
            var source = Source(label);
            source.clip = clip; source.loop = true; source.priority = 200;
            source.Play(); ambience.Add(source);
        }

        public bool HasCue(DuelCue id) => bank.TryGetValue(id, out var cue) && cue.clips != null && cue.clips.Length > 0;

        // Null position is centered (UI/results); world cues pan softly relative to the camera.
        public bool Play(DuelCue id, Vector3? position = null)
        {
            if (!initialized || !bank.TryGetValue(id, out var cue) || cue.clips == null || cue.clips.Length == 0) return false;
            if ((Paused || explicitPause || Time.timeScale <= .001f) && !cue.ui) return false;
            float now = Time.unscaledTime;
            if (lastPlay.TryGetValue(id, out float previous) && now - previous < cue.cooldown) return false;
            Voice voice = null;
            foreach (var candidate in voices)
            {
                if (candidate.uiPool != cue.ui) continue;
                if (candidate.source.isPlaying || (Paused && candidate.cue != null && !candidate.cue.ui)) continue;
                voice = candidate; break;
            }
            if (voice == null)
            {
                // Steal only lower/equal priority sounds, so footsteps cannot cut off a parry.
                foreach (var candidate in voices)
                    if (candidate.uiPool == cue.ui && candidate.cue != null && !(Paused && !candidate.cue.ui) && candidate.cue.priority >= cue.priority &&
                        (voice == null || candidate.cue.priority > voice.cue.priority ||
                         (candidate.cue.priority == voice.cue.priority && candidate.endAt < voice.endAt))) voice = candidate;
            }
            if (voice == null) return false;
            int variant = Random.Range(0, cue.clips.Length);
            if (cue.clips.Length > 1 && lastVariant.TryGetValue(id, out int last) && variant == last)
                variant = (variant + Random.Range(1, cue.clips.Length)) % cue.clips.Length;
            var clip = cue.clips[variant];
            if (!clip) return false;
            lastVariant[id] = variant; lastPlay[id] = now;
            var source = voice.source;
            source.Stop(); source.clip = clip; source.priority = cue.priority;
            source.pitch = 1 + Random.Range(-cue.pitchVariation, cue.pitchVariation);
            source.panStereo = 0;
            if (position.HasValue && Camera.main)
                source.panStereo = Mathf.Clamp(Camera.main.transform.InverseTransformPoint(position.Value).x / 10, -.55f, .55f);
            voice.cue = cue; voice.endAt = now + clip.length / source.pitch;
            source.volume = CueVolume(cue); source.Play();
            LastCue = id; PlayedCount++;
            if (id == DuelCue.PerfectParry || id == DuelCue.GuardBreak || id == DuelCue.PlayerDeath || id == DuelCue.BossDeath)
                duckUntil = now + .65f;
            return true;
        }

        float CueVolume(WuxiaAudioProfile.Cue cue) => Profile.masterVolume * master * cue.volume *
            (cue.ui ? Profile.uiVolume * ui : Profile.effectsVolume * effects);

        public void SetMusic(WuxiaMusicState state)
        {
            if (!initialized) return;
            MusicState = state;
            var clip = Profile.Music(state);
            bool loop = state == WuxiaMusicState.Title || state == WuxiaMusicState.Battle;
            if (music[currentMusic].clip == clip && (!clip || music[currentMusic].isPlaying))
            {
                music[currentMusic].loop = loop;
                return;
            }
            currentMusic = 1 - currentMusic;
            var source = music[currentMusic];
            source.Stop(); source.clip = clip; source.volume = musicGain[currentMusic] = 0;
            source.loop = loop;
            if (clip) source.Play();
        }

        /// <summary>For the future title/pause UI. Sliders use 0..1, with independent buses.</summary>
        public void SetVolumes(float masterVolume, float effectsVolume, float musicVolume, float ambienceVolume, float uiVolume)
        {
            master = Mathf.Clamp01(masterVolume); effects = Mathf.Clamp01(effectsVolume);
            score = Mathf.Clamp01(musicVolume); environment = Mathf.Clamp01(ambienceVolume); ui = Mathf.Clamp01(uiVolume);
            // Settings, especially mute, apply immediately even between frames or while paused.
            if (initialized) ApplyVolumes(0, true);
        }

        public void SetPaused(bool paused) { explicitPause = paused; ApplyPause(paused || Time.timeScale <= .001f); }
        void ApplyPause(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            foreach (var voice in voices)
            {
                if (voice.cue == null || voice.cue.ui) continue;
                if (paused) voice.source.Pause(); else voice.source.UnPause();
            }
        }

        public void SetLowHealth(bool value)
        {
            if (value && !lowHealth) nextHeartbeat = Time.unscaledTime + .7f;
            lowHealth = value;
        }

        public void BeginDuel(bool restart)
        {
            if (!initialized) return;
            ResetDuelEffects();
            SetPaused(false); SetMusic(WuxiaMusicState.Battle);
            Play(restart ? DuelCue.Restart : DuelCue.DuelStart);
        }

        /// <summary>Call before returning to the title. Stops combat tails and heartbeat, without a restart cue.</summary>
        public void ResetDuelEffects()
        {
            foreach (var voice in voices)
            {
                voice.source.Stop(); voice.source.volume = 0; voice.cue = null; voice.endAt = 0;
            }
            lastPlay.Clear(); lastVariant.Clear(); lowHealth = false; nextHeartbeat = 0; duckUntil = 0;
            explicitPause = false; ApplyPause(false);
        }

        public void EndDuel(bool won)
        {
            lowHealth = false;
            Play(won ? DuelCue.BossDeath : DuelCue.PlayerDeath);
            Play(won ? DuelCue.Victory : DuelCue.Defeat);
            SetMusic(won ? WuxiaMusicState.Victory : WuxiaMusicState.Defeat);
        }

        void Update()
        {
            if (!initialized) return;
            ApplyPause(explicitPause || Time.timeScale <= .001f);
            float dt = Time.unscaledDeltaTime;
            if (lowHealth && !Paused && Time.unscaledTime >= nextHeartbeat)
            {
                Play(DuelCue.LowHealth); nextHeartbeat = Time.unscaledTime + 1.35f;
            }
            for (int i = 0; i < music.Length; i++)
            {
                float target = i == currentMusic && music[i].clip ? 1 : 0;
                musicGain[i] = Mathf.MoveTowards(musicGain[i], target, dt / Mathf.Max(.05f, Profile.musicFadeSeconds));
                if (target == 0 && musicGain[i] == 0) music[i].Stop();
            }
            ApplyVolumes(dt);
        }

        void ApplyVolumes(float dt, bool immediate = false)
        {
            float duck = Paused ? .25f : Time.unscaledTime < duckUntil ? .48f : 1;
            for (int i = 0; i < music.Length; i++)
            {
                float target = musicGain[i] * Profile.masterVolume * master * Profile.musicVolume * score * duck;
                music[i].volume = immediate ? target : Mathf.MoveTowards(music[i].volume, target, dt * 2);
            }
            foreach (var source in ambience)
            {
                float target = Profile.masterVolume * master * Profile.ambienceVolume * environment * (Paused ? .3f : 1);
                source.volume = immediate ? target : Mathf.MoveTowards(source.volume, target, dt);
            }
            foreach (var voice in voices) voice.source.volume = voice.cue == null ? 0 : CueVolume(voice.cue);
        }

        void OnDisable()
        {
            foreach (var source in GetComponentsInChildren<AudioSource>()) source.Stop();
        }
    }
}
