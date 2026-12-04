using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel
    {
        bool walkingReviewActive;

        [Serializable]
        sealed class WalkingFrame
        {
            public string file, segment;
            public int renderFrame;
            public double realtime;
            public float renderDelta, simulatedDelta, simulationTime, phase, walkWeight, cycleDistance;
            public float actualSpeed, facingError;
            public float stopPhase, stopWeight, stopLandingPhase, stopLandingWeight;
            public bool stopping, stopMirrored;
            public Vector3 input, root, hips, leftFoot, rightFoot, leftToe, rightToe;
        }

        [Serializable]
        sealed class WalkingReport
        {
            public string source, note;
            public int targetFps;
            public float distance, maxFrameDelta, cycleDistance;
            public WalkingFrame[] frames;
        }

        // Explicit opt-in player diagnostic. All movement still goes through AdvanceCombat.
        IEnumerator CaptureWalkingReview()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-wuxiaWalkReview") < 0) yield break;
            reviewOwnsInput = walkingReviewActive = true;
            string folder = Path.Combine(Application.persistentDataPath, "WalkingReview");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.png")) File.Delete(old);
            bool capture = Array.IndexOf(args, "-wuxiaWalkReviewNoFrames") < 0;
            int targetFps = 60;
            int fpsArg = Array.IndexOf(args, "-wuxiaWalkReviewFps");
            if (fpsArg >= 0 && fpsArg + 1 < args.Length && int.TryParse(args[fpsArg + 1], out int parsed))
                targetFps = Mathf.Clamp(parsed, 15, 144);
            int oldFps = Application.targetFrameRate, oldVsync = QualitySettings.vSyncCount;
            Application.targetFrameRate = targetFps; QualitySettings.vSyncCount = 0;
            Screen.SetResolution(960, 540, FullScreenMode.Windowed);
            Restart(); SetPaused(false);
            if (ui) ui.enabled = false;
            Audio.SetVolumes(1, 1, 0, 0, 1);
            // The stationary opponent is a fixture; no controller movement or animation is replaced.
            FreeRhythmCombatController.Teleport(enemy.body, new Vector3(6, 0, 8));
            combatEngaged = false; state = BossState.Recovery; stateTime = 100;
            var hidden = new List<Renderer>();
            var court = transform.Find("临水台");
            if (court) foreach (var renderer in court.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) { renderer.enabled = false; hidden.Add(renderer); }
            foreach (var renderer in enemy.Root.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) { renderer.enabled = false; hidden.Add(renderer); }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Walking review floor";
            floor.transform.position = new Vector3(0, -.025f, 0);
            floor.transform.localScale = new Vector3(1.4f, 1, 1.8f);
            floor.GetComponent<Collider>().enabled = false;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(.32f, .34f, .36f));
            material.SetFloat("_Smoothness", 0);
            floor.GetComponent<Renderer>().sharedMaterial = material;
            var overlay = gameObject.AddComponent<WuxiaWalkingReviewOverlay>();
            var camera = cameraRig.OutputCamera;
            var oldClear = camera.clearFlags; var oldBackground = camera.backgroundColor;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.16f, .18f, .20f);
            cameraRig.SetOrbitAngles(-35, 15);
            var visual = hero.visual.GetComponent<RodinFighterVisual>();
            var animator = hero.visual.GetComponentInChildren<Animator>();
            Vector3 Bone(HumanBodyBones kind) => animator.GetBoneTransform(kind) ? animator.GetBoneTransform(kind).position : Vector3.zero;
            var frames = new List<WalkingFrame>();
            float simulation = 0, distance = 0, maxDelta = 0;
            var segments = new[]
            {
                ("待机", 1.0f, Vector3.zero),
                ("起步 / 直走", 2.4f, Vector3.forward),
                ("松键 / 停步", .8f, Vector3.zero),
                ("再次起步", 1.1f, Vector3.forward),
                ("左转 90°", 1.5f, Vector3.left),
                ("右向输入 / 转身", 2.5f, Vector3.right),
                ("停步", .8f, Vector3.zero),
                ("后向输入 / 转身行走", 2.1f, Vector3.back),
                ("前向输入 / 反转", 1.1f, Vector3.forward),
                ("短起停 A", .32f, Vector3.zero),
                ("短起停 B", .45f, Vector3.left),
                ("最终停步", 1.2f, Vector3.zero)
            };
            try
            {
                yield return null;
                foreach (var segment in segments)
                {
                    float elapsed = 0;
                    while (elapsed < segment.Item2)
                    {
                        float renderDelta = Time.deltaTime;
                        float dt = Mathf.Min(renderDelta, .1f);
                        var before = hero.Root.position;
                        AdvanceCombat(dt, segment.Item3, false, false, false, false);
                        simulation += dt; elapsed += dt;
                        float moved = Vector3.Distance(before, hero.Root.position);
                        distance += moved; maxDelta = Mathf.Max(maxDelta, renderDelta);
                        overlay.title = "Rodin 原始 Walking / " + segment.Item1;
                        overlay.detail = $"位移速度 {moved / Mathf.Max(dt, .0001f):F2} m/s   步相 {visual.WalkingPhase:F3}   收步 {visual.StopPhase:F3} / {visual.StopWeight:F2}";
                        overlay.footer = $"原 Walking 连续收步 ≤0.30秒/0.27米；必要时原片接地姿态融合 / {renderDelta * 1000:F1}ms";
                        yield return new WaitForEndOfFrame();
                        var frame = new WalkingFrame
                        {
                            file = "frame_" + frames.Count.ToString("D5") + ".png", segment = segment.Item1,
                            renderFrame = Time.frameCount, realtime = Time.realtimeSinceStartupAsDouble,
                            renderDelta = renderDelta, simulatedDelta = dt, simulationTime = simulation,
                            phase = visual.WalkingPhase, walkWeight = visual.WalkingWeight,
                            cycleDistance = visual.WalkingCycleDistance, actualSpeed = moved / Mathf.Max(dt, .0001f),
                            stopping = visual.Stopping, stopPhase = visual.StopPhase, stopWeight = visual.StopWeight,
                            stopLandingPhase = visual.StopLandingPhase, stopLandingWeight = visual.StopLandingWeight,
                            stopMirrored = visual.StopMirrored,
                            facingError = segment.Item3.sqrMagnitude > .01f ? Vector3.Angle(hero.Root.forward, segment.Item3) : 0,
                            input = segment.Item3, root = hero.Root.position, hips = Bone(HumanBodyBones.Hips),
                            leftFoot = Bone(HumanBodyBones.LeftFoot), rightFoot = Bone(HumanBodyBones.RightFoot),
                            leftToe = Bone(HumanBodyBones.LeftToes), rightToe = Bone(HumanBodyBones.RightToes)
                        };
                        if (capture) CaptureWalkingFrame(Path.Combine(folder, frame.file));
                        frames.Add(frame);
                        yield return null;
                    }
                }
                var report = new WalkingReport
                {
                    source = "Rodin human_000089 Walking（固定反向采样 + 根位移提取；连续原片有界收步，必要时标准镜像原片接地帧融合）/ human_000093 Standing idle（原向上身）",
                    note = "Actual AdvanceCombat and manual input vectors; 120 Hz simulation subdivision. Original source curves unchanged; fixed reverse source-time sampling calibrated from these target rigs' planted-shoe trajectory. " +
                        "Back input turns the fighter to walk in that direction; no fabricated backpedal clip. Foot positions are world-space landmarks, not assumed contact locks. " +
                        "Stopping continues original Walking with monotonic deceleration, capped at .30 seconds and .27 metres through CharacterController. " +
                        "Measured shoe minima select a reachable original landing frame; otherwise the nearest low-shoe original/mirrored Walk pose is blended within that same budget. " +
                        "The original 093 upper body continues. Resume matches the visible original walking pose; combat interrupts the stop layer. " +
                        "All release-to-rest foot displacement must be reviewed; the bounded fallback can retain retargeting foot slide and is not a zero-slip claim. " +
                        "PNG capture cost is included in subsequent real frame deltas. No synthetic audio track is created.",
                    targetFps = targetFps, distance = distance, maxFrameDelta = maxDelta,
                    cycleDistance = visual.WalkingCycleDistance, frames = frames.ToArray()
                };
                File.WriteAllText(Path.Combine(folder, "Report.json"), JsonUtility.ToJson(report, true));
                WriteWalkingTrace(folder, frames, capture);
            }
            finally
            {
                foreach (var renderer in hidden) if (renderer) renderer.enabled = true;
                Destroy(floor); Destroy(material); Destroy(overlay);
                camera.clearFlags = oldClear; camera.backgroundColor = oldBackground;
                Application.targetFrameRate = oldFps; QualitySettings.vSyncCount = oldVsync;
                Audio.SetVolumes(volumes.master, volumes.effects, volumes.music, volumes.ambience, volumes.ui);
                if (ui) { ui.enabled = true; ui.ShowPause(); }
                SetPaused(true);
                reviewOwnsInput = walkingReviewActive = false;
            }
            Debug.Log("WUXIA_WALK_REVIEW_COMPLETE " + folder + " frames=" + frames.Count);
            if (Array.IndexOf(args, "-wuxiaWalkReviewExit") >= 0) Application.Quit();
        }

        static void CaptureWalkingFrame(string path)
        {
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
            File.WriteAllBytes(path, pixels.EncodeToPNG()); Destroy(pixels);
        }

        static void WriteWalkingTrace(string folder, List<WalkingFrame> frames, bool capture)
        {
            var csv = new StringBuilder("render_frame,segment,realtime,render_dt,simulation_dt,simulation_time,speed,phase,walk_weight,cycle_distance,facing_error,root_x,root_z,hips_x,hips_z,left_x,left_y,left_z,right_x,right_y,right_z,left_toe_x,left_toe_y,left_toe_z,right_toe_x,right_toe_y,right_toe_z,stopping,stop_phase,stop_weight,stop_landing_phase,stop_landing_weight,stop_mirrored\n");
            var concat = new StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                csv.Append(f.renderFrame).Append(',').Append(f.segment);
                foreach (double value in new double[] { f.realtime, f.renderDelta, f.simulatedDelta, f.simulationTime, f.actualSpeed,
                    f.phase, f.walkWeight, f.cycleDistance, f.facingError, f.root.x, f.root.z, f.hips.x, f.hips.z,
                    f.leftFoot.x, f.leftFoot.y, f.leftFoot.z, f.rightFoot.x, f.rightFoot.y, f.rightFoot.z,
                    f.leftToe.x, f.leftToe.y, f.leftToe.z, f.rightToe.x, f.rightToe.y, f.rightToe.z,
                    f.stopping ? 1 : 0, f.stopPhase, f.stopWeight, f.stopLandingPhase, f.stopLandingWeight, f.stopMirrored ? 1 : 0 })
                    csv.Append(',').Append(value.ToString("F6", CultureInfo.InvariantCulture));
                csv.Append('\n');
                double duration = i + 1 < frames.Count ? frames[i + 1].realtime - f.realtime : f.renderDelta;
                if (capture) concat.Append("file '").Append(f.file).Append("'\nduration ")
                    .Append(duration.ToString("F9", CultureInfo.InvariantCulture)).Append('\n');
            }
            File.WriteAllText(Path.Combine(folder, "Frames.csv"), csv.ToString());
            if (capture && frames.Count > 0)
            {
                concat.Append("file '").Append(frames[frames.Count - 1].file).Append("'\n");
                File.WriteAllText(Path.Combine(folder, "frames.ffconcat"), concat.ToString());
            }
        }
    }

    sealed class WuxiaWalkingReviewOverlay : MonoBehaviour
    {
        internal string title, detail, footer;
        GUIStyle text;
        void OnGUI()
        {
            if (text == null) text = new GUIStyle(GUI.skin.label)
            {
                font = Resources.Load<Font>("Wuxia/UI/Zhaoye/NotoSansSC-Regular"), fontSize = 18,
                normal = { textColor = Color.white }, wordWrap = true
            };
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 960f, Screen.height / 540f, 1));
            GUI.Box(new Rect(12, 10, 936, 83), GUIContent.none);
            GUI.Label(new Rect(24, 18, 915, 30), title, text);
            GUI.Label(new Rect(24, 49, 915, 30), detail, text);
            GUI.Box(new Rect(12, 484, 936, 44), GUIContent.none);
            GUI.Label(new Rect(24, 491, 915, 32), footer, text);
            GUI.matrix = previous;
        }
    }
}
