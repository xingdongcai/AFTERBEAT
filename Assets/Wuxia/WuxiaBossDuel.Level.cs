using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel
    {
        // The original route is retained. Only the encounter rules and visible art change.
        static readonly int[] EncounterHealth = { 9, 12, 18, 36 };
        static readonly string[] EncounterNames = { "庭前剑客", "守桥剑客", "守门剑客", "寒江客" };
        WuxiaLegacyLevel legacyLevel;
        DuelFighter[] levelEnemies;
        int encounterIndex, clearedEncounters, checkpoint, checkpointCleared;
        bool encounterDefeated;
        float nextEncounterDelay;
        Vector3 lastSafeGround;

        public WuxiaLegacyLevel LegacyLevel => legacyLevel;
        public int LevelProgress => clearedEncounters;
        public int LevelCheckpoint => checkpoint;
        public bool LevelExitOpen => legacyLevel && clearedEncounters == 4;
        bool EnemyCanFight => !legacyLevel || !encounterDefeated && clearedEncounters < 4;
        float CheckpointYaw => checkpoint == 2 ? 90 : 0;
        Vector3 CheckpointPosition => checkpoint == 2 ? legacyLevel.UpperCheckpoint :
            checkpoint == 1 ? legacyLevel.FirstCheckpoint : legacyLevel.Spawn;

        bool UseCombatFixture()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCombatReview") >= 0) return true;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaWalkReview") >= 0) return true;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("Wuxia.PlayCheck", false)) return true;
#endif
            return false;
        }

        void CreateLevelActors()
        {
            if (!legacyLevel) return;
            var boss = enemy;
            levelEnemies = new[] { new DuelFighter(art, true), new DuelFighter(art, true), new DuelFighter(art, true), boss };
            hero.UseTerrain(legacyLevel);
            for (int i = 0; i < levelEnemies.Length; i++)
            {
                levelEnemies[i].Root.name = EncounterNames[i];
                levelEnemies[i].UseTerrain(legacyLevel);
                levelEnemies[i].UseExternalEffects();
            }
            enemy = levelEnemies[0];
        }

        public void StartNewLevel()
        {
            ResetLevelProgress();
            Restart();
        }

        void ResetLevelProgress()
        {
            checkpoint = checkpointCleared = clearedEncounters = encounterIndex = 0;
            encounterDefeated = false;
        }

        void ResetLevelActors()
        {
            clearedEncounters = checkpointCleared;
            encounterIndex = Mathf.Min(3, clearedEncounters);
            encounterDefeated = false;
            nextEncounterDelay = 0;
            var spawns = new[] { legacyLevel.transform.TransformPoint(new Vector3(0, 0, 6.6f)),
                legacyLevel.GuardPositions[0], legacyLevel.GuardPositions[1], legacyLevel.BossSpawn };
            for (int i = 0; i < levelEnemies.Length; i++)
            {
                var fighter = levelEnemies[i];
                fighter.Root.gameObject.SetActive(i >= clearedEncounters);
                fighter.body.enabled = true;
                FreeRhythmCombatController.Teleport(fighter.body, spawns[i]);
                fighter.Root.rotation = Quaternion.Euler(0, i == 3 ? 270 : 180, 0);
                fighter.ResetPose();
            }
            enemy = levelEnemies[encounterIndex];
            FreeRhythmCombatController.Teleport(hero.body, CheckpointPosition);
            lastSafeGround = CheckpointPosition;
            legacyLevel.SetGateOpen(0, clearedEncounters >= 1);
            legacyLevel.SetGateOpen(1, clearedEncounters >= 3);
            legacyLevel.SetGateOpen(2, false);
            Physics.SyncTransforms();
        }

        Vector3 LevelForward
        {
            get
            {
                var p = legacyLevel.transform.InverseTransformPoint(hero.Root.position);
                if (clearedEncounters == 4) return legacyLevel.Exit - hero.Root.position;
                if (clearedEncounters == 0 && p.z > 12 || clearedEncounters < 3 && p.x > 36)
                    return enemy.Root.position - hero.Root.position;
                // Preserve the original route's north turn and upper landing even after
                // removing the indoor walls for the outdoor art pass.
                if (p.x < 6 && p.z < 47.05f) return legacyLevel.transform.forward;
                if (p.x < 26.4f) return legacyLevel.transform.right;
                if (p.x < 35.6f) return (clearedEncounters < 3 ? enemy.Root.position : legacyLevel.UpperCheckpoint) - hero.Root.position;
                if (p.x < 49) return legacyLevel.transform.right;
                return legacyLevel.BossSpawn - hero.Root.position;
            }
        }

        string LevelObjective
        {
            get
            {
                if (!legacyLevel) return "水庭问剑";
                if (clearedEncounters == 4) return "走向庭后出口";
                if (combatEngaged) return "击败" + EncounterNames[encounterIndex];
                var p = legacyLevel.transform.InverseTransformPoint(hero.Root.position);
                if (clearedEncounters == 0) return p.z > 12 ? "返回入口 · 迎战庭前剑客" : "前往庭前 · 迎战剑客";
                if (clearedEncounters < 3)
                {
                    if (p.x > 36) return "返回断桥平台 · 击败守门剑客";
                    if (p.z < 44) return "穿过长廊";
                    if (p.x < 26.4f) return "越过断桥 · 空格闪避跨隙";
                    return "击败两名守门剑客";
                }
                return p.x < 49 ? "沿石阶下行 · 前往水庭" : "水庭问剑 · 迎战寒江客";
            }
        }

        void TickPassiveLevelActors(float dt)
        {
            if (!legacyLevel) return;
            for (int i = 0; i < levelEnemies.Length; i++)
            {
                var fighter = levelEnemies[i];
                if (!fighter.Root.gameObject.activeSelf) continue;
                if (fighter == enemy && EnemyCanFight) continue;
                fighter.Pose(0, 0, 0, 0, i < clearedEncounters ? 1 : 0, dt);
            }
        }

        void TickLevelProgress(float dt)
        {
            if (!legacyLevel) return;
            if (encounterDefeated && clearedEncounters < 4)
            {
                nextEncounterDelay -= dt;
                if (nextEncounterDelay <= 0) SelectNextEncounter();
            }
            var position = hero.Root.position;
            if (position.y < legacyLevel.WorldBounds.min.y || !InsideHorizontal(legacyLevel.WorldBounds, position))
            {
                rules.Hurt(2);
                attackTime = dodgeTime = bufferedAttackTime = 0;
                FreeRhythmCombatController.Teleport(hero.body, lastSafeGround);
                hero.ResetPose();
                Signal("失足", DuelCue.Hurt, hero.Root.position);
                if (rules.Dead) FinishDuel(false);
                return;
            }
            if (hero.body.isGrounded && StableSupport(position)) lastSafeGround = position;
            if (clearedEncounters >= 1 && checkpoint == 0 && CloseTo(position, legacyLevel.FirstCheckpoint, 1.65f))
                ActivateCheckpoint(1, 1);
            if (clearedEncounters >= 3 && checkpoint < 2 && CloseTo(position, legacyLevel.UpperCheckpoint, 1.65f))
                ActivateCheckpoint(2, 3);
            bool beyondExitDoor = legacyLevel.transform.InverseTransformPoint(position).z >=
                legacyLevel.transform.InverseTransformPoint(legacyLevel.Exit).z - .06f;
            if (clearedEncounters == 4 && beyondExitDoor && CloseTo(position, legacyLevel.Exit, 1.1f))
            {
                rules.MarkWon();
                FinishDuel(true);
            }
        }

        bool StableSupport(Vector3 position)
        {
            foreach (var offset in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                if (!legacyLevel.TryGroundHeight(position + offset * .33f, out float y) || Mathf.Abs(y - position.y) > .25f) return false;
            return true;
        }

        void ActivateCheckpoint(int index, int cleared)
        {
            checkpoint = index;
            checkpointCleared = cleared;
            rules.Reset();
            Audio.SetLowHealth(false);
            feedback = "歇脚 · 气血已恢复";
            feedbackTime = 3;
            lastSafeGround = CheckpointPosition;
        }

        void DefeatLevelEnemy()
        {
            encounterDefeated = true;
            clearedEncounters = encounterIndex + 1;
            nextEncounterDelay = 1.2f;
            combatEngaged = false;
            enemy.body.enabled = false;
            effects.ClearTelegraph();
            effects.SetBladeWindow(true, false);
            effects.PlayDeath(enemy.Root.position);
            Audio.Play(DuelCue.BossDeath, enemy.Root.position);
            Audio.SetCombatEngaged(false);
            legacyLevel.SetGateOpen(0, clearedEncounters >= 1);
            legacyLevel.SetGateOpen(1, clearedEncounters >= 3);
            legacyLevel.SetGateOpen(2, clearedEncounters == 4);
            feedback = clearedEncounters == 4 ? "寒江客退场 · 庭后门已开" : "剑客已退 · 继续前行";
            feedbackTime = 3;
        }

        void SelectNextEncounter()
        {
            encounterIndex = clearedEncounters;
            enemy = levelEnemies[encounterIndex];
            encounterDefeated = false;
            bossHP = BossMaximumHealth;
            state = BossState.Approach;
            stateTime = bossRecoveryDuration = 0;
            moveIndex = 0;
            bossFootDistance = 0;
            effects.BindFighter(true, enemy.Root, enemy.BladeBase, enemy.SwordTip);
        }

        void MoveEnemy(Vector3 delta)
        {
            if (legacyLevel)
            {
                var bounds = encounterIndex == 0 ? new Bounds(legacyLevel.transform.TransformPoint(new Vector3(0, 0, 0)), new Vector3(15, 6, 22)) :
                    encounterIndex < 3 ? legacyLevel.GuardBounds : legacyLevel.BossBounds;
                var next = enemy.Root.position + delta;
                next.x = Mathf.Clamp(next.x, bounds.min.x + .35f, bounds.max.x - .35f);
                next.z = Mathf.Clamp(next.z, bounds.min.z + .35f, bounds.max.z - .35f);
                delta = next - enemy.Root.position;
            }
            enemy.Move(delta);
        }

        static bool InsideHorizontal(Bounds bounds, Vector3 p) => p.x >= bounds.min.x && p.x <= bounds.max.x && p.z >= bounds.min.z && p.z <= bounds.max.z;
        static bool CloseTo(Vector3 a, Vector3 b, float radius) => Mathf.Abs(a.y - b.y) < .75f && new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < radius * radius;
    }
}
