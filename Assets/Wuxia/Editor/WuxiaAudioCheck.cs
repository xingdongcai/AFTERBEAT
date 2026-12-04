using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    [InitializeOnLoad]
    public static class WuxiaAudioCheck
    {
        const string Active = "Wuxia.AudioCheck";
        const string Report = "Docs/WuxiaAudio/UnityValidation.txt";
        static readonly List<string> passed = new();
        static IEnumerator routine;
        static double deadline;
        static GameObject fixture;
        static WuxiaAudioProfile copy;
        static float originalTimeScale;
        static WuxiaAudioCheck() { EditorApplication.update += Tick; }

        static void Require(bool condition, string label)
        {
            if (!condition) throw new Exception(label);
            passed.Add("PASS " + label); Debug.Log("AUDIO PASS " + label);
        }

        [MenuItem("AFTERBEAT/Audio/Validate Audio Bank")]
        public static void ValidateBank()
        {
            var profile = Resources.Load<WuxiaAudioProfile>("Wuxia/Audio/WuxiaAudioProfile");
            Require(profile, "audio profile loads");
            var ids = Enum.GetValues(typeof(DuelCue)).Cast<DuelCue>().ToArray();
            Require(profile.cues.Length == ids.Length && profile.cues.Select(c => c.id).Distinct().Count() == ids.Length,
                "every cue has exactly one bank entry");
            foreach (var id in ids)
            {
                var cue = profile.cues.Single(c => c.id == id);
                Require(cue.clips != null && cue.clips.Length > 0 && cue.clips.All(c => c), id + " has no missing variants");
                foreach (var clip in cue.clips) ValidateClip(clip, 1);
            }
            foreach (var clip in new[] { profile.waterLoop, profile.windLoop, profile.leavesLoop }) ValidateClip(clip, 2);
            Require(profile.titleMusic && profile.explorationMusic, "user title and exploration music are assigned");
            Require(profile.titleMusic.channels == 2 && profile.titleMusic.frequency == 48000 && profile.titleMusic.length > 10,
                "user music imports as a full stereo 48 kHz track");
            Require(profile.synchronizeExplorationAndBattle && profile.battleMusic &&
                profile.explorationMusic.samples == profile.battleMusic.samples &&
                profile.explorationMusic.frequency == profile.battleMusic.frequency,
                "user exploration and battle exports retain identical sample count and rate");
            Require(profile.cues.Where(c => c.id.ToString().StartsWith("Ui") || c.id.ToString().StartsWith("Pause")).All(c => c.ui),
                "UI cues bypass gameplay pause");
        }

        static void ValidateClip(AudioClip clip, int channels)
        {
            if (!clip || clip.channels != channels || clip.frequency != 48000 || clip.samples < 1000)
                throw new Exception("Invalid clip format: " + (clip ? clip.name : "missing clip"));
            clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) throw new Exception("Unreadable PCM: " + clip.name);
            float peak = 0;
            foreach (float v in data)
            {
                if (float.IsNaN(v) || float.IsInfinity(v)) throw new Exception("Non-finite sample: " + clip.name);
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            if (peak < .01f || peak >= .999f) throw new Exception("Silent or clipped audio: " + clip.name);
        }

        [MenuItem("AFTERBEAT/Audio/Validate Audio in Play Mode")]
        public static void RunInEditor()
        {
            SessionState.SetBool("Wuxia.AudioCheckInteractive", true); Run();
        }

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before audio checks.");
            passed.Clear(); routine = null;
            EditorSceneManager.OpenScene(DuelBuild.Scene);
            SessionState.SetBool(Active, true);
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying || Time.frameCount < 8) return;
            try
            {
                if (routine == null)
                {
                    originalTimeScale = Time.timeScale; Time.timeScale = 1;
                    deadline = EditorApplication.timeSinceStartup + 20;
                    passed.Clear(); routine = CheckRuntime();
                }
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Audio runtime validation timed out.");
                if (!routine.MoveNext()) Finish(true, "Audio bank and runtime checks passed.");
            }
            catch (Exception e) { Debug.LogException(e); Finish(false, e.ToString()); }
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        static void RequireAligned(AudioSource[] pair, string label)
        {
            AudioSettings.GetDSPBufferSize(out int bufferFrames, out _);
            int difference = Mathf.Abs(pair[0].timeSamples - pair[1].timeSamples);
            difference = Mathf.Min(difference, pair[0].clip.samples - difference);
            Require(pair.All(s => s.isPlaying) && difference <= bufferFrames, label);
        }

        static IEnumerator CheckRuntime()
        {
            ValidateBank();
            var game = Object.FindAnyObjectByType<WuxiaBossDuel>();
            Require(game && game.Audio && game.Audio.Profile, "duel initializes audio integration");
            game.enabled = false; game.Audio.ResetDuelEffects(); game.Audio.SetVolumes(0, 0, 0, 0, 0);
            copy = Object.Instantiate(game.Audio.Profile);
            fixture = new GameObject("Audio validation fixture");
            var audio = fixture.AddComponent<WuxiaAudio>(); audio.Initialize(copy);
            audio.SetMusic(WuxiaMusicState.Title);
            var wait = Wait(.5f); while (wait.MoveNext()) yield return null;
            Require(fixture.GetComponentsInChildren<AudioSource>().Any(s => s.clip == copy.titleMusic && s.isPlaying && s.volume > 0),
                "actual user music streams and plays in the runtime");
            Require(audio.MusicSourceCount == 4 && Enum.GetValues(typeof(DuelCue)).Cast<DuelCue>().All(audio.HasCue),
                "runtime loads all cues and independent music sources");
            var pair = fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("Music Aligned"))
                .OrderBy(s => s.name == "Music Aligned Calm" ? 0 : 1).ToArray();
            copy.combatFadeOutSeconds = .25f; copy.combatFadeInSeconds = .3f;
            audio.SetMusic(WuxiaMusicState.Exploration);
            wait = Wait(.5f); while (wait.MoveNext()) yield return null;
            RequireAligned(pair, "actual user pair starts together on the DSP clock");
            Require(pair[0].volume > 0 && pair[1].volume == 0, "exploration plays calm mix while battle partner runs muted");
            var ambience = new[] { "Water", "Wind", "Leaves" }.Select(name =>
                fixture.GetComponentsInChildren<AudioSource>().Single(s => s.name == name)).ToArray();
            audio.SetVolumes(1, 1, 1, 1, 1);
            var explorationAmbience = ambience.Select(s => s.volume).ToArray();
            Require(ambience.All(s => s.isPlaying && s.volume > 0 && s.volume < pair[0].volume * .2f) &&
                ambience[1].volume > ambience[0].volume && ambience[0].volume > ambience[2].volume,
                "water wind and leaves have independent quiet background gains");
            float musicBeforeAmbienceMute = pair[0].volume;
            audio.SetVolumes(1, 1, 1, 0, 1);
            Require(ambience.All(s => s.volume == 0 && s.isPlaying) && pair[0].volume == musicBeforeAmbienceMute,
                "ambience slider mutes all loops immediately without changing music or loop transport");
            audio.SetVolumes(1, 1, 1, 1, 1);
            Require(ambience.Select((s, i) => Mathf.Abs(s.volume - explorationAmbience[i]) < .00001f).All(v => v),
                "ambience unmute restores bounded per-layer gains without a spike");
            int mutedPlayhead = pair[1].timeSamples;
            wait = Wait(.12f); while (wait.MoveNext()) yield return null;
            Require(pair[1].timeSamples > mutedPlayhead, "muted battle partner keeps advancing");
            int beforeEngage = pair[1].timeSamples;
            audio.SetCombatEngaged(true);
            Require(pair[1].timeSamples >= beforeEngage, "engagement never restarts aligned battle music");
            Require(ambience.Select((s, i) => Mathf.Abs(s.volume - explorationAmbience[i]) < .00001f).All(v => v),
                "combat ambience attenuation begins without an instantaneous gain jump");
            wait = Wait(.12f); while (wait.MoveNext()) yield return null;
            Require(pair.All(s => s.volume > 0), "aligned transition crossfades both full mixes");
            Require(ambience.Select((s, i) => s.volume < explorationAmbience[i] &&
                s.volume > explorationAmbience[i] * copy.combatAmbienceMultiplier).All(v => v),
                "combat ambience fades progressively between exploration and combat levels");
            RequireAligned(pair, "aligned tracks retain phase during combat fade");
            wait = Wait(.3f); while (wait.MoveNext()) yield return null;
            Require(pair[0].volume == 0 && pair[1].volume > 0, "completed transition leaves calm partner running silently");
            Require(ambience.Select((s, i) => s.volume < explorationAmbience[i] * .7f).All(v => v),
                "combat ambience settles below exploration to leave room for sword cues");
            audio.SetPaused(true);
            wait = Wait(.2f); while (wait.MoveNext()) yield return null;
            RequireAligned(pair, "pause keeps aligned musical transport synchronized");
            Require(ambience.Select((s, i) => s.volume < explorationAmbience[i] * .45f).All(v => v),
                "pause further reduces environment without stopping its loops");
            audio.SetPaused(false);
            copy.musicFadeSeconds = .15f; audio.SetMusic(WuxiaMusicState.Title);
            wait = Wait(.3f); while (wait.MoveNext()) yield return null;
            Require(!audio.AlignedMusicRunning && pair.All(s => !s.isPlaying), "return to title fades and releases both aligned tracks");
            Require(ambience.Select((s, i) => s.volume < explorationAmbience[i] * .3f).All(v => v),
                "title ambience remains faint while title music retains its own level");
            Require(audio.Play(DuelCue.BladeClash), "clash plays");
            Require(!audio.Play(DuelCue.BladeClash), "duplicate contact cooldown suppresses double playback");
            var first = fixture.GetComponentsInChildren<AudioSource>().First(s => s.name.StartsWith("SFX") && s.clip).clip;
            wait = Wait(.12f); while (wait.MoveNext()) yield return null;
            Require(audio.Play(DuelCue.BladeClash), "clash plays after cooldown");
            var clips = fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("SFX") && s.isPlaying).Select(s => s.clip).ToArray();
            Require(clips.Any(c => c != first), "successive clash uses another asset variant");
            foreach (var cue in copy.cues) cue.cooldown = 0;
            for (int i = 0; i < 48; i++) audio.Play(DuelCue.StepStone);
            Require(audio.ActiveVoices <= 20 && audio.Play(DuelCue.PerfectParry), "voice pool stays bounded and prioritizes parry");
            var uiClips = new HashSet<AudioClip>(copy.cues.Where(c => c.ui).SelectMany(c => c.clips));
            var confirmCue = copy.cues.Single(c => c.id == DuelCue.UiConfirm);
            confirmCue.cooldown = .2f;
            audio.SetPaused(true);
            Require(!audio.Play(DuelCue.Hurt) && audio.Play(DuelCue.UiConfirm), "pause suppresses combat while UI remains audible");
            var confirmSource = fixture.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying && uiClips.Contains(s.clip));
            var confirmClip = confirmSource.clip;
            audio.SetPaused(false); audio.SetLowHealth(true); audio.ResetDuelEffects();
            Require(fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("SFX") && !uiClips.Contains(s.clip))
                .All(s => !s.isPlaying && s.volume == 0), "reset clears combat playback and gains");
            Require(confirmSource.isPlaying && confirmSource.clip == confirmClip && confirmSource.volume > 0,
                "return-to-title reset preserves the triggering UI confirmation");
            Require(!audio.Play(DuelCue.UiConfirm), "transition preserves UI cooldown against duplicate clicks");
            wait = Wait(.05f); while (wait.MoveNext()) yield return null;
            Require(confirmSource.isPlaying && confirmSource.clip == confirmClip,
                "confirmation continues after reset across frames");
            wait = Wait(.9f); while (wait.MoveNext()) yield return null;
            Require(audio.ActiveVoices == 0 && !audio.Paused, "return-to-title reset clears heartbeat and combat tails");
            confirmCue.cooldown = 0;
            Require(audio.Play(DuelCue.UiConfirm), "restart confirmation begins before restart callback");
            confirmSource = fixture.GetComponentsInChildren<AudioSource>().Single(s => s.isPlaying && uiClips.Contains(s.clip));
            audio.BeginDuel(true);
            Require(confirmSource.isPlaying && uiClips.Contains(confirmSource.clip), "restart preserves UI confirmation alongside its combat cue");
            Require(audio.LastCue == DuelCue.Restart && audio.MusicState == WuxiaMusicState.Exploration && !audio.CombatActive,
                "restart begins with exploration music before engagement");
            audio.EndDuel(true);
            Require(audio.LastCue == DuelCue.Victory && audio.MusicState == WuxiaMusicState.Victory, "victory changes cue and music state");
            audio.BeginDuel(false);
            Require(confirmSource.isPlaying && uiClips.Contains(confirmSource.clip), "new duel preserves UI confirmation alongside its combat cue");
            audio.EndDuel(false);
            Require(audio.LastCue == DuelCue.Defeat && audio.MusicState == WuxiaMusicState.Defeat, "defeat changes cue and music state");
            copy.synchronizeExplorationAndBattle = false; // Exercise the unaligned/fallback path too.
            copy.titleMusic = copy.cues.Single(c => c.id == DuelCue.Victory).clips[0];
            copy.explorationMusic = copy.titleMusic;
            copy.battleMusic = copy.cues.Single(c => c.id == DuelCue.Defeat).clips[0];
            copy.musicFadeSeconds = .1f;
            copy.combatFadeInSeconds = .3f; copy.combatFadeOutSeconds = .5f; copy.combatExitHoldSeconds = .3f;
            audio.SetMusic(WuxiaMusicState.Title);
            wait = Wait(.15f); while (wait.MoveNext()) yield return null;
            Require(audio.Play(DuelCue.UiConfirm), "UI voice participates in live mute check");
            var liveSources = fixture.GetComponentsInChildren<AudioSource>();
            Require(liveSources.Any(s => s.name.StartsWith("Music") && s.isPlaying && s.volume > 0) &&
                liveSources.Any(s => s.name.StartsWith("SFX") && s.isPlaying && s.volume > 0) &&
                liveSources.Any(s => s.name == "Water" && s.isPlaying && s.volume > 0),
                "mute fixture contains audible music, effects and ambience");
            audio.SetVolumes(0, 1, 1, 1, 1);
            Require(liveSources.All(s => s.volume == 0), "master mute applies immediately to active and idle sources");
            wait = Wait(.4f); while (wait.MoveNext()) yield return null;
            Require(fixture.GetComponentsInChildren<AudioSource>().All(s => s.volume < .001f), "master mute reaches effects, UI, music and ambience");
            audio.SetVolumes(1, 1, 1, 1, 1);
            Require(liveSources.Any(s => s.name.StartsWith("Music") && s.isPlaying && s.volume > 0), "unmute restores music without restarting it");
            audio.SetMusic(WuxiaMusicState.Title);
            wait = Wait(.15f); while (wait.MoveNext()) yield return null;
            audio.ResetDuelEffects(); audio.SetPaused(true);
            wait = Wait(.2f); while (wait.MoveNext()) yield return null;
            var music = fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("Music")).ToArray();
            float normalGain = copy.masterVolume * copy.musicVolume;
            Require(music.Any(s => s.clip == copy.titleMusic && s.isPlaying && Mathf.Abs(s.volume - normalGain) < .01f),
                "paused title retains configured music level");
            audio.SetPaused(false);
            audio.SetMusic(WuxiaMusicState.Battle);
            wait = Wait(.1f); while (wait.MoveNext()) yield return null;
            Require(music.Count(s => s.isPlaying && s.volume > 0) == 2, "battle transition overlaps audible outgoing and incoming tracks");
            wait = Wait(.3f); while (wait.MoveNext()) yield return null;
            Require(music.Count(s => s.isPlaying) == 1 && music.Any(s => s.isPlaying && s.clip == copy.battleMusic), "music crossfade stops outgoing track");
            audio.SetPaused(true);
            wait = Wait(.25f); while (wait.MoveNext()) yield return null;
            Require(music.Any(s => s.clip == copy.battleMusic && Mathf.Abs(s.volume - normalGain * .25f) < .01f),
                "battle pause ducks music to one quarter");
            audio.SetPaused(false); audio.Play(DuelCue.PerfectParry);
            wait = Wait(.15f); while (wait.MoveNext()) yield return null;
            Require(music.Any(s => s.clip == copy.battleMusic && Mathf.Abs(s.volume - normalGain * .48f) < .01f),
                "parry retains its transient music duck");
            audio.ResetDuelEffects(); audio.SetMusic(WuxiaMusicState.Exploration);
            wait = Wait(.6f); while (wait.MoveNext()) yield return null;
            var explorationSource = music.Single(s => s.isPlaying);
            int playhead = explorationSource.timeSamples;
            copy.battleMusic = null; audio.SetCombatEngaged(true);
            Require(!audio.HasBattleMusic && audio.MusicState == WuxiaMusicState.Battle && explorationSource.isPlaying &&
                explorationSource.timeSamples >= playhead, "missing battle variation retains exploration playback without restarting");
            audio.SetCombatEngaged(false);
            wait = Wait(.1f); while (wait.MoveNext()) yield return null;
            Require(audio.MusicState == WuxiaMusicState.Battle, "short disengagement cannot switch music immediately");
            audio.SetCombatEngaged(true);
            wait = Wait(.35f); while (wait.MoveNext()) yield return null;
            Require(audio.MusicState == WuxiaMusicState.Battle && audio.CombatActive, "reengagement cancels pending exploration return");
            audio.SetCombatEngaged(false);
            wait = Wait(.35f); while (wait.MoveNext()) yield return null;
            Require(audio.MusicState == WuxiaMusicState.Exploration && !audio.CombatActive, "sustained disengagement returns to exploration");
            copy.battleMusic = copy.cues.Single(c => c.id == DuelCue.Defeat).clips[0];
            audio.SetCombatEngaged(true);
            wait = Wait(.4f); while (wait.MoveNext()) yield return null;
            audio.SetCombatEngaged(false); audio.EndDuel(true);
            wait = Wait(.4f); while (wait.MoveNext()) yield return null;
            Require(audio.MusicState == WuxiaMusicState.Victory, "result cancels pending disengagement transition");
            copy.victoryMusic = null; audio.SetMusic(WuxiaMusicState.Victory);
            wait = Wait(.2f); while (wait.MoveNext()) yield return null;
            Require(music.All(s => !s.isPlaying), "empty future music slot fades to silence safely");
            copy.synchronizeExplorationAndBattle = true;
            audio.SetMusic(WuxiaMusicState.Exploration);
            wait = Wait(copy.explorationMusic.length + .35f); while (wait.MoveNext()) yield return null;
            RequireAligned(pair, "aligned transport remains synchronized across a complete loop");
            audio.SetCombatEngaged(true);
            wait = Wait(.1f); while (wait.MoveNext()) yield return null;
            audio.SetMusic(WuxiaMusicState.Exploration);
            RequireAligned(pair, "reversing an aligned fade retains both playheads");
            audio.SetVolumes(0, 1, 1, 1, 1);
            Require(pair.All(s => s.volume == 0), "master mute immediately reaches both aligned streams");
            audio.SetVolumes(1, 1, 1, 1, 1);
            Time.timeScale = 0;
            wait = Wait(.1f); while (wait.MoveNext()) yield return null;
            Require(audio.Paused && audio.Play(DuelCue.PauseClose) && !audio.Play(DuelCue.SlashLight), "timeScale pause keeps menu sound functional");
            Time.timeScale = 1;
            fixture.SetActive(false);
            Require(fixture.GetComponentsInChildren<AudioSource>(true).All(s => !s.isPlaying), "scene teardown stops every audio source");
        }

        static void Finish(bool success, string message)
        {
            SessionState.SetBool(Active, false); routine = null;
            Time.timeScale = originalTimeScale;
            if (fixture) Object.Destroy(fixture);
            if (copy) Object.Destroy(copy);
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, string.Join("\n", passed) + "\n" + message + "\n");
            if (SessionState.GetBool("Wuxia.AudioCheckInteractive", false))
            {
                SessionState.SetBool("Wuxia.AudioCheckInteractive", false); EditorApplication.ExitPlaymode();
            }
            else EditorApplication.Exit(success ? 0 : 1);
        }
    }
}
