using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
                Require(game.Audio && game.Audio.Profile && game.Audio.MusicSourceCount == 2,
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
                var hint = input.GetType().GetMethod("Hint", Private, null, new[] { typeof(string) }, null);
                string heavyKeys = (string)hint.Invoke(input, new object[] { "heavy" });
                string guardKeys = (string)hint.Invoke(input, new object[] { "guard" });
                Require(heavyKeys.Contains("右键") && guardKeys.Contains("Shift"), "HUD binding hints include actual alternate controls");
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
