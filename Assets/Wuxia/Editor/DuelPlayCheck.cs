using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    [InitializeOnLoad]
    public static class DuelPlayCheck
    {
        const string Active = "Wuxia.PlayCheck";
        static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly List<string> Passed = new();
        static bool done;
        [Serializable] sealed class ClockReplay
        {
            public float bpm, startingPhase;
            public float[] contactPhases, damageAndTimings;
        }
        [Serializable] sealed class ClockReplayReport
        {
            public string note;
            public string[] columns;
            public ClockReplay[] samples;
        }
        static DuelPlayCheck() { EditorApplication.update += Check; }

        [MenuItem("AFTERBEAT/Validate Duel in Play Mode")]
        public static void RunInEditor()
        {
            SessionState.SetBool("Wuxia.CheckInteractive", true);
            Run();
        }

        public static void Run()
        {
            done = false;
            Passed.Clear();
            EditorSceneManager.OpenScene(DuelBuild.Scene);
            SessionState.SetBool(Active, true);
            EditorApplication.EnterPlaymode();
        }

        static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
            Passed.Add(label);
            Debug.Log("DUEL PASS " + label);
        }

        static void Finish(bool success, string message)
        {
            SessionState.SetBool(Active, false);
            Directory.CreateDirectory("Docs/WuxiaBossDuel");
            File.WriteAllText("Docs/WuxiaBossDuel/GameplayValidation.txt",
                (success ? "PASS " : "FAIL ") + Passed.Count + " checks\n" + string.Join("\n", Passed) + "\n" + message + "\n");
            if (SessionState.GetBool("Wuxia.CheckInteractive", false))
            {
                SessionState.SetBool("Wuxia.CheckInteractive", false);
                EditorApplication.ExitPlaymode();
            }
            else EditorApplication.Exit(success ? 0 : 1);
        }

        static void Check()
        {
            if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying || done || Time.frameCount < 8) return;
            done = true;
            try
            {
                var game = Object.FindAnyObjectByType<WuxiaBossDuel>();
                if (!game) throw new InvalidOperationException("Duel controller missing.");
                var type = typeof(WuxiaBossDuel);
                T Get<T>(string name) => (T)type.GetField(name, Private).GetValue(game);
                void Set(string name, object value) => type.GetField(name, Private).SetValue(game, value);
                void Call(string name, params object[] args) => type.GetMethod(name, Private).Invoke(game, args);
                void State(string value)
                {
                    var field = type.GetField("state", Private);
                    field.SetValue(game, Enum.Parse(field.FieldType, value));
                }
                var hero = game.transform.Find("少年");
                var enemy = game.transform.Find("寒江客");
                Require(hero && enemy && Camera.main, "actors and follow camera exist");
                Require(Object.FindObjectsByType<FreeRhythmCombatController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0 &&
                    type.GetField("rules", Private).FieldType == typeof(WuxiaCombatRules),
                    "duel scene has independent combat rules and no legacy rhythm controller");
                Require(game.Audio && game.Audio.Profile && game.Audio.MusicSourceCount == 4,
                    "independent music slots and audio profile exist (empty music clips allowed)");
                Require(game.BossMaximumHealth == 36, "boss starts with 36 health");
                foreach (string role in new[] { "Hero", "Boss", "Sword", "Maple", "Lantern", "Flag", "Rocks", "RocksWide", "RocksTall", "Steps" })
                    Require(Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role), "independent Rodin prefab loads: " + role);
                Require(game.GetComponentsInChildren<Renderer>().All(r => r.sharedMaterials.All(m => m && m.shader && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader")),
                    "all court and fighter materials use supported shaders");
                Require(game.GetComponentsInChildren<Light>().Count(l => l.type == LightType.Point && l.intensity > 0) >= 6,
                    "six palace lanterns have actual point lights");
                var waterCheck = type.Assembly.GetType("MidnightMusicRoom.DuelArt").GetMethod("IsWaterAt", BindingFlags.Static | BindingFlags.NonPublic);
                Require(!(bool)waterCheck.Invoke(null, new object[] { new Vector3(6.5f, 0, 0) }) && (bool)waterCheck.Invoke(null, new object[] { new Vector3(0, 0, -3.5f) }),
                    "irregular shallow-water edge distinguishes dry slab from water");

                void Position(Transform fighter, Vector3 position)
                {
                    var body = fighter.GetComponent<CharacterController>();
                    body.enabled = false;
                    fighter.position = position;
                    body.enabled = true;
                }
                void CloseRange()
                {
                    Position(enemy, hero.position + Vector3.forward * 1.55f);
                    hero.rotation = Quaternion.identity;
                    enemy.rotation = Quaternion.Euler(0, 180, 0);
                    Physics.SyncTransforms();
                }
                void ResetClose()
                {
                    Call("Restart");
                    CloseRange();
                    State("Recovery");
                    Set("stateTime", 100f);
                    Set("bossRecoveryDuration", 100f);
                }
                void Step(float dt, bool dodge = false, bool light = false, bool heavy = false, bool guard = false)
                    => Call("AdvanceCombat", dt, Vector3.zero, dodge, light, heavy, guard);
                void RunFor(float seconds, int fps, bool guard = false)
                {
                    int whole = Mathf.FloorToInt(seconds * fps);
                    for (int i = 0; i < whole; i++) Step(1f / fps, guard: guard);
                    float remainder = seconds - whole / (float)fps;
                    if (remainder > .000001f) Step(remainder, guard: guard);
                }

                // Update must respect the initial title gate before any combat is started.
                var ui = Get<WuxiaGameUi>("ui");
                bool initialStarted = Get<bool>("duelStarted");
                float beforeTitle = Get<float>("stateTime");
                Vector3 titleHero = hero.position, titleEnemy = enemy.position;
                Call("Update");
                Require(!initialStarted && ui.ScreenState == WuxiaUiScreen.Title && !ui.AcceptsGameplayInput &&
                    beforeTitle == Get<float>("stateTime") && hero.position == titleHero && enemy.position == titleEnemy,
                    "title screen prevents combat advancement");

                // Exercise encounter entry through normal movement/simulation, without forcing the lock.
                Call("Restart");
                Vector3 explorationSpawn = hero.position, waitingBoss = enemy.position;
                RunFor(2f, 60);
                Debug.Log($"NATIVE EXPLORATION hero={hero.position:F6} start={explorationSpawn:F6} enemy={enemy.position:F6} waiting={waitingBoss:F6} combat={Get<bool>("combatEngaged")} music={game.Audio.MusicState} state={Get<object>("state")} HP={game.PlayerHealth}/{game.BossHealth}");
                Require(!Get<bool>("combatEngaged") && game.Audio.MusicState == WuxiaMusicState.Exploration &&
                    hero.position == explorationSpawn && enemy.position == waitingBoss &&
                    game.PlayerHealth == 10 && game.BossHealth == 36 && Get<object>("state").ToString() == "Approach",
                    "new duel remains in exploration with the distant boss waiting harmlessly");
                // Stop when gameplay detects the encounter, rather than assuming a travel speed.
                for (int i = 0; i < 240 && !Get<bool>("combatEngaged"); i++)
                    Call("AdvanceCombat", 1f / 60f, Vector3.forward, false, false, false, false);
                Require(Get<bool>("combatEngaged") && game.Audio.MusicState == WuxiaMusicState.Battle &&
                    Vector3.Distance(hero.position, enemy.position) < 4.8f && enemy.position.z < waitingBoss.z,
                    "walking into encounter range starts battle music and boss pursuit");
                // Equal walk speeds cannot create separation by retreat alone. Arrange the same
                // distant spawn geometry, retaining the encounter, and let ordinary simulation react.
                Position(hero, explorationSpawn);
                Position(enemy, waitingBoss);
                // This is an arranged geometry fixture, not a player retreat. Clear its
                // previous movement momentum while preserving the actual encounter lock.
                Set("walkVelocity", Vector3.zero);
                var arrangedHero = Get<object>("hero");
                arrangedHero.GetType().GetMethod("ResetPose", Private).Invoke(arrangedHero, null);
                Physics.SyncTransforms();
                Vector3 pursuitStart = enemy.position;
                RunFor(.25f, 60);
                Require(Get<bool>("combatEngaged") && game.Audio.MusicState == WuxiaMusicState.Battle &&
                    Vector3.Distance(hero.position, explorationSpawn) < .1f &&
                    Vector3.Distance(hero.position, enemy.position) > 4.8f && enemy.position.z < pursuitStart.z,
                    "returning to distant spawn keeps the encounter and battle music locked");
                Call("Restart");
                RunFor(.25f, 60);
                Debug.Log($"NATIVE EXPLORATION hero={hero.position:F6} start={explorationSpawn:F6} enemy={enemy.position:F6} waiting={waitingBoss:F6} combat={Get<bool>("combatEngaged")} music={game.Audio.MusicState} state={Get<object>("state")} HP={game.PlayerHealth}/{game.BossHealth}");
                Require(!Get<bool>("combatEngaged") && game.Audio.MusicState == WuxiaMusicState.Exploration &&
                    hero.position == explorationSpawn && enemy.position == waitingBoss &&
                    game.PlayerHealth == 10 && game.BossHealth == 36,
                    "restart clears the encounter lock and restores exploration");

                foreach (int fps in new[] { 30, 60, 144 })
                {
                    ResetClose();
                    Step(1f / fps, light: true);
                    Require(Mathf.Abs(Get<float>("attackLength") - .43f) < .00001f, "light attack duration at " + fps + " FPS");
                    RunFor(.6f, fps);
                    Require(game.BossHealth == 35, "one light contact at " + fps + " FPS");
                    RunFor(.5f, fps);
                    Require(game.BossHealth == 35, "attack recovery cannot repeat damage at " + fps + " FPS");
                    ResetClose();
                    Step(1f / fps, heavy: true);
                    Require(Mathf.Abs(Get<float>("attackLength") - .83f) < .00001f, "heavy attack duration at " + fps + " FPS");
                    RunFor(1f, fps);
                    Require(game.BossHealth == 33, "one heavy contact at " + fps + " FPS");
                }

                ResetClose();
                for (int i = 0; i < 3; i++)
                {
                    Step(.01f, light: true);
                    RunFor(.46f, 60);
                }
                Require(Get<int>("comboStep") == 3 && game.BossHealth == 32, "three light attacks produce one stronger finisher");
                RunFor(1.2f, 60);
                Step(.01f, light: true);
                Require(Get<int>("comboStep") == 1, "idle gap resets light combo");

                foreach (int fps in new[] { 30, 60, 144 })
                {
                    foreach (float elapsed in new[] { .008f, .06f, .32f })
                    {
                        ResetClose();
                        Step(.001f, dodge: true);
                        RunFor(elapsed - .001f, fps);
                        CloseRange();
                        Set("moveIndex", 0);
                        Call("ResolveBossContact");
                        bool safe = elapsed > .025f && elapsed < .30f;
                        Require(game.PlayerHealth == (safe ? 10 : 8),
                            "dodge " + elapsed.ToString("F3") + "s contact boundary at " + fps + " FPS");
                    }
                }
                ResetClose();
                Vector3 dodgeStart = hero.position;
                Step(.01f, dodge: true);
                RunFor(.4f, 60);
                Require(Vector3.Distance(dodgeStart, hero.position) > 2f, "dodge moves the physical root");
                Step(.01f, dodge: true);
                Require(Get<float>("dodgeTime") == 0 && Get<float>("dodgeCooldown") > 0, "dodge cannot repeat inside 0.65 second cooldown");
                RunFor(.25f, 60);
                Step(.01f, dodge: true);
                Require(Get<float>("dodgeTime") > 0, "dodge becomes available after cooldown");

                ResetClose();
                Step(.01f, guard: true);
                Call("ResolveBossContact");
                Require(game.PlayerHealth == 10 && Get<string>("feedback") == "弹" && Get<float>("stateTime") > 2f,
                    "fresh guard parries and extends boss recovery");
                ResetClose();
                RunFor(.3f, 60, guard: true);
                Call("ResolveBossContact");
                Require(game.PlayerHealth == 10 && Get<string>("feedback") == "格", "held guard blocks ordinary slash");
                ResetClose();
                RunFor(.3f, 60, guard: true);
                hero.rotation = Quaternion.Euler(0, 180, 0);
                Call("ResolveBossContact");
                Require(game.PlayerHealth == 8, "guard cannot block a hit from behind");
                ResetClose();
                Step(.01f, guard: true);
                Set("moveIndex", 2);
                Call("ResolveBossContact");
                Require(game.PlayerHealth == 6 && Get<string>("feedback") == "破", "charged heavy slash breaks guard for four damage");

                ResetClose();
                State("Approach");
                for (int move = 0; move < 3; move++)
                {
                    CloseRange();
                    Step(.01f);
                    Require(Get<int>("moveIndex") == move && Get<object>("state").ToString() == "Windup", "boss begins move " + (move + 1));
                    // Step safely outside range to inspect the complete tell/recovery sequence.
                    Position(hero, enemy.position + Vector3.right * 4);
                    RunFor(new[] { .65f, .82f, 1.16f }[move] + .02f, 120);
                    Require(Get<object>("state").ToString() == "Recovery" && Get<float>("stateTime") > .8f,
                        "boss move " + (move + 1) + " has a recovery window");
                    RunFor(Get<float>("stateTime") + .002f, 120);
                }
                Require(Get<int>("moveIndex") == 0, "boss cycles all three moves");

                // The reference clock labels when inputs land; it is deliberately not connected
                // to the duel. Only this disposable track's tempo changes, never the game's BGM.
                var clockSamples = new List<ClockReplay>();
                var columns = new List<string>();
                foreach (string attack in new[] { "light", "heavy" })
                    foreach (string metric in new[] { "damage", "contactSeconds", "actionSeconds", "enemyFlinchRemaining" })
                        columns.Add(attack + "." + metric);
                foreach (int move in new[] { 0, 1, 2 })
                    foreach (string metric in new[] { "damage", "windupSeconds", "windupElapsed", "recoverySeconds", "staggerSeconds", "interruptedAttackRemaining", "staggerElapsed", "recoveryElapsed" })
                        columns.Add("boss" + move + "." + metric);
                foreach (var scenario in new[] { new Vector2(60, .02f), new Vector2(60, .5f), new Vector2(137, .3f), new Vector2(240, .75f) })
                {
                    var track = ScriptableObject.CreateInstance<MusicTrack>();
                    try
                    {
                        track.bpm = scenario.x;
                        var clock = new BeatClock();
                        double referenceSeconds = scenario.y * track.Interval(0);
                        clock.Start(track, AudioSettings.dspTime - referenceSeconds);
                        clock.Tick();
                        if (Mathf.Abs(Mathf.DeltaAngle(clock.Phase * 360, scenario.y * 360)) > 36)
                            throw new InvalidOperationException("External reference clock phase was not established.");
                        var origin = typeof(BeatClock).GetField("originDsp", Private);
                        var values = new List<float>();
                        var phases = new List<float>();
                        const float replayStep = 1f / 120f;
                        void TimedStep(bool light = false, bool heavy = false)
                        {
                            referenceSeconds += replayStep;
                            origin.SetValue(clock, AudioSettings.dspTime - referenceSeconds);
                            clock.Tick();
                            Step(replayStep, light: light, heavy: heavy);
                        }
                        float EnemyFlinchRemaining()
                        {
                            var fighter = Get<object>("enemy");
                            var visual = fighter.GetType().GetField("rodin", Private).GetValue(fighter);
                            var visualType = visual.GetType();
                            return (float)visualType.GetField("hurtUntil", Private).GetValue(visual) -
                                (float)visualType.GetField("animationClock", Private).GetValue(visual);
                        }
                        foreach (bool strong in new[] { false, true })
                        {
                            ResetClose();
                            int health = game.BossHealth;
                            float elapsed = 0, contactAt = -1, flinch = 0;
                            for (int frame = 0; frame < 240; frame++)
                            {
                                TimedStep(light: frame == 0 && !strong, heavy: frame == 0 && strong);
                                elapsed += replayStep;
                                if (contactAt < 0 && game.BossHealth < health)
                                { contactAt = elapsed; flinch = EnemyFlinchRemaining(); phases.Add(clock.Phase); }
                                if (frame > 0 && Get<float>("attackTime") <= 0) break;
                            }
                            if (contactAt < 0 || flinch <= 0 || Get<float>("attackTime") > 0)
                                throw new InvalidOperationException("Reference replay attack did not hit, flinch, and recover.");
                            values.AddRange(new[] { health - game.BossHealth, contactAt, elapsed, flinch });
                        }
                        foreach (int move in new[] { 0, 1, 2 })
                        {
                            ResetClose(); State("Approach"); Set("moveIndex", move);
                            TimedStep();
                            if (Get<object>("state").ToString() != "Windup")
                                throw new InvalidOperationException("Reference replay boss failed to begin windup.");
                            float windup = Get<float>("stateTime"), windupElapsed = 0;
                            bool attackRequested = false;
                            for (int frame = 0; frame < 240 && Get<object>("state").ToString() == "Windup"; frame++)
                            {
                                bool attack = !attackRequested && Get<float>("stateTime") < .10f;
                                attackRequested |= attack;
                                TimedStep(heavy: attack);
                                windupElapsed += replayStep;
                            }
                            if (!attackRequested || Get<object>("state").ToString() != "Recovery" || game.PlayerHealth == 10 ||
                                Get<float>("attackTime") != 0 || Get<float>("staggerTime") <= 0)
                                throw new InvalidOperationException("Reference replay boss contact did not interrupt the player's windup.");
                            phases.Add(clock.Phase);
                            float recovery = Get<float>("bossRecoveryDuration");
                            values.AddRange(new[] { 10 - game.PlayerHealth, windup, windupElapsed, recovery,
                                Get<float>("staggerTime"), Get<float>("attackTime") });
                            float recovered = 0, staggerElapsed = -1;
                            for (int frame = 0; frame < 360 && Get<object>("state").ToString() == "Recovery"; frame++)
                            {
                                TimedStep(); recovered += replayStep;
                                if (staggerElapsed < 0 && Get<float>("staggerTime") <= 0) staggerElapsed = recovered;
                            }
                            if (Get<object>("state").ToString() != "Approach" || staggerElapsed < 0)
                                throw new InvalidOperationException("Reference replay boss failed to finish recovery.");
                            values.AddRange(new[] { staggerElapsed, recovered });
                        }
                        var sample = new ClockReplay { bpm = scenario.x, startingPhase = scenario.y,
                            contactPhases = phases.ToArray(), damageAndTimings = values.ToArray() };
                        clockSamples.Add(sample);
                        File.WriteAllText("Docs/WuxiaBossDuel/BeatIndependence.json", JsonUtility.ToJson(new ClockReplayReport
                        {
                            note = "Normal AdvanceCombat replays at 120 Hz. A separate temporary BeatClock labels contact phases; actual music assets and BPM are untouched. Damage, flinch, interruption, windup and recovery are compared to the first run.",
                            columns = columns.ToArray(), samples = clockSamples.ToArray()
                        }, true));
                        bool expectedDamage = values[0] == 1 && values[4] == 3;
                        bool identical = values.Zip(clockSamples[0].damageAndTimings, (a, b) => Mathf.Abs(a - b) < .00001f).All(equal => equal);
                        Require(expectedDamage && identical,
                            "damage, flinch, interruption and move timing are beat-independent at " + scenario.x + " BPM / phase " + scenario.y);
                    }
                    finally { Object.DestroyImmediate(track); }
                }

                ResetClose();
                Step(.05f, heavy: true);
                float pausedAttack = Get<float>("attackTime");
                float pausedBoss = Get<float>("stateTime");
                Vector3 pausedPosition = hero.position;
                ui.ShowPause();
                Call("Update");
                Require(Get<bool>("paused") && Time.timeScale == 0 && pausedAttack == Get<float>("attackTime") &&
                    pausedBoss == Get<float>("stateTime") && hero.position == pausedPosition, "pause freezes actors and combat timers");
                ui.ShowPlaying();
                Call("Update");
                Require(ui.ScreenState == WuxiaUiScreen.Playing && !ui.AcceptsGameplayInput &&
                    Get<float>("attackTime") == pausedAttack, "resume transition frame rejects gameplay input");
                Step(.03f);
                Require(!Get<bool>("paused") && Time.timeScale > 0 && Get<float>("attackTime") < pausedAttack,
                    "resume continues the existing action");

                ResetClose();
                for (int i = 0; i < 12; i++) { Step(.01f, heavy: true); RunFor(.86f, 60); }
                Require(game.Won && game.BossHealth == 0, "twelve heavy hits can win the duel");
                int wonHealth = game.PlayerHealth;
                Step(5f);
                Require(game.PlayerHealth == wonHealth && game.Won, "victory stops further combat damage");
                ResetClose();
                for (int i = 0; i < 5; i++) Call("ResolveBossContact");
                Require(game.Dead && game.PlayerHealth == 0, "five normal boss contacts defeat the player");
                int deadBossHealth = game.BossHealth;
                Step(2f, heavy: true);
                Require(game.BossHealth == deadBossHealth, "dead player cannot attack");
                Call("Restart");
                Require(game.PlayerHealth == 10 && game.BossHealth == 36 && !game.Won && !game.Dead &&
                    Get<float>("dodgeCooldown") == 0 && Get<float>("attackTime") == 0 && Get<int>("comboStep") == 0,
                    "restart restores health, timers, and combo");
                Step(.04f, heavy: true);
                Call("ReturnToTitle");
                ui.ShowTitle();
                Call("Update");
                Require(!Get<bool>("duelStarted") && Get<bool>("paused") && Get<float>("attackTime") == 0 &&
                    Get<float>("dodgeTime") == 0 && !ui.AcceptsGameplayInput, "return to title clears active combat and blocks input");
                // Advance the menu's frame gate to exercise its real Start callback synchronously.
                typeof(WuxiaGameUi).GetField("transitionFrame", Private).SetValue(ui, Time.frameCount - 1);
                typeof(WuxiaGameUi).GetMethod("Activate", Private).Invoke(ui, new object[] { 0 });
                Require(Get<bool>("duelStarted") && !Get<bool>("paused") && game.PlayerHealth == 10 &&
                    game.BossHealth == 36 && ui.ScreenState == WuxiaUiScreen.Playing, "title Start callback begins a fresh full-health duel");
                var input = Get<object>("input");
                var inputMap = (InputActionMap)input.GetType().GetField("map", Private).GetValue(input);
                var originalDevices = inputMap.devices;
                var previousKeyboard = Keyboard.current;
                Keyboard regressionKeyboard = null;
                try
                {
                    // Restrict the duel to a disposable device; never inject into the user's keyboard.
                    regressionKeyboard = InputSystem.AddDevice<Keyboard>("WuxiaRestartRegression");
                    inputMap.devices = new InputDevice[] { regressionKeyboard };
                    void Keys(params Key[] keys)
                    {
                        InputSystem.QueueStateEvent(regressionKeyboard, new KeyboardState(keys));
                        InputSystem.Update();
                        regressionKeyboard.MakeCurrent();
                    }
                    void UpdateUi() => typeof(WuxiaGameUi).GetMethod("Update", Private).Invoke(ui, null);
                    void PressRestart()
                    {
                        Keys(); Keys(Key.R);
                        Call("Update");
                        Keys();
                    }
                    void EnterResult(bool won)
                    {
                        Keys(); ResetClose();
                        var combatRules = Get<WuxiaCombatRules>("rules");
                        if (won) { Set("bossHP", 0); combatRules.MarkWon(); }
                        else combatRules.Hurt(combatRules.MaxHealth);
                        Call("FinishDuel", won);
                        UpdateUi();
                    }

                    ResetClose();
                    Step(.05f, heavy: true);
                    Set("bossHP", 35);
                    typeof(WuxiaGameUi).GetField("transitionFrame", Private).SetValue(ui, Time.frameCount - 1);
                    PressRestart();
                    Require(ui.ScreenState == WuxiaUiScreen.Playing && game.BossHealth == 36 &&
                        game.PlayerHealth == 10 && Get<float>("attackTime") == 0 && hero.position == new Vector3(0, 0, -3.5f),
                        "R input restarts during active gameplay");

                    ResetClose();
                    Step(.05f, heavy: true);
                    float resumeAttack = Get<float>("attackTime");
                    float resumeBoss = Get<float>("stateTime");
                    ui.ShowPause();
                    Keys(Key.Escape, Key.R);
                    UpdateUi();
                    Call("Update");
                    Keys();
                    Require(ui.ScreenState == WuxiaUiScreen.Playing && !ui.AcceptsGameplayInput &&
                        !Get<bool>("paused") && Get<float>("attackTime") == resumeAttack && Get<float>("stateTime") == resumeBoss,
                        "R input cannot bypass the resume transition frame");

                    foreach (bool won in new[] { true, false })
                    {
                        EnterResult(won);
                        var resultScreen = won ? WuxiaUiScreen.Victory : WuxiaUiScreen.Defeat;
                        if (ui.ScreenState != resultScreen) throw new InvalidOperationException("Result screen was not reached: " + resultScreen);
                        PressRestart();
                        Require(ui.ScreenState == WuxiaUiScreen.Playing && !game.Won && !game.Dead &&
                            game.PlayerHealth == 10 && game.BossHealth == 36,
                            "R input restarts from " + resultScreen);

                        EnterResult(won);
                        Keys(Key.Escape); UpdateUi(); Keys();
                        int resultHealth = game.PlayerHealth, resultBossHealth = game.BossHealth;
                        PressRestart();
                        Require(ui.ScreenState == WuxiaUiScreen.ConfirmTitle && game.Won == won && game.Dead == !won &&
                            game.PlayerHealth == resultHealth && game.BossHealth == resultBossHealth && Time.timeScale == 1,
                            "R input preserves return-title confirmation opened from " + resultScreen);
                    }
                }
                finally
                {
                    inputMap.devices = originalDevices;
                    if (regressionKeyboard != null && regressionKeyboard.added) InputSystem.RemoveDevice(regressionKeyboard);
                    if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
                }
                var hint = input.GetType().GetMethod("Hint", Private, null, new[] { typeof(string) }, null);
                string heavyKeys = (string)hint.Invoke(input, new object[] { "heavy" });
                string guardKeys = (string)hint.Invoke(input, new object[] { "guard" });
                Require(heavyKeys.Contains("右键") && guardKeys.Contains("Shift"), "HUD binding hints include actual alternate controls");
                Require(((string)hint.Invoke(input, new object[] { "Run" })).Contains("Ctrl"),
                    "run hint resolves the actual Ctrl binding without replacing guard");
                foreach (string role in new[] { "Hero", "Boss" })
                {
                    var native = Resources.Load<RodinNativeAnimationSet>("Wuxia/Rodin/" + role + "/NativeSet");
                    Require(native && native.model && native.clips.Length == 12 && native.clips.All(c => c && !c.isHumanMotion),
                        role + " loads its same-model Generic animation set including native walk and run");
                    var actor = role == "Hero" ? hero : enemy;
                    var animator = actor.GetComponentInChildren<Animator>();
                    Require(animator && animator.avatar && animator.avatar.isValid && !animator.avatar.isHuman,
                        role + " live renderer uses the original Generic rig instead of Humanoid locomotion");
                    Require(native.nativeInPlace && !animator.applyRootMotion, role + " keeps Rodin in-place hip curves and uses controller displacement");
                    foreach (var pair in new[] { (index: 0, preset: "human_000093"), (index: 1, preset: "human_000089"), (index: 11, preset: native.runPreset) })
                    {
                        var original = AssetDatabase.LoadAllAssetsAtPath("Assets/Wuxia/Editor/AnimationSources/Native/" + role + "Native.fbx")
                            .OfType<AnimationClip>().Single(c => c.GetType() == typeof(AnimationClip) && c.name == "Armature|" + pair.preset);
                        Require(Mathf.Abs(original.length - native.clips[pair.index].length) < .0001f,
                            role + " keeps complete native clip duration " + pair.preset);
                    }
                }
                ResetClose();
                Vector3 walkStart = hero.position;
                Call("AdvanceCombat", .8f, Vector3.back, false, false, false, false);
                float walked = Vector3.Dot(hero.position - walkStart, Vector3.back);
                Require(walked > .5f && walked < 2.2f, "native walk advances the real controller in the requested direction");
                Vector3 releasePosition = hero.position;
                RunFor(.35f, 120);
                Vector3 stoppedPosition = hero.position;
                RunFor(.25f, 120);
                Require(Vector3.Distance(releasePosition, stoppedPosition) <= .3f && Vector3.Distance(stoppedPosition, hero.position) < .001f,
                    "released movement blends to native idle and stops without continued drift");
                ResetClose(); Set("runRequested", true);
                Vector3 runStart = hero.position;
                Call("AdvanceCombat", .8f, Vector3.back, false, false, false, false);
                float ran = Vector3.Dot(hero.position - runStart, Vector3.back);
                Require(ran > walked * 1.5f && ran < 4.2f, "native running advances faster than walking through the real controller");
                Set("runRequested", false);
                Step(.01f, light: true);
                Require(Get<float>("attackTime") > 0, "light attack interrupts native locomotion immediately");
                ResetClose(); Call("AdvanceCombat", .2f, Vector3.back, false, false, false, false); Step(.01f, dodge: true);
                Require(Get<float>("dodgeTime") > 0, "dodge interrupts native locomotion immediately");
                ResetClose(); Call("AdvanceCombat", .2f, Vector3.back, false, false, false, false); Step(.01f, guard: true);
                Require(Get<bool>("guard"), "guard interrupts native locomotion immediately");
                Finish(true, "Combat was replayed through the normal substepped simulation at 30, 60 and 144 FPS.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(false, exception.ToString());
            }
        }
    }
}
