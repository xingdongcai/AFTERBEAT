using System;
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
    public static class RodinAnimationReview
    {
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Standard = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV32/Quaternius_UAL1_Standard.fbx";
        const string Combat = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/KayKit_Medium_Combat.fbx";
        const string Advanced = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/Quaternius_UAL2_Standard.fbx";

        [MenuItem("AFTERBEAT/Review Rodin Animation Candidates")]
        public static void Run() => Review(true);

        [MenuItem("AFTERBEAT/Inspect Rodin Contact Geometry")]
        public static void InspectContacts() => Review(false);

        [MenuItem("AFTERBEAT/Review Rodin Boss Slam")]
        public static void ReviewBossSlam() => Review(true, true);

        static void Review(bool images, bool bossSlam = false)
        {
            string folder = bossSlam ? Path.GetFullPath("Docs/WuxiaBossDuel/BossSlamReview") : "/tmp/afterbeat-animation-review";
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var actionType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
            object action = Enum.Parse(actionType, bossSlam ? "BossSlam" : "Light");
            var actor = new GameObject("Rodin candidate review");
            SceneManager.MoveGameObjectToScene(actor, scene);
            var visual = actor.AddComponent(type);
            string role = bossSlam ? "Boss" : "Hero";
            type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role), actor.transform });
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.forceMatrixRecalculationPerRender = true;
            var grip = (Transform)type.GetProperty("SwordGrip", Internal).GetValue(visual);
            var animator = actor.GetComponentInChildren<Animator>();
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var cameraObject = new GameObject("Candidate camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.15f, .17f, .19f);
            camera.transform.position = new Vector3(2.7f, 1.8f, 3.6f);
            camera.transform.LookAt(new Vector3(0, bossSlam ? 1.1f : .95f, 0)); camera.fieldOfView = bossSlam ? 43 : 37;
            var lightObject = new GameObject("Review light");
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 2; light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(35, -35, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.005f, 0); floor.transform.localScale = Vector3.one * .5f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(.21f, .23f, .25f)); floor.GetComponent<Renderer>().sharedMaterial = material;
            int size = bossSlam ? 768 : 512;
            var target = new RenderTexture(size, size, 24); camera.targetTexture = target;
            var previous = RenderTexture.active;
            var csv = new StringBuilder("clip,phase,tip_x,tip_y,tip_z,sole_y,hand_x,hand_y,hand_z,elbow_x,elbow_y,elbow_z\n");
            try
            {
                var candidates = bossSlam ? new[] { (Advanced, "Armature|Sword_Regular_C") } : new[] {
                    (Standard, "Armature|Idle_Loop"), (Standard, "Armature|Sword_Idle"),
                    (Combat, "Melee_2H_Idle"), (Combat, "Melee_Unarmed_Idle"),
                    (Combat, "Melee_1H_Attack_Chop"), (Combat, "Melee_1H_Attack_Slice_Diagonal"),
                    (Combat, "Melee_1H_Attack_Slice_Horizontal"), (Combat, "Melee_1H_Attack_Stab"),
                    (Advanced, "Armature|Sword_Regular_A"), (Advanced, "Armature|Sword_Block") };
                foreach (var candidate in candidates)
                {
                    var source = AssetDatabase.LoadAllAssetsAtPath(candidate.Item1).OfType<AnimationClip>().First(c => c.name == candidate.Item2);
                    var copy = Object.Instantiate(source);
                    if (candidate.Item1 != Combat) RodinAnimationSetup.RotateRootForward(copy);
                    type.GetMethod("SetReviewClip", Internal).Invoke(visual, new[] { action, copy });
                    string name = candidate.Item2.Replace("Armature|", "");
                    var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
                    var baked = new Mesh();
                    int samples = bossSlam ? 60 : 30;
                    for (int i = 0; i <= samples; i++)
                    {
                        float phase = i / (float)samples;
                        type.GetMethod("SamplePose", Internal).Invoke(visual, new object[] { action, phase });
                        Vector3 tip = grip.TransformPoint(new Vector3(0, .90f, 0));
                        float sole = float.PositiveInfinity;
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(baked, false);
                            foreach (var vertex in baked.vertices) sole = Mathf.Min(sole, (skin.transform.position + skin.transform.rotation * vertex).y);
                        }
                        csv.AppendLine(FormattableString.Invariant($"{name},{phase:F4},{tip.x:F4},{tip.y:F4},{tip.z:F4},{sole:F4},{hand.position.x:F4},{hand.position.y:F4},{hand.position.z:F4},{elbow.position.x:F4},{elbow.position.y:F4},{elbow.position.z:F4}"));
                        if (!images || i % (bossSlam ? 3 : 5) != 0) continue;
                        camera.Render(); RenderTexture.active = target;
                        var pixels = new Texture2D(size, size, TextureFormat.RGB24, false);
                        pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0); pixels.Apply();
                        File.WriteAllBytes(Path.Combine(folder, name + "_" + i.ToString("D2") + ".png"), pixels.EncodeToPNG());
                        Object.DestroyImmediate(pixels);
                    }
                    Object.DestroyImmediate(baked); Object.DestroyImmediate(copy);
                }
                File.WriteAllText(Path.Combine(folder, "Trajectories.csv"), csv.ToString());
                Debug.Log("Rodin candidate review saved to " + folder);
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
