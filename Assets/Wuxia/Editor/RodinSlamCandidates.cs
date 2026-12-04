using System;
using System.Collections.Generic;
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
    public static class RodinSlamCandidates
    {
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Standard = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV32/Quaternius_UAL1_Standard.fbx";
        const string Combat = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/KayKit_Medium_Combat.fbx";
        const string Advanced = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/Quaternius_UAL2_Standard.fbx";
        sealed class Mount
        {
            public string name;
            public Quaternion rotation;
            public float low = float.PositiveInfinity, high = float.NegativeInfinity, lowPhase, highPhase, floorPhase = -1;
            public Vector3[] tips = new Vector3[61];
        }

        [MenuItem("AFTERBEAT/Screen Original Boss Slam Candidates")]
        public static void Run() => Screen(false);

        [MenuItem("AFTERBEAT/Review Refined Boss Slam Candidates")]
        public static void ReviewRefined() => Screen(true);

        static void Screen(bool refined)
        {
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/" + (refined ? "BossSlamRefined" : "BossSlamCandidates"));
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var actor = new GameObject("Boss original motion candidates");
            SceneManager.MoveGameObjectToScene(actor, scene);
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var actionType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
            object action = Enum.Parse(actionType, "BossSlam");
            var visual = actor.AddComponent(type);
            type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { Resources.Load<GameObject>("Wuxia/Rodin/Boss/Boss"), actor.transform });
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var animator = actor.GetComponentInChildren<Animator>();
            var grip = (Transform)type.GetProperty("SwordGrip", Internal).GetValue(visual);
            Quaternion originalGrip = grip.localRotation;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var sample = type.GetMethod("SamplePose", Internal);
            var bottom = type.GetMethod("BakedBottom", Internal);
            var cameraGo = new GameObject("Slam candidate camera");
            SceneManager.MoveGameObjectToScene(cameraGo, scene);
            var camera = cameraGo.AddComponent<Camera>();
            camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.15f, .17f, .19f);
            camera.transform.position = new Vector3(3.1f, 2.0f, 4.1f);
            camera.transform.LookAt(new Vector3(0, 1.15f, 0)); camera.fieldOfView = 43;
            var lightGo = new GameObject("Slam candidate light");
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
            light.shadows = LightShadows.Soft; light.transform.rotation = Quaternion.Euler(35, -35, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.005f, 0); floor.transform.localScale = Vector3.one * .5f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(.21f, .23f, .25f)); floor.GetComponent<Renderer>().sharedMaterial = material;
            var target = new RenderTexture(768, 768, 24); camera.targetTexture = target;
            var previous = RenderTexture.active;
            var summary = new StringBuilder("clip,mount,min_tip_y,min_phase,max_tip_y,max_phase,first_downward_near_floor_phase,sole_max_y,max_right_hand_y,max_left_hand_y,max_head_y\n");
            var trajectory = new StringBuilder("clip,mount,phase,tip_x,tip_y,tip_z,sole_y,hand_x,hand_y,hand_z,left_hand_y,head_y\n");
            try
            {
                var candidates = refined ? new[] { (Advanced, "Armature|Sword_Regular_C"), (Standard, "Armature|Sword_Attack") } : new[]
                {
                    (Combat, "Melee_1H_Attack_Chop"), (Combat, "Melee_1H_Attack_Jump_Chop"),
                    (Combat, "Melee_2H_Attack_Chop"), (Combat, "Melee_2H_Attack_Slice"),
                    (Standard, "Armature|Sword_Attack"), (Advanced, "Armature|Sword_Dash"),
                    (Advanced, "Armature|Sword_Heavy_Combo"), (Advanced, "Armature|Sword_Regular_A"),
                    (Advanced, "Armature|Sword_Regular_B"), (Advanced, "Armature|Sword_Regular_C"),
                    (Advanced, "Armature|Sword_Regular_Combo"), (Advanced, "Armature|TreeChopping_Loop")
                };
                foreach (var candidate in candidates)
                {
                    var source = AssetDatabase.LoadAllAssetsAtPath(candidate.Item1).OfType<AnimationClip>().First(c => c.name == candidate.Item2);
                    var copy = Object.Instantiate(source);
                    if (candidate.Item1 != Combat) RodinAnimationSetup.RotateRootForward(copy);
                    type.GetMethod("SetReviewClip", Internal).Invoke(visual, new[] { action, copy });
                    var mounts = refined ? new[]
                    {
                        new Mount { name = "ZMinus45", rotation = Quaternion.Euler(0, 0, -45) },
                        new Mount { name = "FixedForwardAxis", rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(.4829629f, .1294095f, .8660254f)) }
                    } : new[]
                    {
                        new Mount { name = "Current", rotation = Quaternion.identity },
                        new Mount { name = "X90", rotation = Quaternion.Euler(90, 0, 0) },
                        new Mount { name = "XMinus90", rotation = Quaternion.Euler(-90, 0, 0) },
                        new Mount { name = "Z90", rotation = Quaternion.Euler(0, 0, 90) },
                        new Mount { name = "ZMinus90", rotation = Quaternion.Euler(0, 0, -90) },
                        new Mount { name = "Reverse", rotation = Quaternion.Euler(180, 0, 0) }
                    };
                    float maxSole = float.NegativeInfinity, maxRight = 0, maxLeft = 0, maxHead = 0;
                    string name = candidate.Item2.Replace("Armature|", "");
                    grip.localRotation = originalGrip;
                    for (int i = 0; i <= 60; i++)
                    {
                        float phase = i / 60f;
                        sample.Invoke(visual, new object[] { action, phase });
                        grip.localRotation = originalGrip;
                        float sole = (float)bottom.Invoke(visual, null);
                        maxSole = Mathf.Max(maxSole, sole); maxRight = Mathf.Max(maxRight, hand.position.y);
                        maxLeft = Mathf.Max(maxLeft, leftHand.position.y); maxHead = Mathf.Max(maxHead, head.position.y);
                        foreach (var mount in mounts)
                        {
                            // Screening only: each candidate is one constant hand-relative mounting, never a pose correction.
                            Vector3 tip = grip.position + grip.rotation * mount.rotation * (Vector3.up * .9f);
                            mount.tips[i] = tip;
                            if (tip.y < mount.low) { mount.low = tip.y; mount.lowPhase = phase; }
                            if (tip.y > mount.high) { mount.high = tip.y; mount.highPhase = phase; }
                            trajectory.AppendLine(FormattableString.Invariant($"{name},{mount.name},{phase:F4},{tip.x:F4},{tip.y:F4},{tip.z:F4},{sole:F4},{hand.position.x:F4},{hand.position.y:F4},{hand.position.z:F4},{leftHand.position.y:F4},{head.position.y:F4}"));
                        }
                    }
                    foreach (var mount in mounts)
                    {
                        // Find a descending blade reaching the floor after a real high windup.
                        bool highSeen = false;
                        for (int i = 0; i <= 60; i++)
                        {
                            if (mount.tips[i].y > 1.7f) highSeen = true;
                            if (highSeen && i > 0 && mount.tips[i].y <= (refined ? .08f : .15f) && mount.tips[i].y < mount.tips[i - 1].y && mount.tips[i].z > (refined ? .15f : -.1f))
                            { mount.floorPhase = i / 60f; break; }
                        }
                        summary.AppendLine(FormattableString.Invariant($"{name},{mount.name},{mount.low:F4},{mount.lowPhase:F4},{mount.high:F4},{mount.highPhase:F4},{mount.floorPhase:F4},{maxSole:F4},{maxRight:F4},{maxLeft:F4},{maxHead:F4}"));
                    }
                    // Show all viable original-clip/fixed-mount pairs; geometry is a filter, never visual acceptance.
                    var selected = mounts.Where(m => m.floorPhase >= 0).ToArray();
                    if (selected.Length == 0) selected = new[] { mounts[0] };
                    foreach (var mount in selected)
                    {
                        grip.localRotation = originalGrip * mount.rotation;
                        float contact = mount.floorPhase >= 0 ? mount.floorPhase : mount.lowPhase;
                        float[] phases = { 0, mount.highPhase, Mathf.Max(0, contact - .1f), contact, Mathf.Min(1, contact + .1f) };
                        for (int i = 0; i < phases.Length; i++)
                        {
                            sample.Invoke(visual, new object[] { action, phases[i] });
                            grip.localRotation = originalGrip * mount.rotation;
                            camera.Render(); RenderTexture.active = target;
                            var pixels = new Texture2D(768, 768, TextureFormat.RGB24, false);
                            pixels.ReadPixels(new Rect(0, 0, 768, 768), 0, 0); pixels.Apply();
                            File.WriteAllBytes(Path.Combine(folder, name + "_" + mount.name + "_" + i + "_p" + phases[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ".png"), pixels.EncodeToPNG());
                            Object.DestroyImmediate(pixels);
                        }
                        if (refined)
                        {
                            foreach (string context in new[] { "Idle", "Light", "Thrust", "Guard" })
                            {
                                object contextAction = Enum.Parse(actionType, context);
                                sample.Invoke(visual, new object[] { contextAction, context == "Light" || context == "Thrust" ? .2f : .5f });
                                grip.localRotation = originalGrip * mount.rotation;
                                camera.Render(); RenderTexture.active = target;
                                var pixels = new Texture2D(768, 768, TextureFormat.RGB24, false);
                                pixels.ReadPixels(new Rect(0, 0, 768, 768), 0, 0); pixels.Apply();
                                File.WriteAllBytes(Path.Combine(folder, name + "_" + mount.name + "_Context_" + context + ".png"), pixels.EncodeToPNG());
                                Object.DestroyImmediate(pixels);
                            }
                        }
                    }
                    grip.localRotation = originalGrip;
                    Object.DestroyImmediate(copy);
                }
                File.WriteAllText(Path.Combine(folder, "Summary.csv"), summary.ToString());
                File.WriteAllText(Path.Combine(folder, "Trajectories.csv"), trajectory.ToString());
                Debug.Log("RODIN SLAM CANDIDATES " + folder);
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                Object.DestroyImmediate(target); Object.DestroyImmediate(material);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
