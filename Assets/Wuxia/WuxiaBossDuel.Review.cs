using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel
    {
        bool reviewOwnsInput;
        const double ReviewBeatSeconds = .5; // A silent reference clock, never passed to combat rules.
        string reviewFolder, reviewTitle, reviewDetail;
        double reviewClockStart;
        float reviewSimulationTime;
        ReviewSample reviewSample;
        readonly List<ReviewSample> reviewSamples = new();
        readonly List<ReviewFrameStamp> reviewFrames = new();
        readonly List<string> reviewFailures = new();
        RodinFighterVisual reviewEnemyVisual;
        static readonly FieldInfo ReviewAnimationClock = typeof(RodinFighterVisual).GetField("animationClock", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo ReviewHurtUntil = typeof(RodinFighterVisual).GetField("hurtUntil", BindingFlags.Instance | BindingFlags.NonPublic);
        GUIStyle reviewText;

        [Serializable]
        sealed class ReviewSample
        {
            public string name, attack, bossStateAtHit, defenseFeedback;
            public float requestedReferencePhase, actualReferencePhase, attackDuration, attackBusyDuration;
            public float contactSimulationTime, visualFlinchDuration, playerStaggerAtHit, bossStateRemainingAtHit;
            public float bossRecoveryDurationAtContact, counterWalkDistance, counterStartDistance, counterHitDistance;
            public int damage, playerDamage;
            public bool contactObserved, attackCompleted, bossContactObserved, dodgingAtBossContact, counterHitDuringRecovery;
        }

        [Serializable]
        sealed class ReviewFrameStamp
        {
            public string file;
            public double monotonicSeconds, dspTime;
            public float simulationTime;
        }

        [Serializable]
        sealed class ReviewReport
        {
            public bool passed;
            public string unity, graphicsDevice, note;
            public float musicVolume, effectsVolume, referenceBpm;
            public int width, height, audioSampleRate, audioChannels, audioBlocks;
            public long audioSamples;
            public float audioPeak;
            public double firstAudioDspTime, firstVideoDspTime, audioToFirstVideoSeconds, videoDuration;
            public ReviewSample[] samples;
            public ReviewFrameStamp[] frames;
            public string[] failures;
        }

        // Explicit standalone diagnostic only. Normal gameplay never starts this coroutine.
        IEnumerator CaptureCombatReview()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCombatReview") < 0) yield break;
            reviewOwnsInput = true;
            reviewSamples.Clear(); reviewFrames.Clear(); reviewFailures.Clear();
            reviewSimulationTime = 0;
            reviewFolder = Path.Combine(Application.persistentDataPath, "CombatReview");
            Directory.CreateDirectory(reviewFolder);
            foreach (string file in Directory.GetFiles(reviewFolder, "frame_*.png")) File.Delete(file);
            reviewTitle = "灰盒战斗验收 / BGM 关闭，真实 SFX 保留";
            reviewDetail = "参考拍仅用于对照，不驱动攻击、伤害或硬直。";
            int originalFps = Application.targetFrameRate, originalVsync = QualitySettings.vSyncCount;
            Application.targetFrameRate = 30; QualitySettings.vSyncCount = 0;
            Screen.SetResolution(960, 540, FullScreenMode.Windowed);
            Restart();
            if (ui) ui.enabled = false;
            Audio.SetVolumes(1, 1, 0, 0, 1);
            SetPaused(false);
            var court = transform.Find("临水台");
            var hidden = new List<Renderer>();
            if (court) foreach (var renderer in court.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) { hidden.Add(renderer); renderer.enabled = false; }
            var grading = new List<UnityEngine.Rendering.Volume>();
            if (court) foreach (var volume in court.GetComponentsInChildren<UnityEngine.Rendering.Volume>())
                if (volume.enabled) { grading.Add(volume); volume.enabled = false; }
            bool previousFog = RenderSettings.fog;
            RenderSettings.fog = false;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Combat review grey floor";
            floor.transform.position = new Vector3(0, -.025f, 0);
            floor.transform.localScale = new Vector3(1.4f, 1, 1.8f);
            floor.GetComponent<Collider>().enabled = false;
            var floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMaterial.SetColor("_BaseColor", new Color(.32f, .34f, .36f));
            floorMaterial.SetFloat("_Smoothness", .05f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            Camera camera = cameraRig.OutputCamera;
            var oldClear = camera.clearFlags; var oldBackground = camera.backgroundColor;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.19f, .21f, .23f);
            AudioListener listener = null;
            foreach (var candidate in FindObjectsByType<AudioListener>())
                if (candidate.enabled && candidate.gameObject.activeInHierarchy) { listener = candidate; break; }
            var recorder = listener ? listener.gameObject.AddComponent<WuxiaReviewAudioCapture>() : null;
            if (!recorder) reviewFailures.Add("No AudioListener available: real mixed audio cannot be captured.");
            reviewEnemyVisual = enemy.Root.GetComponentInChildren<RodinFighterVisual>();
            reviewClockStart = Time.realtimeSinceStartupAsDouble;
            if (recorder) recorder.Begin(AudioSettings.outputSampleRate);
            try
            {
                // Let the requested screen size and audio filter enter their normal frame cycles.
                ReviewPlace(6.5f, 0, false);
                yield return ReviewHold(2.0f);
                foreach (bool strong in new[] { false, true })
                    foreach (float phase in new[] { 0f, .25f, .5f, .75f })
                        yield return ReviewAttack(strong, phase);
                yield return ReviewDefense(0, false);
                yield return ReviewDefense(1, true);
                yield return ReviewDefense(2, true);
                reviewSample = null;
                ReviewCheckPhaseInvariance();
                reviewTitle = "验收结束 / 真实规则测量已保存";
                reviewDetail = "轻/重各四个参考相位；普通过挡；闪避突进/下劈砸地后正常走近反击。";
                ReviewPlace(6.5f, 0, false);
                yield return ReviewHold(2.0f);
            }
            finally
            {
                if (recorder) recorder.Finish(Path.Combine(reviewFolder, "MixedSFX.wav"));
                if (!recorder || recorder.BlockCount == 0 || recorder.Peak < .00001f)
                    reviewFailures.Add("AudioListener filter captured no audible samples. No substitute audio was generated.");
                if (recorder && recorder.FormatChanged) reviewFailures.Add("Audio channel count changed during recording.");
                ReviewWriteReport(recorder);
                if (recorder) Destroy(recorder);
                foreach (var renderer in hidden) if (renderer) renderer.enabled = true;
                foreach (var volume in grading) if (volume) volume.enabled = true;
                Destroy(floor); Destroy(floorMaterial);
                RenderSettings.fog = previousFog;
                camera.clearFlags = oldClear; camera.backgroundColor = oldBackground;
                Application.targetFrameRate = originalFps; QualitySettings.vSyncCount = originalVsync;
                Audio.SetVolumes(volumes.master, volumes.effects, volumes.music, volumes.ambience, volumes.ui);
                if (ui) { ui.enabled = true; ui.ShowPause(); }
                reviewOwnsInput = false;
            }
            Debug.Log("WUXIA_COMBAT_REVIEW_COMPLETE passed=" + (reviewFailures.Count == 0) + " " + reviewFolder);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wuxiaCombatReviewExit") >= 0)
                Application.Quit(reviewFailures.Count == 0 ? 0 : 2);
        }

        void ReviewPlace(float distance, int bossMove, bool active)
        {
            // Fixture placement is allowed only at the beginning of a labelled segment.
            ResetDuel();
            FreeRhythmCombatController.Teleport(hero.body, new Vector3(0, 0, -2));
            FreeRhythmCombatController.Teleport(enemy.body, new Vector3(0, 0, -2 + distance));
            hero.Root.rotation = Quaternion.identity;
            enemy.Root.rotation = Quaternion.Euler(0, 180, 0);
            moveIndex = bossMove;
            if (active) BeginEncounter();
            else if (distance < EncounterDistance)
            {
                BeginEncounter();
                // Isolate the player-attack comparison from incoming attacks. No hit rule is changed.
                state = BossState.Recovery; stateTime = bossRecoveryDuration = 100;
            }
            Physics.SyncTransforms();
            cameraRig.SetOrbitAngles(-10, 13);
            cameraRig.OutputCamera.clearFlags = CameraClearFlags.SolidColor;
            cameraRig.OutputCamera.backgroundColor = new Color(.19f, .21f, .23f);
        }

        IEnumerator ReviewAttack(bool strong, float targetPhase)
        {
            ReviewPlace(1.55f, 0, false);
            reviewSample = null;
            reviewTitle = (strong ? "重击" : "轻击") + " / 参考相位 " + targetPhase.ToString("0.00", CultureInfo.InvariantCulture);
            reviewDetail = "固定初始距离；参考时钟不传入战斗规则。等待指定参考相位出招。";
            yield return ReviewHold(.45f);
            double elapsed = Time.realtimeSinceStartupAsDouble - reviewClockStart;
            double trigger = (Math.Floor(elapsed / ReviewBeatSeconds) + 1 + targetPhase) * ReviewBeatSeconds;
            while (Time.realtimeSinceStartupAsDouble - reviewClockStart < trigger)
                yield return ReviewFrame(Vector3.zero);
            var sample = new ReviewSample
            {
                name = (strong ? "Heavy" : "Light") + "_" + targetPhase.ToString("0.00", CultureInfo.InvariantCulture),
                attack = strong ? "Heavy" : "Light", requestedReferencePhase = targetPhase,
                actualReferencePhase = (float)((Time.realtimeSinceStartupAsDouble - reviewClockStart) / ReviewBeatSeconds % 1)
            };
            reviewSamples.Add(sample); reviewSample = sample;
            float started = reviewSimulationTime;
            yield return ReviewFrame(Vector3.zero, light: !strong, strong: strong);
            sample.attackDuration = attackLength;
            while (attackTime > 0 && reviewSimulationTime - started < 2)
                yield return ReviewFrame(Vector3.zero);
            sample.attackCompleted = attackTime <= 0;
            if (!sample.contactObserved || sample.damage <= 0) reviewFailures.Add(sample.name + " did not damage the real boss health.");
            reviewDetail = $"实际伤害 {sample.damage}；出招锁定 {sample.attackBusyDuration:F3}s；视觉受击 {sample.visualFlinchDuration:F3}s";
            yield return ReviewHold(.9f);
            reviewSample = null;
        }

        IEnumerator ReviewDefense(int bossMove, bool dodgeAttack)
        {
            float initialDistance = bossMove == 1 ? 3.0f : 1.6f;
            ReviewPlace(initialDistance, bossMove, true);
            var sample = new ReviewSample { name = dodgeAttack ? (bossMove == 1 ? "Dodge_Thrust_Counter" : "Dodge_BossSlam_Counter") : "Normal_Guard_Counter", attack = "Light" };
            reviewSamples.Add(sample); reviewSample = sample;
            reviewTitle = dodgeAttack ? (bossMove == 1 ? "闪避 Boss 突进 → 走近反击" : "闪避 Boss 下劈砸地 → 走近反击") : "普通过挡（提前举剑，非弹反）→ 反击";
            reviewDetail = "真实蓄力、接触和恢复；只在片段开始布场，随后不瞬移。";
            bool dodged = false;
            float deadline = reviewSimulationTime + 5;
            while (!sample.bossContactObserved && reviewSimulationTime < deadline)
            {
                bool triggerDodge = dodgeAttack && !dodged && state == BossState.Windup && stateTime <= .25f;
                Vector3 motion = triggerDodge ? new Vector3(1, 0, .35f).normalized : Vector3.zero;
                if (triggerDodge) dodged = true;
                yield return ReviewFrame(motion, dodge: triggerDodge, block: !dodgeAttack);
            }
            if (!sample.bossContactObserved) reviewFailures.Add(sample.name + " never reached real ResolveBossContact.");
            if (sample.playerDamage != 0) reviewFailures.Add(sample.name + " defense failed: player lost " + sample.playerDamage);
            if (!dodgeAttack && sample.defenseFeedback != "格") reviewFailures.Add(sample.name + " was not an ordinary guard.");
            while (dodgeTime > 0 && reviewSimulationTime < deadline) yield return ReviewFrame(Vector3.zero);
            sample.counterStartDistance = Vector3.Distance(hero.Root.position, enemy.Root.position);
            // Move with the same player-input vector/speed until the normal light attack can reach.
            while (Vector3.Distance(hero.Root.position, enemy.Root.position) > 1.82f && state == BossState.Recovery && reviewSimulationTime < deadline)
            {
                Vector3 before = hero.Root.position;
                yield return ReviewFrame((enemy.Root.position - hero.Root.position).normalized);
                sample.counterWalkDistance += Vector3.Distance(before, hero.Root.position);
            }
            reviewDetail = $"恢复窗口 {sample.bossRecoveryDurationAtContact:F2}s；正常步行接近 {sample.counterWalkDistance:F2}m，按轻击反击。";
            yield return ReviewFrame(Vector3.zero, light: true);
            sample.attackDuration = attackLength;
            while (attackTime > 0 && reviewSimulationTime < deadline) yield return ReviewFrame(Vector3.zero);
            if (sample.damage <= 0 || !sample.counterHitDuringRecovery)
                reviewFailures.Add(sample.name + " counter did not reduce boss HP during its actual recovery.");
            if (dodgeAttack && sample.counterWalkDistance <= .05f)
                reviewFailures.Add(sample.name + " did not demonstrate walking back into range.");
            reviewDetail = $"反击实际扣血 {sample.damage}；命中距离 {sample.counterHitDistance:F2}m；恢复内命中 {sample.counterHitDuringRecovery}";
            yield return ReviewHold(.9f);
            reviewSample = null;
        }

        IEnumerator ReviewHold(float seconds)
        {
            float until = reviewSimulationTime + seconds;
            while (reviewSimulationTime < until) yield return ReviewFrame(Vector3.zero);
        }

        IEnumerator ReviewFrame(Vector3 movement, bool dodge = false, bool light = false, bool strong = false, bool block = false)
        {
            // Real render delta, split only for observation at the existing combat simulation granularity.
            // Every state transition and every damage decision remains in AdvanceCombat.
            float remaining = Time.deltaTime;
            while (remaining > .00001f)
            {
                float dt = Mathf.Min(remaining, SimulationStep);
                remaining -= dt;
                int oldBossHp = bossHP, oldPlayerHp = rules.Health;
                BossState oldState = state;
                float oldAttack = attackTime;
                float oldAnimationClock = (float)ReviewAnimationClock.GetValue(reviewEnemyVisual);
                AdvanceCombat(dt, movement, dodge, light, strong, block);
                reviewSimulationTime += dt;
                if (reviewSample != null)
                {
                    var sample = reviewSample;
                    if (oldBossHp > bossHP)
                    {
                        sample.damage += oldBossHp - bossHP; sample.contactObserved = true;
                        sample.contactSimulationTime = reviewSimulationTime;
                        sample.visualFlinchDuration = (float)ReviewHurtUntil.GetValue(reviewEnemyVisual) - oldAnimationClock;
                        sample.playerStaggerAtHit = staggerTime;
                        sample.bossStateAtHit = state.ToString(); sample.bossStateRemainingAtHit = stateTime;
                        sample.counterHitDistance = Vector3.Distance(hero.Root.position, enemy.Root.position);
                        sample.counterHitDuringRecovery = sample.bossContactObserved && state == BossState.Recovery && stateTime > 0;
                    }
                    sample.playerDamage += oldPlayerHp - rules.Health;
                    if (attackTime > 0 || oldAttack > 0) sample.attackBusyDuration += dt;
                    if (oldState == BossState.Windup && state == BossState.Recovery)
                    {
                        sample.bossContactObserved = true; sample.dodgingAtBossContact = DodgeInvulnerable;
                        sample.bossRecoveryDurationAtContact = bossRecoveryDuration;
                        sample.defenseFeedback = feedback;
                    }
                }
                dodge = light = strong = false;
            }
            Vector3 toward = enemy.Root.position - hero.Root.position;
            if (toward.sqrMagnitude > .001f)
                cameraYaw = Mathf.SmoothDampAngle(cameraYaw, Quaternion.LookRotation(toward).eulerAngles.y - 10,
                    ref cameraYawVelocity, .16f, 200, Time.deltaTime);
            cameraRig.SetOrbitAngles(cameraYaw, 13);
            yield return new WaitForEndOfFrame();
            ReviewCaptureFrame();
            yield return null;
        }

        void ReviewCaptureFrame()
        {
            string file = "frame_" + reviewFrames.Count.ToString("D5") + ".png";
            var stamp = new ReviewFrameStamp { file = file, monotonicSeconds = Time.realtimeSinceStartupAsDouble, dspTime = AudioSettings.dspTime, simulationTime = reviewSimulationTime };
            var pixels = ScreenCapture.CaptureScreenshotAsTexture();
            if (pixels.width != 960 || pixels.height != 540)
            {
                var temporary = RenderTexture.GetTemporary(960, 540, 0, RenderTextureFormat.ARGB32);
                var previous = RenderTexture.active;
                Graphics.Blit(pixels, temporary); RenderTexture.active = temporary;
                var resized = new Texture2D(960, 540, TextureFormat.RGB24, false);
                resized.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); resized.Apply();
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(temporary);
                Destroy(pixels); pixels = resized;
            }
            File.WriteAllBytes(Path.Combine(reviewFolder, file), pixels.EncodeToPNG());
            Destroy(pixels); reviewFrames.Add(stamp);
        }

        void ReviewCheckPhaseInvariance()
        {
            foreach (string kind in new[] { "Light", "Heavy" })
            {
                ReviewSample first = null;
                foreach (var sample in reviewSamples)
                {
                    if (!sample.name.StartsWith(kind + "_", StringComparison.Ordinal)) continue;
                    if (Mathf.Abs(Mathf.DeltaAngle(sample.requestedReferencePhase * 360, sample.actualReferencePhase * 360)) > 54)
                        reviewFailures.Add(sample.name + " missed its requested reference phase by more than 0.15 cycles.");
                    if (first == null) first = sample;
                    else if (sample.damage != first.damage || Mathf.Abs(sample.attackDuration - first.attackDuration) > .0001f ||
                        Mathf.Abs(sample.visualFlinchDuration - first.visualFlinchDuration) > .001f ||
                        Mathf.Abs(sample.playerStaggerAtHit - first.playerStaggerAtHit) > .0001f)
                        reviewFailures.Add(kind + " changed damage/action duration/flinch with reference phase.");
                }
            }
        }

        void ReviewWriteReport(WuxiaReviewAudioCapture recorder)
        {
            var concat = new StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < reviewFrames.Count; i++)
            {
                double duration = i + 1 < reviewFrames.Count ? reviewFrames[i + 1].monotonicSeconds - reviewFrames[i].monotonicSeconds : 1.0 / 30;
                concat.Append("file '").Append(reviewFrames[i].file).Append("'\nduration ").Append(duration.ToString("F9", CultureInfo.InvariantCulture)).Append('\n');
            }
            if (reviewFrames.Count > 0) concat.Append("file '").Append(reviewFrames[reviewFrames.Count - 1].file).Append("'\n");
            File.WriteAllText(Path.Combine(reviewFolder, "frames.ffconcat"), concat.ToString());
            var csv = new StringBuilder("sample,requested_phase,actual_phase,damage,attack_duration,attack_busy_observed,visual_flinch_duration,player_stagger,boss_state,boss_remaining,player_damage,boss_recovery,counter_walk_m,counter_hit_distance_m,counter_in_recovery\n");
            foreach (var s in reviewSamples)
                csv.AppendLine(FormattableString.Invariant($"{s.name},{s.requestedReferencePhase:F4},{s.actualReferencePhase:F4},{s.damage},{s.attackDuration:F4},{s.attackBusyDuration:F4},{s.visualFlinchDuration:F4},{s.playerStaggerAtHit:F4},{s.bossStateAtHit},{s.bossStateRemainingAtHit:F4},{s.playerDamage},{s.bossRecoveryDurationAtContact:F4},{s.counterWalkDistance:F4},{s.counterHitDistance:F4},{s.counterHitDuringRecovery}"));
            File.WriteAllText(Path.Combine(reviewFolder, "CombatMeasurements.csv"), csv.ToString());
            double firstVideo = reviewFrames.Count > 0 ? reviewFrames[0].dspTime : 0;
            var report = new ReviewReport
            {
                passed = reviewFailures.Count == 0, unity = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName,
                musicVolume = 0, effectsVolume = 1, referenceBpm = 120, width = 960, height = 540,
                audioSampleRate = recorder ? recorder.SampleRate : 0, audioChannels = recorder ? recorder.Channels : 0,
                audioBlocks = recorder ? recorder.BlockCount : 0, audioSamples = recorder ? recorder.SampleCount : 0,
                audioPeak = recorder ? recorder.Peak : 0, firstAudioDspTime = recorder ? recorder.FirstDspTime : 0,
                firstVideoDspTime = firstVideo, audioToFirstVideoSeconds = recorder ? firstVideo - recorder.FirstDspTime : 0,
                videoDuration = reviewFrames.Count > 1 ? reviewFrames[reviewFrames.Count - 1].monotonicSeconds - reviewFrames[0].monotonicSeconds + 1.0 / 30 : 0,
                samples = reviewSamples.ToArray(), frames = reviewFrames.ToArray(), failures = reviewFailures.ToArray(),
                note = "Every input uses AdvanceCombat with real Time.deltaTime at its existing substep size. The silent 120 BPM clock is observational only. Attack comparisons use a fixed recovery-state target fixture. visualFlinchDuration is read from the real Rodin reaction timer, not an added boss gameplay stun. Boss defense segments use actual Approach/Windup/contact/Recovery and ordinary movement; only segment-start placement teleports. WAV contains unchanged IEEE-float AudioListener mix samples. Positive audioToFirstVideoSeconds means trim that much audio before the first video frame."
            };
            File.WriteAllText(Path.Combine(reviewFolder, "CombatReview.json"), JsonUtility.ToJson(report, true));
        }

        void OnGUI()
        {
            if (!reviewOwnsInput || walkingReviewActive) return;
            if (reviewText == null) reviewText = new GUIStyle(GUI.skin.label)
            {
                font = Resources.Load<Font>("Wuxia/UI/Zhaoye/NotoSansSC-Regular"), fontSize = 17, wordWrap = true,
                normal = { textColor = Color.white }
            };
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 960f, Screen.height / 540f, 1));
            GUI.Box(new Rect(12, 10, 936, 105), GUIContent.none);
            float phase = (float)((Time.realtimeSinceStartupAsDouble - reviewClockStart) / ReviewBeatSeconds % 1);
            GUI.Label(new Rect(24, 18, 915, 30), reviewTitle, reviewText);
            GUI.Label(new Rect(24, 48, 915, 30), $"BGM 0 / SFX 1   参考拍 120 BPM，相位 {phase:F2}（不参与战斗）", reviewText);
            GUI.Label(new Rect(24, 77, 915, 32), reviewDetail, reviewText);
            GUI.Box(new Rect(12, 484, 936, 44), GUIContent.none);
            GUI.Label(new Rect(24, 491, 915, 32), $"玩家 HP {rules.Health}   Boss HP {bossHP}   Boss {state} / {stateTime:F2}s   真实模拟 {reviewSimulationTime:F2}s", reviewText);
            GUI.matrix = previous;
        }
    }

    // Audio-thread callback copies the listener's mixed buffers without modifying playback samples.
    sealed class WuxiaReviewAudioCapture : MonoBehaviour
    {
        readonly object gate = new();
        readonly List<float[]> chunks = new();
        bool recording;
        public int SampleRate { get; private set; }
        public int Channels { get; private set; }
        public int BlockCount { get; private set; }
        public long SampleCount { get; private set; }
        public float Peak { get; private set; }
        public double FirstDspTime { get; private set; }
        public bool FormatChanged { get; private set; }

        public void Begin(int sampleRate)
        {
            lock (gate) { SampleRate = sampleRate; recording = true; }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (gate)
            {
                if (!recording) return;
                if (BlockCount == 0) { Channels = channels; FirstDspTime = AudioSettings.dspTime; }
                if (channels != Channels) { FormatChanged = true; return; }
                var copy = new float[data.Length];
                Array.Copy(data, copy, data.Length);
                chunks.Add(copy); BlockCount++; SampleCount += data.Length;
                foreach (float sample in data) Peak = Math.Max(Peak, Math.Abs(sample));
            }
        }

        public void Finish(string path)
        {
            float[][] completed;
            lock (gate)
            {
                recording = false;
                if (BlockCount == 0) return;
                completed = chunks.ToArray();
                chunks.Clear();
            }
            // File I/O happens after releasing the audio-thread lock.
            using var writer = new BinaryWriter(File.Create(path));
            int bytes = checked((int)SampleCount * sizeof(float));
            writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(bytes + 36);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
            writer.Write((short)3); writer.Write((short)Channels); // IEEE float, unchanged samples.
            writer.Write(SampleRate); writer.Write(SampleRate * Channels * sizeof(float));
            writer.Write((short)(Channels * sizeof(float))); writer.Write((short)32);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(bytes);
            foreach (var chunk in completed) foreach (float value in chunk) writer.Write(value);
        }
    }
}
