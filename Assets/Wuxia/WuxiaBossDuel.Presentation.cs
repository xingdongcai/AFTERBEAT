using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel
    {
        WuxiaGameUi ui;
        WuxiaUiVolumes volumes;
        bool duelStarted, paused;
        const string VolumeKey = "Zhaoye.Audio.";

        void InitializeFlow()
        {
            volumes = WuxiaUiVolumes.Default;
            volumes.master = PlayerPrefs.GetFloat(VolumeKey + "Master", 1);
            volumes.effects = PlayerPrefs.GetFloat(VolumeKey + "Effects", 1);
            volumes.music = PlayerPrefs.GetFloat(VolumeKey + "Music", 1);
            volumes.ambience = PlayerPrefs.GetFloat(VolumeKey + "Ambience", 1);
            volumes.ui = PlayerPrefs.GetFloat(VolumeKey + "Ui", 1);
            ApplyVolumes(volumes, false);
            Audio.SetMusic(WuxiaMusicState.Title);
            ui = gameObject.AddComponent<WuxiaGameUi>();
            ui.Initialize(Restart, SetPaused, ReturnToTitle, Restart, ReadUiSnapshot,
                PlayUiCue, input.Hint, () => volumes, value => ApplyVolumes(value, true));
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCapture") >= 0)
                StartCoroutine(CaptureReleaseScreens());
        }

        WuxiaUiSnapshot ReadUiSnapshot() => new WuxiaUiSnapshot
        {
            health = rules.Health, maxHealth = rules.MaxHealth,
            bossHealth = bossHP, bossMaxHealth = MaxBossHP,
            won = rules.Won, dead = rules.Dead,
            bossTelegraph = state == BossState.Windup && !rules.Won && !rules.Dead,
            bossUnblockable = moveIndex == 2,
            bossMoveName = Names[moveIndex], transientFeedback = feedback,
            feedbackRemaining = feedbackTime
        };

        void SetPaused(bool value)
        {
            // Results block input, while death animation and its audio finish normally.
            bool result = duelStarted && (rules.Won || rules.Dead);
            paused = value && !result;
            Time.timeScale = paused ? 0 : 1;
            if (cameraRig) cameraRig.SetPaused(paused);
            if (Audio) Audio.SetPaused(paused);
        }

        void ReturnToTitle()
        {
            duelStarted = false;
            attackTime = dodgeTime = bufferedAttackTime = 0;
            guard = false;
            effects.ResetEffects();
            Audio.ResetDuelEffects();
            Audio.SetMusic(WuxiaMusicState.Title);
            SetPaused(true);
        }

        void PlayUiCue(string cue)
        {
            var id = cue == "navigate" ? DuelCue.UiHover : cue == "back" ? DuelCue.UiCancel :
                cue == "pause" ? DuelCue.PauseOpen : cue == "resume" ? DuelCue.PauseClose : DuelCue.UiConfirm;
            Audio.Play(id);
        }

        void ApplyVolumes(WuxiaUiVolumes value, bool persist)
        {
            volumes = value;
            Audio.SetVolumes(value.master, value.effects, value.music, value.ambience, value.ui);
            if (!persist) return;
            PlayerPrefs.SetFloat(VolumeKey + "Master", value.master);
            PlayerPrefs.SetFloat(VolumeKey + "Effects", value.effects);
            PlayerPrefs.SetFloat(VolumeKey + "Music", value.music);
            PlayerPrefs.SetFloat(VolumeKey + "Ambience", value.ambience);
            PlayerPrefs.SetFloat(VolumeKey + "Ui", value.ui);
            PlayerPrefs.Save();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && duelStarted && !rules.Won && !rules.Dead && ui)
                ui.ShowPause();
        }

        [Serializable]
        sealed class CaptureReport
        {
            public int width, height, samples;
            public float averageFps, p95FrameMilliseconds;
            public string graphicsDevice, unity, note;
            public Vector3 heroRoot, bossRoot, telegraphOrigin;
            public bool telegraphActive, telegraphRendererEnabled;
            public float telegraphPlaneY, bossStateRemaining, frameDelta;
            public int telegraphRenderQueue;
        }

        IEnumerator CaptureReleaseScreens()
        {
            string folder = Path.Combine(Application.persistentDataPath, "ReleaseScreens");
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Title.png"));
            yield return new WaitForSecondsRealtime(.5f);
            Restart();
            yield return new WaitForSecondsRealtime(.6f);
            var frameTimes = new List<float>();
            float sampleUntil = Time.unscaledTime + 2.4f;
            while (Time.unscaledTime < sampleUntil)
            {
                frameTimes.Add(Time.unscaledDeltaTime);
                yield return null;
            }
            float total = 0;
            foreach (float sample in frameTimes) total += sample;
            frameTimes.Sort();
            var report = new CaptureReport
            {
                width = Screen.width, height = Screen.height,
                samples = frameTimes.Count,
                averageFps = frameTimes.Count / Mathf.Max(.001f, total),
                p95FrameMilliseconds = frameTimes.Count > 0 ? frameTimes[Mathf.Min(frameTimes.Count - 1, Mathf.FloorToInt(frameTimes.Count * .95f))] * 1000 : 0,
                graphicsDevice = SystemInfo.graphicsDeviceName,
                heroRoot = hero.Root.position, bossRoot = enemy.Root.position,
                telegraphOrigin = effects.TelegraphOrigin, telegraphActive = effects.TelegraphActive,
                bossStateRemaining = stateTime, frameDelta = Time.deltaTime,
                telegraphRendererEnabled = transform.Find("AttackTelegraph") && transform.Find("AttackTelegraph").GetComponent<Renderer>().enabled,
                telegraphRenderQueue = transform.Find("AttackTelegraph") ? transform.Find("AttackTelegraph").GetComponent<Renderer>().sharedMaterial.renderQueue : -1,
                telegraphPlaneY = transform.Find("AttackTelegraph") ? transform.Find("AttackTelegraph").position.y : -999,
                unity = Application.unityVersion,
                note = "Short standalone approach-scene sample; not a sustained combat benchmark."
            };
            File.WriteAllText(Path.Combine(folder, "CaptureReport.json"), JsonUtility.ToJson(report, true));
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Gameplay.png"));
            yield return new WaitForSecondsRealtime(.3f);
            ui.ShowPause();
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Pause.png"));
            yield return new WaitForSecondsRealtime(.3f);
            ui.ShowControls();
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Controls.png"));
            yield return new WaitForSecondsRealtime(.4f);
            ReturnToTitle();
            ui.ShowTitle();
            Debug.Log("WUXIA_CAPTURE_COMPLETE " + folder);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCaptureExit") >= 0)
                Application.Quit();
        }
    }
}
