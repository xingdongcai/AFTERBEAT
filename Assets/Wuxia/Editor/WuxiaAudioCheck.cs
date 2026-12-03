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

        static IEnumerator CheckRuntime()
        {
            ValidateBank();
            var game = Object.FindAnyObjectByType<WuxiaBossDuel>();
            Require(game && game.Audio && game.Audio.Profile, "duel initializes audio integration");
            game.enabled = false; game.Audio.ResetDuelEffects(); game.Audio.SetVolumes(0, 0, 0, 0, 0);
            copy = Object.Instantiate(game.Audio.Profile);
            fixture = new GameObject("Audio validation fixture");
            var audio = fixture.AddComponent<WuxiaAudio>(); audio.Initialize(copy);
            Require(audio.MusicSourceCount == 2 && Enum.GetValues(typeof(DuelCue)).Cast<DuelCue>().All(audio.HasCue),
                "runtime loads all cues and independent music sources");
            Require(audio.Play(DuelCue.BladeClash), "clash plays");
            Require(!audio.Play(DuelCue.BladeClash), "duplicate contact cooldown suppresses double playback");
            var first = fixture.GetComponentsInChildren<AudioSource>().First(s => s.name.StartsWith("SFX") && s.clip).clip;
            var wait = Wait(.12f); while (wait.MoveNext()) yield return null;
            Require(audio.Play(DuelCue.BladeClash), "clash plays after cooldown");
            var clips = fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("SFX") && s.isPlaying).Select(s => s.clip).ToArray();
            Require(clips.Any(c => c != first), "successive clash uses another asset variant");
            foreach (var cue in copy.cues) cue.cooldown = 0;
            for (int i = 0; i < 48; i++) audio.Play(DuelCue.StepStone);
            Require(audio.ActiveVoices <= 20 && audio.Play(DuelCue.PerfectParry), "voice pool stays bounded and prioritizes parry");
            audio.SetPaused(true);
            Require(!audio.Play(DuelCue.Hurt) && audio.Play(DuelCue.UiConfirm), "pause suppresses combat while UI remains audible");
            audio.SetPaused(false); audio.SetLowHealth(true); audio.ResetDuelEffects();
            Require(fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("SFX")).All(s => !s.isPlaying && s.volume == 0),
                "reset clears stopped voice gains as well as playback");
            wait = Wait(.9f); while (wait.MoveNext()) yield return null;
            Require(audio.ActiveVoices == 0 && !audio.Paused, "return-to-title reset clears heartbeat and combat tails");
            audio.BeginDuel(true);
            Require(audio.LastCue == DuelCue.Restart && audio.MusicState == WuxiaMusicState.Battle, "restart restores battle audio state");
            audio.EndDuel(true);
            Require(audio.LastCue == DuelCue.Victory && audio.MusicState == WuxiaMusicState.Victory, "victory changes cue and music state");
            audio.BeginDuel(false); audio.EndDuel(false);
            Require(audio.LastCue == DuelCue.Defeat && audio.MusicState == WuxiaMusicState.Defeat, "defeat changes cue and music state");
            copy.titleMusic = copy.cues.Single(c => c.id == DuelCue.Victory).clips[0];
            copy.battleMusic = copy.cues.Single(c => c.id == DuelCue.Defeat).clips[0];
            copy.musicFadeSeconds = .1f;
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
            audio.SetMusic(WuxiaMusicState.Battle);
            wait = Wait(.2f); while (wait.MoveNext()) yield return null;
            var music = fixture.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("Music")).ToArray();
            Require(music.Count(s => s.isPlaying) == 1 && music.Any(s => s.isPlaying && s.clip == copy.battleMusic), "music crossfade stops outgoing track");
            copy.victoryMusic = null; audio.SetMusic(WuxiaMusicState.Victory);
            wait = Wait(.2f); while (wait.MoveNext()) yield return null;
            Require(music.All(s => !s.isPlaying), "empty future music slot fades to silence safely");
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
