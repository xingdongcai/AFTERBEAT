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
            ui.Initialize(StartNewLevel, SetPaused, ReturnToTitle, Restart, ReadUiSnapshot,
                PlayUiCue, input.Hint, () => volumes, value => ApplyVolumes(value, true));
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaWalkReview") >= 0)
                StartCoroutine(CaptureWalkingReview());
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCombatReview") >= 0)
                StartCoroutine(CaptureCombatReview());
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCapture") >= 0)
                StartCoroutine(CaptureReleaseScreens());
        }

        WuxiaUiSnapshot ReadUiSnapshot() => new WuxiaUiSnapshot
        {
            health = rules.Health, maxHealth = rules.MaxHealth,
            bossHealth = bossHP, bossMaxHealth = BossMaximumHealth,
            enemyName = legacyLevel ? EncounterNames[encounterIndex] : "寒江客",
            levelObjective = LevelObjective,
            showEnemyHealth = EnemyCanFight && (combatEngaged || !legacyLevel),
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
            if (paused) walkVelocity = Vector3.zero;
            Time.timeScale = paused ? 0 : 1;
            if (cameraRig) cameraRig.SetPaused(paused);
            if (Audio) Audio.SetPaused(paused);
        }

        void ReturnToTitle()
        {
            duelStarted = false;
            combatEngaged = false;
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
            if (reviewOwnsInput) return;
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
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Exploration.png"));
            yield return new WaitForSecondsRealtime(.3f);
            PrepareCaptureBoss();
            BeginEncounter();
            yield return new WaitForSecondsRealtime(.6f);
            var frameTimes = new List<float>();
            float sampleUntil = Time.unscaledTime + 2.4f;
            while (Time.unscaledTime < sampleUntil)
            {
                frameTimes.Add(Time.unscaledDeltaTime);
                yield return null;
            }
            float telegraphDeadline = Time.unscaledTime + 4;
            while (state != BossState.Windup && Time.unscaledTime < telegraphDeadline)
                yield return null;
            yield return new WaitForSecondsRealtime(.06f);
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
                note = "Short standalone visual fixture, not a full-route playthrough or sustained combat benchmark. After the entrance exploration image, this capture selects the final encounter for flat-ground/UI inspection; route progression is verified separately."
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
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCaptureAllUi") >= 0)
                yield return CaptureRemainingUi(folder);
            ReturnToTitle();
            ui.ShowTitle();
            Debug.Log("WUXIA_CAPTURE_COMPLETE " + folder);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCaptureExit") >= 0)
                Application.Quit();
        }

        IEnumerator CaptureUiScreen(string folder, string name, WuxiaUiScreen expected)
        {
            yield return new WaitForSecondsRealtime(.35f);
            if (ui.ScreenState != expected)
                throw new InvalidOperationException($"UI capture {name}: expected {expected}, got {ui.ScreenState}");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSecondsRealtime(.35f);
        }

        // Explicit capture flag only: exercise real menu callbacks and confirmed combat
        // contacts so result-page renders use the same state and audio as normal play.
        IEnumerator CaptureRemainingUi(string folder)
        {
            ui.SendMessage("Back");
            yield return null;
            ui.ShowSettings();
            yield return CaptureUiScreen(folder, "Settings", WuxiaUiScreen.Settings);
            ui.SendMessage("Back");
            yield return null;
            ui.SendMessage("Activate", 3);
            yield return CaptureUiScreen(folder, "ConfirmTitle", WuxiaUiScreen.ConfirmTitle);
            ui.SendMessage("Activate", 1);
            yield return null;
            ui.SendMessage("Activate", 2);
            yield return CaptureUiScreen(folder, "Story", WuxiaUiScreen.Story);
            ui.SendMessage("Back");
            yield return null;
            ui.SendMessage("Activate", 3);
            yield return CaptureUiScreen(folder, "ConfirmQuit", WuxiaUiScreen.ConfirmQuit);
            ui.SendMessage("Back");

            Restart();
            PrepareCaptureBoss();
            PlaceCaptureOpponents();
            state = BossState.Recovery;
            stateTime = bossRecoveryDuration = 100;
            for (int i = 0; i < 12; i++)
            {
                AdvanceCombat(.01f, Vector3.zero, false, false, true, false);
                AdvanceCombat(.86f, Vector3.zero, false, false, false, false);
            }
            if (legacyLevel)
            {
                FreeRhythmCombatController.Teleport(hero.body, legacyLevel.Exit);
                AdvanceCombat(.01f, Vector3.zero, false, false, false, false);
            }
            yield return new WaitForSecondsRealtime(2);
            yield return CaptureUiScreen(folder, "Victory", WuxiaUiScreen.Victory);
            ui.SendMessage("Activate", (object)0);
            yield return null;
            if (rules.Won || rules.Dead || rules.Health != rules.MaxHealth || bossHP != BossMaximumHealth)
                throw new InvalidOperationException("Result-page retry did not restore the duel.");
            PrepareCaptureBoss();
            PlaceCaptureOpponents();
            for (int i = 0; i < 5; i++) ResolveBossContact();
            yield return new WaitForSecondsRealtime(2);
            yield return CaptureUiScreen(folder, "Defeat", WuxiaUiScreen.Defeat);
            ui.SendMessage("Back");
            yield return CaptureUiScreen(folder, "DefeatConfirmTitle", WuxiaUiScreen.ConfirmTitle);
            ui.SendMessage("Activate", 1);
            yield return null;
            if (ui.ScreenState != WuxiaUiScreen.Title || duelStarted)
                throw new InvalidOperationException("Result-page confirmed return did not reach title.");
            File.WriteAllText(Path.Combine(folder, "CompleteUiFlow.txt"),
                "PASS title, gameplay, pause, controls, settings, story, both confirmations, victory and defeat.\n" +
                "PASS twelve real heavy contacts defeat the final enemy, followed by an explicit exit-position fixture; result retry restores health; five boss contacts reach defeat; confirmed return reaches title.\n" +
                "Visual capture selects the final encounter and exit by fixture. This is not evidence of playing through the whole level. No player save data is changed.\n");
        }

        void PlaceCaptureOpponents()
        {
            FreeRhythmCombatController.Teleport(hero.body, legacyLevel ? legacyLevel.BossSpawn - Vector3.forward * 1.55f : new Vector3(0, 0, -3.5f));
            FreeRhythmCombatController.Teleport(enemy.body, hero.Root.position + Vector3.forward * 1.55f);
            hero.Root.rotation = Quaternion.identity;
            enemy.Root.rotation = Quaternion.Euler(0, 180, 0);
            Physics.SyncTransforms();
        }

        void PrepareCaptureBoss()
        {
            if (!legacyLevel) return;
            checkpoint = 2;
            checkpointCleared = 3;
            ResetDuel();
            FreeRhythmCombatController.Teleport(hero.body, legacyLevel.BossSpawn - Vector3.forward * 4.3f);
            hero.Root.rotation = Quaternion.identity;
            enemy.Root.rotation = Quaternion.Euler(0, 180, 0);
            cameraYaw = -10;
            cameraRig.ResetView(new Core.Cell(0, 1));
            cameraRig.SetOrbitAngles(cameraYaw, 13);
            Physics.SyncTransforms();
        }
    }
}
