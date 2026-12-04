using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>Real collision and continuous traversal checks, separate from combat balance fixtures.</summary>
    [InitializeOnLoad]
    public static class WuxiaLegacyLevelCheck
    {
        const string Pending = "Wuxia.LegacyLevelCheck";
        const string FullRunFlag = "Wuxia.LegacyLevelCheck.FullCombat";
        const string Output = "Docs/WuxiaBossDuel/LegacyLevel";
        const float Dt = 1f / 120f;
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly List<string> passed = new();
        static readonly List<RoutePoint> route = new();
        static readonly List<Crossing> crossings = new();
        static readonly List<Battle> battles = new();
        static readonly List<CheckpointVisit> checkpointVisits = new();
        static bool done;
        static bool fullCombat;
        static Battle activeBattle;
        static float simulated, nextSample;
        static int routeSteps;
        static WuxiaBossDuel game;
        static WuxiaLegacyLevel level;
        static CharacterController hero;
        static MethodInfo advance;

        [Serializable] sealed class RoutePoint { public string name; public float seconds; public Vector3 position; }
        [Serializable] sealed class Crossing
        {
            public int destination, airborneFrames;
            public float gapMetres, minimumFeetY, maximumFeetY;
            public Vector3 from, to;
        }
        [Serializable] sealed class Battle
        {
            public int encounter, startingEnemyHealth, startingPlayerHealth, remainingPlayerHealth;
            public int damageDealt, playerContacts, damagingContacts, enemyContacts, parries, guards, dodgeInputs, avoidedContacts, hurtContacts;
            public float startedAt, finishedAt;
            public string enemy;
            public List<CombatEvent> events = new();
        }
        [Serializable] sealed class CombatEvent
        {
            public string kind;
            public float seconds;
            public int move, damage, enemyHealth, playerHealth;
            public Vector3 playerPosition;
        }
        [Serializable] sealed class CheckpointVisit
        {
            public int index, beforeHealth, afterHealth;
            public float seconds;
            public Vector3 position;
        }
        [Serializable] sealed class Report
        {
            public string result, utc, note, error;
            public string[] passed;
            public int realSimulationSteps;
            public float simulatedSeconds;
            public RoutePoint[] route;
            public Crossing[] bridgeCrossings;
            public Battle[] battles;
            public CheckpointVisit[] checkpointVisits;
            public int remainingPlayerHealth;
            public Vector3 finalPlayerPosition;
        }

        static WuxiaLegacyLevelCheck() { EditorApplication.update += Check; }

        [MenuItem("AFTERBEAT/Validate Wuxia Legacy Level")]
        public static void Run()
        {
            RunMode(false);
        }

        [MenuItem("AFTERBEAT/Validate Wuxia Legacy Full Run")]
        public static void RunFullCombat()
        {
            RunMode(true);
        }

        static void RunMode(bool combat)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run this check from Edit Mode.");
            if (SessionState.GetBool("Wuxia.PlayCheck", false))
                throw new InvalidOperationException("The combat fixture check is still pending.");
            EditorSceneManager.OpenScene(DuelBuild.Scene);
            done = false;
            SessionState.SetBool(FullRunFlag, combat);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        static void Check()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying || done || Time.frameCount < 8) return;
            done = true;
            fullCombat = SessionState.GetBool(FullRunFlag, false);
            passed.Clear(); route.Clear(); crossings.Clear(); battles.Clear(); checkpointVisits.Clear(); activeBattle = null;
            simulated = nextSample = 0; routeSteps = 0;
            string error = null;
            try
            {
                game = Object.FindAnyObjectByType<WuxiaBossDuel>();
                Require(game && game.LegacyLevel, "formal duel scene loads the complete legacy level");
                game.enabled = false; // Only the test's real fixed-step inputs advance gameplay during this editor callback.
                level = game.LegacyLevel;
                object fighter = Field("hero");
                hero = (CharacterController)fighter.GetType().GetField("body", Instance).GetValue(fighter);
                advance = typeof(WuxiaBossDuel).GetMethod("AdvanceCombat", Instance);
                Require(hero && advance != null, "actual player CharacterController and AdvanceCombat entry exist");
                InspectIsolation();
                if (fullCombat) PlayFourEncounters();
                else
                {
                    InspectGeometry();
                    CheckGatesAndFirstRetry();
                    TraverseWholeLevel();
                    CheckUpperRetryAndNewGame();
                }
            }
            catch (Exception exception)
            {
                error = (exception is TargetInvocationException invocation && invocation.InnerException != null ? invocation.InnerException : exception).ToString();
                Debug.LogError("WUXIA LEGACY FAIL " + error);
            }
            finally
            {
                SessionState.SetBool(Pending, false);
                SessionState.SetBool(FullRunFlag, false);
                Directory.CreateDirectory(Output);
                var report = new Report
                {
                    result = error == null ? "PASS" : "FAIL", utc = DateTime.UtcNow.ToString("O"), error = error,
                    note = fullCombat
                        ? "Four real encounters and the complete original route use only StartNewLevel once and legal movement/light/heavy/guard/dodge inputs through AdvanceCombat at 120 Hz. This run never calls a defeat handler, writes health/progress, teleports waypoints, or retries after defeat. Checkpoint healing is the normal game's own behavior. Combat event records show observed damage and defenses."
                        : "Enemy defeats are explicit progression fixtures, not proof of winning combat. The recorded spawn-to-exit route uses the formal player's AdvanceCombat and CharacterController at 120 Hz, including actual dodge input. No route waypoint teleport is used. Door collision probes and checkpoint fixtures are separate tests.",
                    passed = passed.ToArray(), realSimulationSteps = routeSteps, simulatedSeconds = simulated,
                    route = route.ToArray(), bridgeCrossings = crossings.ToArray(), battles = battles.ToArray(), checkpointVisits = checkpointVisits.ToArray(),
                    remainingPlayerHealth = game ? game.PlayerHealth : 0, finalPlayerPosition = hero ? hero.transform.position : Vector3.zero
                };
                string reportName = fullCombat ? "FullRunValidation" : "Validation";
                File.WriteAllText(Output + "/" + reportName + ".json", JsonUtility.ToJson(report, true) + "\n");
                File.WriteAllText(Output + "/" + reportName + ".txt", report.result + " " + passed.Count + " checks\n" + string.Join("\n", passed) + "\n" + (error ?? "Complete actual input route reached the exit.") + "\n");
                Debug.Log("WUXIA LEGACY " + report.result + " " + passed.Count + " checks; " + Output + "/" + reportName + ".json");
                EditorApplication.ExitPlaymode();
            }
        }

        static object Field(string name) => typeof(WuxiaBossDuel).GetField(name, Instance).GetValue(game);
        static void Set(string name, object value) => typeof(WuxiaBossDuel).GetField(name, Instance).SetValue(game, value);
        static void Call(string name, params object[] args)
        {
            var method = typeof(WuxiaBossDuel).GetMethod(name, Instance);
            if (method == null) throw new MissingMethodException(typeof(WuxiaBossDuel).FullName, name);
            method.Invoke(game, args);
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            passed.Add(message); Debug.Log("WUXIA LEGACY PASS " + message);
        }
        static Vector3 P(float x, float y, float z) => level.transform.TransformPoint(new Vector3(x, y, z));
        static Vector3 Local(Vector3 point) => level.transform.InverseTransformPoint(point);
        static float HorizontalDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        static void InspectIsolation()
        {
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string[] forbidden = { "FreeRhythmCombatController", "ClockyardBeatStairRoute", "ClockyardBeatRig", "FloorPulse", "RhythmAudio", "WorldBeatNotesPresentation", "ObstacleDspCues" };
            Require(!behaviours.Any(b => b && forbidden.Contains(b.GetType().Name)), "scene contains no legacy rhythm controller, platform driver, music clock rig, or beat presentation");
            Require(!behaviours.Where(b => b).SelectMany(b => b.GetType().GetFields(Instance))
                .Any(f => f.FieldType.Name == "BeatClock"), "live MonoBehaviours own no BeatClock field");
            Require(level.sourceLayoutGuid == "f3e23c38aec7642f9ba912dcc241c26b", "baked source is the scene's actual BC1RearLevel asset");
            Require(level.transform.Find("LegacyPhysics") && level.groundColliders.Length > 10 && level.groundColliders.All(c => c && c.enabled && !c.isTrigger),
                "baked support surfaces are enabled physical colliders");
            Require(level.gates.Length == 3 && level.gates.All(g => g.root && g.blockers.Length > 0 && g.blockers.All(c => c && !c.isTrigger)),
                "three separately controlled gates retain real blockers");
            Require(Vector3.Distance(level.Spawn, P(0, 0, -10.6f)) < .001f &&
                Vector3.Distance(level.FirstCheckpoint, P(0, .36f, 14.6f)) < .001f &&
                Vector3.Distance(level.UpperCheckpoint, P(35.7f, .36f, 53.4f)) < .001f &&
                Vector3.Distance(level.BossSpawn, P(55.2f, -3.24f, 53.4f)) < .001f &&
                Vector3.Distance(level.Exit, P(58.8f, -3.24f, 63.376f)) < .001f, "spawn, two checkpoints, boss and exit retain their original world coordinates");
        }

        static void Ground(float x, float y, float z, string label)
        {
            var point = P(x, y, z);
            Require(level.TryGroundHeight(point, out float actual) && Mathf.Abs(actual - point.y) < .015f,
                label + ": actual collider top matches " + new Vector3(x, y, z).ToString("F3"));
        }
        static void InspectGeometry()
        {
            Ground(0, 0, -10.6f, "original entrance courtyard");
            Ground(-7.9f, 0, -17.4f, "courtyard south-west extent");
            Ground(7.9f, 0, 10.5f, "courtyard north-east extent");
            Ground(0, .36f, 14.6f, "first checkpoint landing");
            Ground(0, .36f, 30, "expanded north corridor");
            Ground(0, .36f, 47.4f, "D north turn around opaque partition");
            float[] x = { 8.4f, 10.8f, 13.2f, 15.6f, 18, 20.4f, 22.8f, 25.2f, 27.6f };
            float[] y = { .36f, .36f, .51f, .66f, .66f, .66f, .51f, .36f, .36f };
            Require(level.bridgeSupports.Length == 9, "all nine bridge and arena support markers were baked");
            for (int i = 0; i < x.Length; i++)
            {
                Require(Vector3.Distance(level.bridgeSupports[i], new Vector3(x[i], y[i], 47.4f)) < .005f, "bridge support " + i + " preserves the original static coordinates");
                Ground(x[i], y[i], 47.4f, "bridge support " + i);
            }
            foreach (float gapX in new[] { 9.45f, 12, 14.4f, 16.65f, 19.35f, 21.6f, 24, 26.25f })
                Require(!level.TryGroundHeight(P(gapX, .66f, 47.4f), out _), "physical bridge gap is unfilled at x=" + gapX.ToString("F2"));
            Ground(35.3f, .36f, 54.6f, "9.6 metre arena far corner");
            Ground(36.3f, .36f, 53.4f, "R2 neck connecting arena and stairs");
            for (int step = 0; step < 32; step++)
            {
                var p = P(36.75f + .3f * step, .36f - .1125f * (step + 1), 53.4f);
                if (!level.TryGroundHeight(p, out float actual) || Mathf.Abs(actual - p.y) > .015f)
                    throw new InvalidOperationException("Original stair tread " + (step + 1) + " missing/wrong height at " + p);
            }
            Require(true, "all 32 actual stair treads preserve 0.30m depth and 0.1125m descending rise");
            Ground(47.2f, -3.24f, 53.4f, "lower stair landing");
            Ground(49.2f, -3.24f, 44.1f, "expanded lower hall south-west extent");
            Ground(75.8f, -3.24f, 62.5f, "expanded lower hall north-east extent");
            Ground(58.8f, -3.24f, 63.7f, "original exit landing beyond the final gate");
        }

        static void Gates(bool first, bool second, bool third, string label)
        {
            bool[] expected = { first, second, third };
            Require(Enumerable.Range(0, 3).All(i => level.gates[i].open == expected[i] && level.gates[i].blockers.All(c => c.enabled != expected[i])), label);
        }
        static void DefeatFixture()
        {
            Set("bossHP", 0);
            Call("DefeatLevelEnemy");
            advance.Invoke(game, new object[] { 1.21f, Vector3.zero, false, false, false, false });
        }
        static void PositionFixture(Vector3 position)
        {
            hero.enabled = false; hero.transform.position = position; hero.enabled = true;
            CallFighter("ResetGravity"); Physics.SyncTransforms();
        }
        static void CallFighter(string name)
        {
            var fighter = Field("hero"); fighter.GetType().GetMethod(name, Instance).Invoke(fighter, null);
        }
        static void CheckGatesAndFirstRetry()
        {
            game.StartNewLevel();
            Require(game.LevelProgress == 0 && game.LevelCheckpoint == 0 && game.BossMaximumHealth == 9, "new level starts at the 9 HP entrance enemy with no checkpoint");
            Gates(false, false, false, "all three gates start closed");
            ProbeGate(0, false);
            DefeatFixture();
            Require(game.LevelProgress == 1 && game.BossMaximumHealth == 12 && !game.Won, "first defeat selects the 12 HP guard without ending the level");
            Gates(true, false, false, "first defeat opens only gate one"); ProbeGate(0, true); ProbeGate(1, false);
            PositionFixture(level.FirstCheckpoint);
            advance.Invoke(game, new object[] { .05f, Vector3.zero, false, false, false, false });
            Require(game.LevelCheckpoint == 1, "physically entering R1 after the first defeat activates checkpoint one");
            ((WuxiaCombatRules)Field("rules")).Hurt(3); Call("Restart");
            Require(game.LevelProgress == 1 && game.LevelCheckpoint == 1 && game.PlayerHealth == ((WuxiaCombatRules)Field("rules")).MaxHealth &&
                HorizontalDistance(hero.transform.position, level.FirstCheckpoint) < .05f && game.BossMaximumHealth == 12,
                "R1 retry heals the player, preserves first defeat and resumes the guard encounter at R1");
            DefeatFixture();
            Require(game.LevelProgress == 2 && game.BossMaximumHealth == 18, "first guard defeat selects the 18 HP second guard");
            Gates(true, false, false, "one surviving guard keeps the lower-hall gate closed");
            DefeatFixture();
            Require(game.LevelProgress == 3 && game.BossMaximumHealth == 36, "both guards defeated selects the 36 HP boss");
            Gates(true, true, false, "both guards defeated opens gate two while the exit stays closed"); ProbeGate(1, true); ProbeGate(2, false);
            DefeatFixture();
            Require(game.LevelProgress == 4 && game.LevelExitOpen && !game.Won, "boss defeat opens the exit but does not award victory at a distance");
            Gates(true, true, true, "fourth defeat opens the final gate"); ProbeGate(2, true);
        }

        static void ProbeGate(int index, bool open)
        {
            // A separate physical probe is deliberately only a collision fixture, not the recorded route.
            var node = new GameObject("LegacyGateProbe_" + index);
            var body = node.AddComponent<CharacterController>();
            body.height = hero.height; body.radius = hero.radius; body.center = hero.center;
            body.skinWidth = hero.skinWidth; body.stepOffset = hero.stepOffset; body.slopeLimit = hero.slopeLimit; body.minMoveDistance = 0;
            Vector3 start = index == 0 ? P(0, 0, 11.15f) : index == 1 ? P(47.4f, -3.24f, 53.4f) : P(58.8f, -3.24f, 62.3f);
            Vector3 direction = index == 1 ? level.transform.right : level.transform.forward;
            float plane = index == 0 ? 12.15f : index == 1 ? 48.6f : 63.256f;
            body.enabled = false; node.transform.position = start; body.enabled = true; Physics.SyncTransforms();
            try
            {
                float furthest = float.NegativeInfinity;
                for (int i = 0; i < 240; i++)
                {
                    body.Move((direction * 1.8f + Vector3.down * 2) * Dt);
                    var p = Local(node.transform.position); furthest = Mathf.Max(furthest, (index == 1 ? p.x : p.z) - plane);
                    if (open && furthest > .25f) break;
                }
                Require(open ? furthest > .25f : furthest < -.1f,
                    "gate " + (index + 1) + (open ? " permits actual CharacterController passage when open" : " physically stops a walking CharacterController when closed"));
            }
            finally { Object.DestroyImmediate(node); }
        }

        static void Step(Vector3 direction, bool dodge = false, bool light = false, bool strong = false, bool block = false)
        {
            Vector3 before = hero.transform.position; int health = game.PlayerHealth;
            int checkpointBefore = game.LevelCheckpoint, enemyHealth = game.BossHealth;
            bool contactBefore = (bool)Field("contact");
            string stateBefore = Field("state").ToString();
            int moveBefore = (int)Field("moveIndex");
            advance.Invoke(game, new object[] { Dt, direction, dodge, light, strong, block });
            simulated += Dt; routeSteps++;
            if (Vector3.Distance(before, hero.transform.position) > .5f)
                throw new InvalidOperationException("Traversal discontinuity/respawn instead of movement: " + before + " -> " + hero.transform.position);
            if (fullCombat && game.LevelCheckpoint != checkpointBefore)
                checkpointVisits.Add(new CheckpointVisit { index = game.LevelCheckpoint, beforeHealth = health, afterHealth = game.PlayerHealth,
                    seconds = simulated, position = hero.transform.position });
            if (activeBattle != null)
            {
                if (dodge && (float)Field("dodgeTime") > 0) { activeBattle.dodgeInputs++; CombatLog("dodge input", moveBefore, 0); }
                int dealt = Mathf.Max(0, enemyHealth - game.BossHealth);
                if (!contactBefore && (bool)Field("contact"))
                {
                    activeBattle.playerContacts++; activeBattle.damageDealt += dealt;
                    if (dealt > 0) activeBattle.damagingContacts++;
                    CombatLog((bool)Field("heavy") ? "heavy contact" : "light contact", moveBefore, dealt);
                }
                if (stateBefore == "Windup" && Field("state").ToString() == "Recovery")
                {
                    activeBattle.enemyContacts++;
                    string outcome;
                    if (game.PlayerHealth < health) { activeBattle.hurtContacts++; outcome = "received damage"; }
                    else if ((float)Field("bossRecoveryDuration") > 2) { activeBattle.parries++; outcome = "parry"; }
                    else if ((bool)Field("guard") && moveBefore != 2) { activeBattle.guards++; outcome = "guard/no damage"; }
                    else { activeBattle.avoidedContacts++; outcome = "dodge or evade/no damage"; }
                    CombatLog(outcome, moveBefore, Mathf.Max(0, health - game.PlayerHealth));
                }
                activeBattle.remainingPlayerHealth = game.PlayerHealth;
                activeBattle.finishedAt = simulated;
            }
            if (simulated >= nextSample) { Record("sample"); nextSample = simulated + .5f; }
            if ((!fullCombat && game.PlayerHealth < health) || game.Dead)
                throw new InvalidOperationException(fullCombat ? "Real input run was defeated at " + hero.transform.position :
                    "Traversal lost health/fell instead of reaching the next support at " + hero.transform.position);
        }
        static void CombatLog(string kind, int move, int damage)
            => activeBattle.events.Add(new CombatEvent { kind = kind, move = move, damage = damage, seconds = simulated,
                enemyHealth = game.BossHealth, playerHealth = game.PlayerHealth, playerPosition = hero.transform.position });
        static void Record(string name) => route.Add(new RoutePoint { name = name, seconds = simulated, position = hero.transform.position });

        static void WalkTo(Vector3 target, string label, bool finalExit = false)
        {
            float distance = HorizontalDistance(hero.transform.position, target);
            int budget = Mathf.CeilToInt((distance / 1.8f * 2 + 5) / Dt);
            for (int frame = 0; frame < budget; frame++)
            {
                Vector3 delta = target - hero.transform.position; delta.y = 0;
                if (game.Won)
                {
                    if (!finalExit || Local(hero.transform.position).z < 63.316f - .02f)
                        throw new InvalidOperationException("Victory occurred before physically crossing the final door: " + Local(hero.transform.position));
                    Record(label); Require(true, label + " reached by continuous input"); return;
                }
                if (delta.magnitude < .055f && Mathf.Abs(hero.transform.position.y - target.y) < .16f)
                { Record(label); Require(true, label + " reached by continuous input"); return; }
                Step(delta.sqrMagnitude < .00001f ? Vector3.zero : delta.normalized);
            }
            throw new InvalidOperationException(label + " unreachable by real movement; current=" + Local(hero.transform.position) + ", target=" + Local(target));
        }

        static void DodgeAcross(int destination, float sourceRight, float sourceHeight, float gap, float targetMin, float targetMax, float targetHeight)
        {
            WalkTo(P(sourceRight - .33f, sourceHeight, 47.4f), "bridge launch " + destination);
            while ((float)Field("dodgeCooldown") > 0) Step(Vector3.zero);
            var crossing = new Crossing { destination = destination, gapMetres = gap, from = hero.transform.position,
                minimumFeetY = hero.transform.position.y, maximumFeetY = hero.transform.position.y };
            Step(level.transform.right, true);
            Require((float)Field("dodgeTime") > 0, "bridge crossing " + destination + " uses the actual dodge input/state");
            for (int frame = 0; frame < 120; frame++)
            {
                if (!hero.isGrounded) crossing.airborneFrames++;
                crossing.minimumFeetY = Mathf.Min(crossing.minimumFeetY, hero.transform.position.y);
                crossing.maximumFeetY = Mathf.Max(crossing.maximumFeetY, hero.transform.position.y);
                if ((float)Field("dodgeTime") <= 0 && hero.isGrounded) break;
                Step(Vector3.zero);
            }
            crossing.to = hero.transform.position; crossings.Add(crossing); Record("bridge landing " + destination);
            Vector3 p = Local(hero.transform.position);
            Require(p.x > targetMin + .1f && p.x < targetMax && Mathf.Abs(p.y - targetHeight) < .16f && hero.isGrounded,
                "bridge crossing " + destination + " lands on the actual next collider across " + gap.ToString("F1") + "m gap");
            if (destination == 1) Require(crossing.airborneFrames > 0 && crossing.minimumFeetY < crossing.from.y - .001f,
                "first 0.9m gap has a real unsupported gravity phase before landing");
        }

        static void TraverseWholeLevel()
        {
            game.StartNewLevel();
            // Isolate traversability from combat: use the normal defeat handler and its real 1.2s wave transition.
            for (int i = 0; i < 4; i++) DefeatFixture();
            Require(game.LevelProgress == 4 && !game.Won && HorizontalDistance(hero.transform.position, level.Spawn) < .05f,
                "traversal fixture opens the route without moving the player away from original spawn");
            simulated = nextSample = 0; routeSteps = 0; route.Clear(); crossings.Clear(); Record("original spawn");
            WalkTo(P(0, 0, 10.5f), "original courtyard north approach");
            WalkTo(level.FirstCheckpoint, "gate one and original entrance ramp to R1");
            Require(game.LevelCheckpoint == 1, "continuous traversal activates R1");
            WalkTo(P(0, .36f, 40), "expanded north cloister");
            WalkTo(P(0, .36f, 47.4f), "D turn north of original reveal partition");
            DodgeAcross(1, 9, .36f, .9f, 9.9f, 11.7f, .36f);
            DodgeAcross(2, 11.7f, .36f, .6f, 12.3f, 14.1f, .51f);
            DodgeAcross(3, 14.1f, .51f, .6f, 14.7f, 16.5f, .66f);
            DodgeAcross(4, 16.5f, .66f, .3f, 16.8f, 19.2f, .66f);
            DodgeAcross(5, 19.2f, .66f, .3f, 19.5f, 21.3f, .66f);
            DodgeAcross(6, 21.3f, .66f, .6f, 21.9f, 23.7f, .51f);
            DodgeAcross(7, 23.7f, .51f, .6f, 24.3f, 26.1f, .36f);
            DodgeAcross(8, 26.1f, .36f, .3f, 26.4f, 36, .36f);
            WalkTo(P(31.2f, .36f, 50.4f), "complete E square arena");
            WalkTo(level.UpperCheckpoint, "R2 before descending stairs");
            Require(game.LevelCheckpoint == 2, "continuous traversal activates R2 after the two guards are cleared");
            WalkTo(P(46.8f, -3.24f, 53.4f), "all 32 original descending stair treads");
            WalkTo(P(50, -3.24f, 53.4f), "gate two into the lower hall");
            WalkTo(P(58.8f, -3.24f, 53.4f), "original lower boss hall centre");
            WalkTo(P(58.8f, -3.24f, 62.45f), "inside of gate three before crossing");
            Require(!game.Won, "standing inside the open final gate is not yet victory");
            WalkTo(level.Exit, "physical exit beyond gate three", true);
            if (!game.Won) Step(Vector3.zero);
            Require(game.Won && !game.Dead && Local(hero.transform.position).z >= 63.316f - .02f,
                "victory occurs only after actual spawn-to-exit traversal crosses the final threshold");
            Require(crossings.Count == 8 && routeSteps > 1000, "record contains eight real dodge crossings and continuous full-route simulation");
        }

        static Transform CurrentEnemyRoot()
        {
            object fighter = Field("enemy");
            return ((CharacterController)fighter.GetType().GetField("body", Instance).GetValue(fighter)).transform;
        }

        static void WaitForNextEnemy()
        {
            int frames = 0;
            while (game.LevelProgress < 4 && (bool)Field("encounterDefeated"))
            {
                if (++frames > 300) throw new InvalidOperationException("The normal next-encounter delay did not finish.");
                Step(Vector3.zero);
            }
        }

        static Vector3 SideDodge(Vector3 toward, int encounter)
        {
            Vector3 side = Vector3.Cross(Vector3.up, toward).normalized;
            Bounds arena = encounter < 3 ? level.GuardBounds : level.BossBounds;
            float Score(Vector3 direction)
            {
                Vector3 destination = hero.transform.position + direction * 2.35f;
                if (!level.TryGroundHeight(destination, out float y) || Mathf.Abs(y - hero.transform.position.y) > .35f) return -10000;
                return Mathf.Min(destination.x - arena.min.x, arena.max.x - destination.x,
                    destination.z - arena.min.z, arena.max.z - destination.z);
            }
            return Score(side) >= Score(-side) ? side : -side;
        }

        static void FightWithLegalInputs(int expectedEncounter)
        {
            WaitForNextEnemy();
            Require(game.LevelProgress == expectedEncounter && (int)Field("encounterIndex") == expectedEncounter,
                "actual encounter " + (expectedEncounter + 1) + " is selected in original route order");
            Transform target = CurrentEnemyRoot();
            activeBattle = new Battle { encounter = expectedEncounter, enemy = target.name, startingEnemyHealth = game.BossHealth,
                startingPlayerHealth = game.PlayerHealth, remainingPlayerHealth = game.PlayerHealth, startedAt = simulated };
            battles.Add(activeBattle);
            bool heavyUsed = false, lightUsed = false;
            string previousState = string.Empty;
            const int maxFrames = 120 * 240;
            for (int frame = 0; frame < maxFrames && game.LevelProgress == expectedEncounter; frame++)
            {
                string state = Field("state").ToString();
                float remaining = (float)Field("stateTime");
                int move = (int)Field("moveIndex");
                if (state == "Recovery" && previousState != "Recovery") heavyUsed = lightUsed = false;
                previousState = state;
                Vector3 delta = target.position - hero.transform.position; delta.y = 0;
                float distance = delta.magnitude;
                Vector3 toward = distance > .001f ? delta / distance : hero.transform.forward;
                bool free = (float)Field("attackTime") <= 0 && (float)Field("dodgeTime") <= 0 && (float)Field("staggerTime") <= 0;
                Vector3 movement = Vector3.zero;
                bool dodge = false, light = false, strong = false, block = false;
                if (free)
                {
                    if (state == "Approach") movement = distance > 1.6f ? toward : Vector3.zero;
                    else if (state == "Windup")
                    {
                        if (move == 0)
                        {
                            // Raise a fresh guard inside the real 0.2 second parry window; never write guardAge.
                            block = remaining <= .14f;
                            if (!block && distance > 1.6f) movement = toward;
                        }
                        else if (remaining <= .16f && (float)Field("dodgeCooldown") <= 0)
                        { movement = SideDodge(toward, expectedEncounter); dodge = true; }
                        else if (remaining > .16f && distance > 1.6f) movement = toward;
                    }
                    else if (state == "Recovery")
                    {
                        if (distance > 1.6f) movement = toward;
                        bool facing = Vector3.Angle(hero.transform.forward, toward) < 30;
                        if (!heavyUsed && remaining > .9f && distance <= 2.1f && facing)
                        { strong = true; heavyUsed = true; movement = Vector3.zero; }
                        else if (!lightUsed && remaining > .47f && remaining <= .9f && distance <= 1.75f && facing)
                        { light = true; lightUsed = true; movement = Vector3.zero; }
                    }
                }
                Step(movement, dodge, light, strong, block);
            }
            Require(game.LevelProgress == expectedEncounter + 1 && activeBattle.damageDealt == activeBattle.startingEnemyHealth && activeBattle.damagingContacts > 0,
                "enemy " + (expectedEncounter + 1) + " defeated only by observed real attack contacts, damage=" + activeBattle.damageDealt);
            Require(activeBattle.parries + activeBattle.guards + activeBattle.avoidedContacts > 0,
                "enemy " + (expectedEncounter + 1) + " includes a successful actual defense");
            Record("real defeat " + (expectedEncounter + 1)); activeBattle = null;
            WaitForNextEnemy();
        }

        static void PlayFourEncounters()
        {
            // This path deliberately never calls DefeatFixture, PositionFixture, Set, Hurt, or the defeat handler.
            game.StartNewLevel(); Record("original spawn, actual four-fight run");
            Gates(false, false, false, "real run begins with all three gates closed");
            FightWithLegalInputs(0);
            Gates(true, false, false, "actual first victory opens only gate one");
            WalkTo(P(0, 0, 10.5f), "courtyard north after real entrance fight");
            WalkTo(level.FirstCheckpoint, "actual R1 visit after first fight");
            Require(game.LevelCheckpoint == 1 && game.PlayerHealth == ((WuxiaCombatRules)Field("rules")).MaxHealth,
                "R1 restores health through the game's normal checkpoint behavior");
            WalkTo(P(0, .36f, 40), "actual north cloister traversal");
            WalkTo(P(0, .36f, 47.4f), "actual D corner traversal");
            DodgeAcross(1, 9, .36f, .9f, 9.9f, 11.7f, .36f);
            DodgeAcross(2, 11.7f, .36f, .6f, 12.3f, 14.1f, .51f);
            DodgeAcross(3, 14.1f, .51f, .6f, 14.7f, 16.5f, .66f);
            DodgeAcross(4, 16.5f, .66f, .3f, 16.8f, 19.2f, .66f);
            DodgeAcross(5, 19.2f, .66f, .3f, 19.5f, 21.3f, .66f);
            DodgeAcross(6, 21.3f, .66f, .6f, 21.9f, 23.7f, .51f);
            DodgeAcross(7, 23.7f, .51f, .6f, 24.3f, 26.1f, .36f);
            DodgeAcross(8, 26.1f, .36f, .3f, 26.4f, 36, .36f);
            FightWithLegalInputs(1);
            Gates(true, false, false, "actual first guard victory does not skip the second guard");
            FightWithLegalInputs(2);
            Gates(true, true, false, "actual second guard victory opens the lower-hall gate");
            WalkTo(P(31.2f, .36f, 50.4f), "cross cleared E square after two real guard fights");
            WalkTo(level.UpperCheckpoint, "actual R2 visit after guard fights");
            Require(game.LevelCheckpoint == 2 && game.PlayerHealth == ((WuxiaCombatRules)Field("rules")).MaxHealth,
                "R2 restores health through normal checkpoint behavior");
            WalkTo(P(46.8f, -3.24f, 53.4f), "actual descending stairs after guard fights");
            WalkTo(P(50, -3.24f, 53.4f), "actual lower-hall entrance");
            FightWithLegalInputs(3);
            Gates(true, true, true, "actual boss defeat opens the final gate");
            Require(!game.Won, "actual boss death still requires walking to the exit");
            WalkTo(P(58.8f, -3.24f, 53.4f), "lower hall after actual boss defeat");
            WalkTo(P(58.8f, -3.24f, 62.45f), "final gate inside after actual boss defeat");
            Require(!game.Won, "four-fight run is not won from inside the final door");
            WalkTo(level.Exit, "actual full-level exit after four real fights", true);
            if (!game.Won) Step(Vector3.zero);
            Require(game.Won && !game.Dead && Local(hero.transform.position).z >= 63.316f - .02f,
                "four-fight run wins only by physically reaching the final exit");
            Require(battles.Count == 4 && battles.Sum(b => b.damageDealt) == 75 && crossings.Count == 8 &&
                checkpointVisits.Any(v => v.index == 1) && checkpointVisits.Any(v => v.index == 2),
                "full run records 75 actual enemy HP removed, eight bridge dodges and both normal checkpoints");
        }

        static void CheckUpperRetryAndNewGame()
        {
            Call("Restart");
            Require(game.LevelCheckpoint == 0 && game.LevelProgress == 0 && !game.Won &&
                HorizontalDistance(hero.transform.position, level.Spawn) < .05f && game.BossMaximumHealth == 9,
                "replay after a complete victory starts a fresh run at the original entrance");
            Gates(false, false, false, "victory replay closes all three gates");
            for (int i = 0; i < 3; i++) DefeatFixture();
            PositionFixture(level.UpperCheckpoint);
            advance.Invoke(game, new object[] { .05f, Vector3.zero, false, false, false, false });
            Require(game.LevelCheckpoint == 2, "separate defeat fixture activates R2 after the guard encounters");
            ((WuxiaCombatRules)Field("rules")).Hurt(10);
            Call("FinishDuel", false);
            Require(game.Dead && !game.Won, "separate R2 retry fixture enters the real defeat result flow");
            Call("Restart");
            Require(game.LevelCheckpoint == 2 && game.LevelProgress == 3 && game.BossMaximumHealth == 36 && !game.Won &&
                game.PlayerHealth == ((WuxiaCombatRules)Field("rules")).MaxHealth && HorizontalDistance(hero.transform.position, level.UpperCheckpoint) < .05f,
                "R2 retry restores upper landing, keeps both guards cleared and rearms only the boss");
            Gates(true, true, false, "R2 retry keeps first two gates open and closes the final exit");
            game.StartNewLevel();
            Require(game.LevelCheckpoint == 0 && game.LevelProgress == 0 && !game.Won && !game.LevelExitOpen &&
                HorizontalDistance(hero.transform.position, level.Spawn) < .05f && game.BossMaximumHealth == 9,
                "new game clears progress and checkpoints and returns to the original entrance");
            Gates(false, false, false, "new game closes all three physical gates again");
        }
    }
}
