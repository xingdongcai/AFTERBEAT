using UnityEngine;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel : MonoBehaviour
    {
        enum BossState { Approach, Windup, Recovery }
        const int MaxBossHP = 36;
        const float SimulationStep = 1f / 120f;
        const float DodgeDuration = .37f;
        readonly FreeCombatRules rules = new();
        static readonly string[] Names = { "横斩", "突进斩", "破势重斩" };
        static readonly float[] Windups = { .65f, .82f, 1.16f };
        static readonly float[] Ranges = { 2.1f, 2f, 2.5f };

        DuelFighter hero, enemy;
        RearFollowCameraRig cameraRig;
        DuelArt art;
        WuxiaInput input;
        WuxiaCombatEffects effects;
        [SerializeField] WuxiaAudioProfile audioProfile;
        public WuxiaAudio Audio { get; private set; }
        public int BossHealth => bossHP;
        public int BossMaximumHealth => MaxBossHP;
        public int PlayerHealth => rules.Health;
        public bool Won => rules.Won;
        public bool Dead => rules.Dead;

        BossState state;
        float stateTime, bossRecoveryDuration, attackTime, attackLength;
        float dodgeTime, dodgeCooldown, guardAge, feedbackTime, staggerTime;
        float heroFootDistance, bossFootDistance, cameraYaw, cameraYawVelocity;
        float bufferedAttackTime, comboGrace;
        int moveIndex, bossHP, comboStep;
        bool heavy, contact, guard, bufferedHeavy, audioStarted;
        Vector3 dodgeDirection;
        string feedback;

        void Start()
        {
            input = new WuxiaInput();
            input.Enable();
            art = gameObject.AddComponent<DuelArt>();
            art.Prepare();
            art.Court();
            hero = new DuelFighter(art, false);
            enemy = new DuelFighter(art, true);
            cameraRig = DuelArt.Node("跟随镜头", transform, Vector3.zero).gameObject.AddComponent<RearFollowCameraRig>();
            cameraRig.distance = 4.6f;
            cameraRig.height = 2.3f;
            cameraRig.lookHeight = 1.05f;
            cameraRig.lookAhead = 1.6f;
            cameraRig.ignoredRoot = hero.Root;
            Audio = gameObject.AddComponent<WuxiaAudio>();
            Audio.Initialize(audioProfile);
            effects = gameObject.AddComponent<WuxiaCombatEffects>();
            effects.BindFighter(false, hero.Root, hero.BladeBase, hero.SwordTip);
            effects.BindFighter(true, enemy.Root, enemy.BladeBase, enemy.SwordTip);
            hero.UseExternalEffects();
            enemy.UseExternalEffects();
            ResetDuel();
            InitializeFlow();
        }

        void ResetDuel()
        {
            FreeRhythmCombatController.Teleport(hero.body, new Vector3(0, 0, -3.5f));
            FreeRhythmCombatController.Teleport(enemy.body, new Vector3(0, 0, 4));
            hero.Root.rotation = Quaternion.identity;
            enemy.Root.rotation = Quaternion.Euler(0, 180, 0);
            rules.Reset();
            bossHP = MaxBossHP;
            state = BossState.Approach;
            moveIndex = comboStep = 0;
            stateTime = attackTime = dodgeTime = dodgeCooldown = feedbackTime = staggerTime = 0;
            bufferedAttackTime = comboGrace = guardAge = 0;
            guard = contact = false;
            feedback = string.Empty;
            cameraYaw = -10;
            cameraYawVelocity = 0;
            if (cameraRig.OutputCamera == null) cameraRig.Initialize(hero.ground);
            cameraRig.ResetView(new Cell(0, 1));
            cameraRig.SetOrbitAngles(cameraYaw, 13);
            cameraRig.OutputCamera.backgroundColor = RenderSettings.fogColor;
            cameraRig.OutputCamera.clearFlags = CameraClearFlags.Skybox;
            hero.ResetPose();
            enemy.ResetPose();
            heroFootDistance = bossFootDistance = 0;
            effects.ResetEffects();
        }

        // The original test entry point and the UI share this restart path.
        void Restart()
        {
            SetPaused(false);
            ResetDuel();
            duelStarted = true;
            Audio.BeginDuel(audioStarted);
            audioStarted = true;
            if (ui) ui.ShowPlaying();
        }

        void Update()
        {
            if (!duelStarted || hero == null) return;
            if (input.Restart.WasPressedThisFrame() && (!paused || rules.Won || rules.Dead))
            {
                Restart();
                return;
            }
            if (rules.Won || rules.Dead)
            {
                hero.Pose(0, 0, 0, 0, rules.Dead ? 1 : 0);
                enemy.Pose(0, 0, 0, 0, rules.Won ? 1 : 0);
                return;
            }
            if (paused || (ui && !ui.AcceptsGameplayInput)) return;

            float dt = Mathf.Min(Time.deltaTime, .1f);
            Vector3 toward = enemy.Root.position - hero.Root.position;
            if (toward.sqrMagnitude > .001f)
            {
                float targetYaw = Quaternion.LookRotation(toward).eulerAngles.y - 10;
                cameraYaw = Mathf.SmoothDampAngle(cameraYaw, targetYaw, ref cameraYawVelocity, .16f, 200, dt);
            }
            cameraRig.SetOrbitAngles(cameraYaw, 13);
            Vector2 move = input.Move.ReadValue<Vector2>();
            Vector3 movement = Quaternion.Euler(0, cameraYaw, 0) * new Vector3(move.x, 0, move.y);
            AdvanceCombat(dt, movement, input.Dodge.WasPressedThisFrame(),
                input.Light.WasPressedThisFrame(), input.Heavy.WasPressedThisFrame(), input.Guard.IsPressed());
        }

        // Small simulation steps preserve dodge/contact ordering across rendering frame rates.
        internal void AdvanceCombat(float delta, Vector3 movement, bool dodge, bool light, bool strong, bool block)
        {
            while (delta > .00001f && !rules.Won && !rules.Dead)
            {
                float step = Mathf.Min(delta, SimulationStep);
                delta -= step;
                feedbackTime = Mathf.Max(0, feedbackTime - step);
                if (attackTime <= 0 && dodgeTime <= 0 && staggerTime <= 0)
                {
                    Vector3 toward = enemy.Root.position - hero.Root.position;
                    if (toward.sqrMagnitude > .001f)
                        hero.Root.rotation = Quaternion.RotateTowards(hero.Root.rotation, Quaternion.LookRotation(toward), 720 * step);
                }
                TickPlayer(step, movement, dodge, light, strong, block);
                if (!rules.Won) TickBoss(step);
                dodge = light = strong = false;
            }
        }

        void TickPlayer(float dt, Vector3 movement, bool dodge, bool light, bool strong, bool block)
        {
            dodgeCooldown = Mathf.Max(0, dodgeCooldown - dt);
            staggerTime = Mathf.Max(0, staggerTime - dt);
            comboGrace = Mathf.Max(0, comboGrace - dt);
            bufferedAttackTime = Mathf.Max(0, bufferedAttackTime - dt);
            if (light || strong)
            {
                bufferedAttackTime = .12f;
                bufferedHeavy = strong;
            }
            bool free = attackTime <= 0 && dodgeTime <= 0 && staggerTime <= 0;
            bool guarding = free && block && !(dodge && dodgeCooldown <= 0);
            guardAge = guarding && guard ? guardAge + dt : 0;
            if (guarding && !guard) Audio.Play(DuelCue.GuardRaise, hero.Root.position);
            guard = guarding;
            if (free && dodge && dodgeCooldown <= 0)
            {
                dodgeTime = DodgeDuration;
                dodgeCooldown = .65f;
                bufferedAttackTime = 0;
                dodgeDirection = movement.sqrMagnitude > .01f ? movement.normalized : -hero.Root.forward;
                Audio.Play(DuelCue.Dodge, hero.Root.position);
                effects.PlayDodge(hero.Root.position, dodgeDirection);
            }
            else if (free && !guard && bufferedAttackTime > 0)
            {
                heavy = bufferedHeavy;
                bufferedAttackTime = 0;
                comboStep = heavy || comboGrace <= 0 ? 1 : comboStep % 3 + 1;
                comboGrace = 1.1f;
                attackLength = heavy ? .83f : .43f;
                attackTime = attackLength;
                contact = false;
                Audio.Play(heavy ? DuelCue.SlashHeavy : DuelCue.SlashLight, hero.Root.position);
            }

            float swing = 0, crouch = 0, stride = 0;
            bool bladeActive = false;
            if (dodgeTime > 0)
            {
                hero.Move(dodgeDirection * (6.3f * Mathf.Min(dt, dodgeTime)));
                dodgeTime = Mathf.Max(0, dodgeTime - dt);
                crouch = 1;
                if (dodgeTime <= 0) Audio.Play(DuelCue.DodgeLand, hero.Root.position);
            }
            else if (attackTime > 0)
            {
                attackTime = Mathf.Max(0, attackTime - dt);
                float phase = 1 - attackTime / attackLength;
                swing = Mathf.Sin(phase * Mathf.PI * 2);
                hero.SetAction(heavy ? DuelAction.Heavy : DuelAction.Light, phase);
                bladeActive = phase >= .3f && phase <= .66f;
                if (!contact && phase >= .48f)
                {
                    contact = true;
                    bool hit = InSector(hero, enemy, heavy ? 2.25f : 1.9f, 58);
                    var result = rules.ResolveSequencedAttack(comboStep, heavy, false, false, hit, !heavy && comboStep == 3);
                    if (hit)
                    {
                        enemy.Flinch();
                        bossHP = Mathf.Max(0, bossHP - result.Damage);
                        Signal(heavy ? "重创" : "中", heavy ? DuelCue.HitHeavy : DuelCue.HitLight, enemy.Root.position);
                        effects.PlayContact(ContactPoint(hero, enemy), hero.Root.forward,
                            heavy ? WuxiaContactKind.HeavyHit : WuxiaContactKind.Hit);
                        if (bossHP == 0)
                        {
                            rules.MarkWon();
                            FinishDuel(true);
                        }
                    }
                }
            }
            else if (staggerTime <= 0)
            {
                Vector3 before = hero.Root.position;
                hero.Move(movement * (guard ? 1.1f : 3.35f) * dt);
                Footstep(hero, before, ref heroFootDistance);
                stride = Mathf.Sin(Time.time * 11) * movement.magnitude;
            }
            hero.Pose(stride, swing, guard ? 1 : 0, crouch, 0, dt);
            effects.SetBladeWindow(false, bladeActive && !rules.Won, heavy ? WuxiaStrikeKind.Heavy : WuxiaStrikeKind.Light);
        }

        static bool InSector(DuelFighter from, DuelFighter to, float radius, float halfAngle) =>
            FreeRhythmCombatController.ContainsEnemySector(to.Root.position, from.Root.position, from.Root.forward, radius, halfAngle);

        static Vector3 ContactPoint(DuelFighter attacker, DuelFighter target)
        {
            Vector3 chest = target.Root.position + Vector3.up * 1.1f - attacker.Root.forward * .18f;
            Vector3 start = attacker.BladeBase.position, blade = attacker.SwordTip.position - start;
            float along = Mathf.Clamp01(Vector3.Dot(chest - start, blade) / Mathf.Max(.0001f, blade.sqrMagnitude));
            Vector3 nearest = start + blade * along;
            return Vector3.Distance(nearest, chest) <= .65f ? nearest : chest;
        }

        static Vector3 BladeContactPoint(DuelFighter attacker, DuelFighter defender)
        {
            Vector3 a = attacker.BladeBase.position, b = defender.BladeBase.position;
            Vector3 u = attacker.SwordTip.position - a, v = defender.SwordTip.position - b, w = a - b;
            float uu = u.sqrMagnitude, vv = v.sqrMagnitude, uv = Vector3.Dot(u, v);
            float uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w), denominator = uu * vv - uv * uv;
            float s = denominator > .0001f ? Mathf.Clamp01((uv * vw - vv * uw) / denominator) : 0;
            float t = Mathf.Clamp01((uv * s + vw) / Mathf.Max(.0001f, vv));
            s = Mathf.Clamp01((uv * t - uw) / Mathf.Max(.0001f, uu));
            return (a + u * s + b + v * t) * .5f;
        }

        bool DodgeInvulnerable => dodgeTime > .07f && dodgeTime <= DodgeDuration - .025f;
        float BossHalfAngle => moveIndex == 1 ? 32 : 76;

        void TickBoss(float dt)
        {
            Vector3 delta = hero.Root.position - enemy.Root.position;
            float stride = 0, swing = 0;
            bool bladeActive = false;
            stateTime -= dt;
            switch (state)
            {
                case BossState.Approach:
                    if (delta.sqrMagnitude > .001f) enemy.Root.rotation = Quaternion.LookRotation(delta);
                    if (delta.magnitude > (moveIndex == 1 ? 3.3f : 1.75f))
                    {
                        Vector3 before = enemy.Root.position;
                        enemy.Move(delta.normalized * (dt * 2.05f));
                        stride = Mathf.Sin(Time.time * 8);
                        Footstep(enemy, before, ref bossFootDistance);
                    }
                    else
                    {
                        state = BossState.Windup;
                        stateTime = Windups[moveIndex];
                        Audio.Play(moveIndex == 2 ? DuelCue.DangerWarning : DuelCue.AttackWarning, enemy.Root.position);
                        effects.BeginTelegraph(enemy.Root.position, enemy.Root.forward, Ranges[moveIndex], BossHalfAngle, stateTime, moveIndex == 2);
                    }
                    break;

                case BossState.Windup:
                    swing = Mathf.Clamp01(1 - stateTime / Windups[moveIndex]);
                    enemy.SetAction(BossAction(), swing * .48f);
                    bladeActive = stateTime < .12f;
                    if (moveIndex == 1 && stateTime < .25f)
                    {
                        float travelTime = Mathf.Clamp(stateTime + dt, 0, .25f) - Mathf.Clamp(stateTime, 0, .25f);
                        enemy.Move(enemy.Root.forward * (travelTime * 6));
                    }
                    effects.UpdateTelegraph(enemy.Root.position, enemy.Root.forward);
                    if (stateTime <= 0) ResolveBossContact();
                    break;

                case BossState.Recovery:
                    float phase = 1 - Mathf.Clamp01(stateTime / bossRecoveryDuration);
                    swing = -Mathf.Clamp01(stateTime);
                    enemy.SetAction(BossAction(), Mathf.Lerp(.48f, 1, phase));
                    bladeActive = phase < .2f;
                    if (stateTime <= 0)
                    {
                        moveIndex = (moveIndex + 1) % 3;
                        state = BossState.Approach;
                    }
                    break;
            }
            enemy.Pose(stride, swing, 0, 0, 0, dt);
            effects.SetBladeWindow(true, bladeActive && !rules.Dead, StrikeKind());
        }

        void ResolveBossContact()
        {
            state = BossState.Recovery;
            stateTime = bossRecoveryDuration = moveIndex == 2 ? 1.55f : .93f;
            effects.ClearTelegraph();
            Audio.Play(moveIndex == 2 ? DuelCue.EnemyHeavy : moveIndex == 1 ? DuelCue.EnemyThrust : DuelCue.EnemySlash, enemy.Root.position);
            if (DodgeInvulnerable || !InSector(enemy, hero, Ranges[moveIndex], BossHalfAngle)) return;

            Vector3 incoming = enemy.Root.position - hero.Root.position;
            bool facingAttack = Vector3.Dot(hero.Root.forward, incoming.normalized) > .1f;
            if (guard && facingAttack && moveIndex != 2)
            {
                bool parry = guardAge <= .2f;
                Signal(parry ? "弹" : "格", parry ? DuelCue.PerfectParry : DuelCue.BladeClash, hero.Root.position);
                effects.PlayContact(BladeContactPoint(enemy, hero), -enemy.Root.forward, parry ? WuxiaContactKind.Parry : WuxiaContactKind.Guard);
                if (parry)
                {
                    hero.Parry();
                    enemy.Flinch();
                    stateTime = bossRecoveryDuration = 2.05f;
                }
                return;
            }

            hero.Flinch();
            rules.Hurt(moveIndex == 2 ? 4 : 2);
            attackTime = bufferedAttackTime = 0;
            staggerTime = .22f;
            bool guardBroken = guard && moveIndex == 2;
            guard = false;
            Signal(guardBroken ? "破" : "伤", guardBroken ? DuelCue.GuardBreak : DuelCue.Hurt, hero.Root.position);
            effects.PlayContact(ContactPoint(enemy, hero), enemy.Root.forward, guardBroken ? WuxiaContactKind.GuardBreak : WuxiaContactKind.Hurt);
            Audio.SetLowHealth(rules.Health <= 3 && !rules.Dead);
            if (rules.Dead) FinishDuel(false);
        }

        void FinishDuel(bool won)
        {
            effects.ClearTelegraph();
            effects.SetBladeWindow(false, false);
            effects.SetBladeWindow(true, false);
            effects.PlayDeath((won ? enemy : hero).Root.position);
            Audio.EndDuel(won);
        }

        DuelAction BossAction() => moveIndex == 2 ? DuelAction.Heavy : moveIndex == 1 ? DuelAction.Thrust : DuelAction.Light;
        WuxiaStrikeKind StrikeKind() => moveIndex == 2 ? WuxiaStrikeKind.Heavy : moveIndex == 1 ? WuxiaStrikeKind.Thrust : WuxiaStrikeKind.Light;

        void Footstep(DuelFighter fighter, Vector3 before, ref float distance)
        {
            distance += Vector3.Distance(before, fighter.Root.position);
            if (distance < .78f) return;
            distance %= .78f;
            bool water = DuelArt.IsWaterAt(fighter.Root.position);
            Audio.Play(water ? DuelCue.StepWater : DuelCue.StepStone, fighter.Root.position);
            effects.PlayStep(fighter.Root.position);
        }

        void Signal(string message, DuelCue cue, Vector3 position)
        {
            feedback = message;
            feedbackTime = .47f;
            Audio.Play(cue, position);
        }

        void OnDisable()
        {
            input?.Disable();
            Time.timeScale = 1;
        }

        void OnDestroy() { input?.Dispose(); }
    }
}
