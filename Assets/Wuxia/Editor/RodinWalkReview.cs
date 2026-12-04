using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    // Measures the unchanged retargeted take; it does not generate or rewrite animation curves.
    public static class RodinWalkReview
    {
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        // Historical rejected Humanoid/Stop experiment; no public menu.
        public static void InspectStopAlignment()
        {
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/WalkingReview");
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var text = new StringBuilder("Temporary source-setting comparison only; no animation assets changed.\n");
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var actions = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
            object idle = Enum.Parse(actions, "Idle"), walk = Enum.Parse(actions, "Walk");
            try
            {
                foreach (string role in new[] { "Hero", "Boss" })
                {
                    var actor = new GameObject(role + " stop alignment"); SceneManager.MoveGameObjectToScene(actor, scene);
                    var visual = actor.AddComponent(type);
                    type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role), actor.transform });
                    var animator = actor.GetComponentInChildren<Animator>();
                    var left = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                    var right = animator.GetBoneTransform(HumanBodyBones.RightToes);
                    var original = Resources.Load<AnimationClip>("Wuxia/Rodin/Animations/Idle");
                    var extracted = Object.Instantiate(original);
                    var settings = AnimationUtility.GetAnimationClipSettings(extracted);
                    settings.keepOriginalPositionXZ = false; settings.loopBlendPositionXZ = false;
                    AnimationUtility.SetAnimationClipSettings(extracted, settings);
                    foreach (bool extract in new[] { false, true })
                    {
                        type.GetMethod("SetReviewClip", Internal).Invoke(visual, new[] { idle, (object)(extract ? extracted : original) });
                        type.GetMethod("SamplePose", Internal).Invoke(visual, new[] { idle, (object)0f });
                        var idleLeft = left.position; var idleRight = right.position;
                        text.AppendLine($"{role} {(extract ? "COM-extracted" : "original")} Idle L={idleLeft.ToString("F5")} R={idleRight.ToString("F5")}");
                        float bestError = float.PositiveInfinity, bestPhase = 0; Vector3 bestLeft = default, bestRight = default;
                        for (int i = 0; i < 120; i++)
                        {
                            float phase = i / 120f;
                            type.GetMethod("SamplePose", Internal).Invoke(visual, new[] { walk, (object)phase });
                            var dl = left.position - idleLeft; var dr = right.position - idleRight;
                            float error = dl.x * dl.x + dl.z * dl.z + dr.x * dr.x + dr.z * dr.z;
                            if (error >= bestError) continue;
                            bestError = error; bestPhase = phase; bestLeft = left.position; bestRight = right.position;
                        }
                        text.AppendLine($"  closest original Walk phase={bestPhase:F6} squaredXZError={bestError:F6} L={bestLeft.ToString("F5")} R={bestRight.ToString("F5")}");
                    }
                    Object.DestroyImmediate(extracted); Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Path.Combine(folder, "StopAlignment.txt"), text.ToString());
                Debug.Log("RODIN STOP ALIGNMENT\n" + text);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // Historical rejected Humanoid/Stop experiment; no public menu.
        public static void Inspect()
        {
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/WalkingReview");
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var report = new StringBuilder();
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var action = Enum.Parse(typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction"), "Walk");
            var clip = Resources.Load<AnimationClip>("Wuxia/Rodin/Animations/Walk");
            report.AppendLine("Original Rodin human_000089; no source curve changes.");
            report.AppendLine($"length={clip.length:R}, averageSpeed={clip.averageSpeed.ToString("F6")}");
            try
            {
                foreach (string role in new[] { "Hero", "Boss" })
                {
                    var actor = new GameObject(role + " walk stride review");
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    var visual = actor.AddComponent(type);
                    type.GetMethod("Initialize", Internal).Invoke(visual, new object[]
                        { Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role), actor.transform });
                    var animator = actor.GetComponentInChildren<Animator>();
                    foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                    var bones = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                        HumanBodyBones.LeftToes, HumanBodyBones.RightToes };
                    var trace = new Vector3[bones.Length][];
                    for (int b = 0; b < bones.Length; b++) trace[b] = new Vector3[121];
                    var csv = new StringBuilder("phase,bone,x,y,z,skin_center_x,skin_center_y,skin_center_z,shoe_min_y\n");
                    for (int i = 0; i <= 120; i++)
                    {
                        float phase = i / 120f;
                        type.GetMethod("SamplePose", Internal).Invoke(visual, new[] { action, (object)phase });
                        float leftSole = ShoeBottom(actor, animator.GetBoneTransform(HumanBodyBones.LeftFoot));
                        float rightSole = ShoeBottom(actor, animator.GetBoneTransform(HumanBodyBones.RightFoot));
                        for (int b = 0; b < bones.Length; b++)
                        {
                            var bone = animator.GetBoneTransform(bones[b]);
                            if (!bone) continue;
                            trace[b][i] = actor.transform.InverseTransformPoint(bone.position);
                            var p = trace[b][i];
                            object[] centerArgs = { bone, Vector3.zero };
                            bool centerFound = (bool)type.GetMethod("TrySkinBoneCenter", Internal).Invoke(visual, centerArgs);
                            var center = centerFound ? actor.transform.InverseTransformPoint((Vector3)centerArgs[1]) : p;
                            csv.AppendFormat(CultureInfo.InvariantCulture, "{0:F6},{1},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6},{8:F6}\n", phase, bones[b], p.x, p.y, p.z, center.x, center.y, center.z, b % 2 == 0 ? leftSole : rightSole);
                        }
                    }
                    report.AppendLine($"{role}: humanScale={animator.humanScale:R}, parentScale={animator.transform.lossyScale.ToString("F6")}");
                    for (int b = 0; b < bones.Length; b++)
                    {
                        if (!animator.GetBoneTransform(bones[b])) continue;
                        var points = trace[b];
                        float low = points.Min(p => p.y);
                        var distances = Enumerable.Range(1, 119).Where(i => points[i - 1].y < low + .035f && points[i + 1].y < low + .035f)
                            .Select(i => -(points[i + 1].z - points[i - 1].z) * 60).Where(v => Mathf.Abs(v) > .3f && Mathf.Abs(v) < 3).OrderBy(v => v).ToArray();
                        report.AppendLine($"  {bones[b]}: minY={low:F6}, endpointGap={Vector3.Distance(points[0], points[120]):F6}, " +
                            $"stanceSamples={distances.Length}, medianStride={(distances.Length > 0 ? distances[distances.Length / 2] : 0):F6}");
                    }
                    File.WriteAllText(Path.Combine(folder, role + "_SourceFeet.csv"), csv.ToString());
                    PreviewFacing(scene, actor, type, visual, action, clip, folder, role);
                    Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Path.Combine(folder, "Stride.txt"), report.ToString());
                Debug.Log("RODIN WALK STRIDE\n" + report);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static float ShoeBottom(GameObject actor, Transform foot)
        {
            float bottom = float.PositiveInfinity; var mesh = new Mesh();
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var selected = skin.bones.Select(b => b && (b == foot || b.IsChildOf(foot))).ToArray();
                var weights = skin.sharedMesh.boneWeights; skin.BakeMesh(mesh, false); var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var w = weights[i];
                    float amount = (selected[w.boneIndex0] ? w.weight0 : 0) + (selected[w.boneIndex1] ? w.weight1 : 0) +
                        (selected[w.boneIndex2] ? w.weight2 : 0) + (selected[w.boneIndex3] ? w.weight3 : 0);
                    if (amount < .5f) continue;
                    bottom = Mathf.Min(bottom, (skin.transform.position + skin.transform.rotation * vertices[i]).y - actor.transform.position.y);
                }
            }
            Object.DestroyImmediate(mesh); return bottom;
        }

        static void PreviewFacing(Scene scene, GameObject actor, Type type, Component visual, object action, AnimationClip clip, string folder, string role)
        {
            var cameraGo = new GameObject("Walk facing diagnostic"); SceneManager.MoveGameObjectToScene(cameraGo, scene);
            var camera = cameraGo.AddComponent<Camera>(); camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.16f, .18f, .20f);
            camera.transform.position = new Vector3(0, 1.1f, 4.2f); camera.transform.LookAt(new Vector3(0, .95f, 0));
            camera.fieldOfView = 35;
            var lightGo = new GameObject("Walk facing light"); SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
            lightGo.transform.rotation = Quaternion.Euler(35, -35, 0);
            var target = new RenderTexture(512, 512, 24); camera.targetTexture = target;
            var previous = RenderTexture.active;
            var rotated = Object.Instantiate(clip); RodinAnimationSetup.RotateRootForward(rotated);
            try
            {
                foreach (bool rotate in new[] { false, true })
                {
                    type.GetMethod("SetReviewClip", Internal).Invoke(visual, new[] { action, (object)(rotate ? rotated : clip) });
                    foreach (float phase in new[] { .25f, .75f })
                    {
                        type.GetMethod("SamplePose", Internal).Invoke(visual, new[] { action, (object)phase });
                        camera.Render(); RenderTexture.active = target;
                        var pixels = new Texture2D(512, 512, TextureFormat.RGB24, false);
                        pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
                        File.WriteAllBytes(Path.Combine(folder, role + (rotate ? "_Rotated180_" : "_Current_") + phase.ToString("F2", CultureInfo.InvariantCulture) + ".png"), pixels.EncodeToPNG());
                        Object.DestroyImmediate(pixels);
                    }
                }
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                Object.DestroyImmediate(target); Object.DestroyImmediate(rotated); Object.DestroyImmediate(cameraGo); Object.DestroyImmediate(lightGo);
            }
        }
    }
}
