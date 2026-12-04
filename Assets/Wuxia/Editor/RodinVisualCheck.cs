using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    public static class RodinVisualCheck
    {
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        [MenuItem("AFTERBEAT/Validate Rodin Character Poses")]
        public static void Run()
        {
            string output = Path.GetFullPath("Docs/WuxiaBossDuel/RodinPoses");
            Directory.CreateDirectory(output);
            File.Delete(Path.Combine(output, "Validation.txt"));
            foreach (var diagnostic in Directory.GetFiles(output, "*_Diagnostic.png")) File.Delete(diagnostic);
            var scene = EditorSceneManager.NewPreviewScene();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.005f, 0);
            floor.transform.localScale = Vector3.one * .5f;
            var floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMaterial.SetColor("_BaseColor", new Color(.21f, .23f, .25f));
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            try
            {
                Exception failure = null;
                foreach (string role in new[] { "Hero", "Boss" })
                {
                    try { Validate(scene, role, output); }
                    catch (Exception exception) { Debug.LogException(exception); failure = exception; }
                }
                if (failure != null) throw failure;
                Debug.Log("RODIN PASS both same-model Generic rigs and twelve native/bound poses, swords follow hands.");
                File.WriteAllText(Path.Combine(output, "Validation.txt"), "PASS Hero and Boss same-model Generic rigs, original native forward Idle/Walk/Run and mechanically bound CC0 combat, hand-attached independent sword. Pose PNGs require visual inspection.\n");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); Object.DestroyImmediate(floorMaterial); }
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static void Validate(Scene scene, string role, string output)
        {
            var prefab = Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role);
            Require(prefab, role + " prefab missing");
            var actor = new GameObject(role + " visual verification");
            SceneManager.MoveGameObjectToScene(actor, scene);
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var actionType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
            var visual = actor.AddComponent(type);
            type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { prefab, actor.transform });
            // These poses render repeatedly within one editor update; refresh skin matrices for each render.
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.forceMatrixRecalculationPerRender = true;
            var animator = actor.GetComponentInChildren<Animator>();
            Require(animator && animator.avatar && !animator.avatar.isHuman && animator.avatar.isValid, role + " native Generic Avatar invalid");
            Transform Bone(HumanBodyBones bone) => (Transform)type.GetMethod("Bone", Internal).Invoke(visual,new object[]{bone});
            foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
                         HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg,
                         HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                         HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.RightHand })
                Require(Bone(bone), role + " missing bone " + bone);
            var hand = Bone(HumanBodyBones.RightHand);
            var grip = hand.Find("SwordGrip");
            Require(grip && grip.childCount > 0, role + " independent sword absent");
            Vector3 gripPosition = grip.localPosition;
            var renderers = actor.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            foreach (var material in renderer.sharedMaterials)
                Require(material && material.shader && material.shader.isSupported, role + " unsupported material");
            var cameraObject = new GameObject("Rodin review camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.15f, .17f, .19f);
            camera.transform.position = new Vector3(2.7f, 1.8f, 3.6f);
            camera.transform.LookAt(new Vector3(0, .95f, 0));
            camera.fieldOfView = 34;
            var lightObject = new GameObject("Rodin review light");
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(35, -35, 0);
            var target = new RenderTexture(768, 768, 24);
            camera.targetTexture = target;
            var previous = RenderTexture.active;
            float idleGround = 0;
            try
            {
                actor.SetActive(false);
                var reference = Object.Instantiate(Resources.Load<RodinNativeAnimationSet>("Wuxia/Rodin/"+role+"/NativeSet").model);
                SceneManager.MoveGameObjectToScene(reference, scene);
                var cameraPosition = camera.transform.position;
                var cameraRotation = camera.transform.rotation;
                foreach (int side in new[] { 1, -1 })
                {
                    camera.transform.position = new Vector3(0, 1.1f, side * 4.2f);
                    camera.transform.LookAt(new Vector3(0, 1.0f, 0));
                    Capture(camera, target, Path.Combine(output, role + (side == 1 ? "_RestFront.png" : "_RestBack.png")));
                }
                Object.DestroyImmediate(reference);
                actor.SetActive(true);
                camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                foreach (string action in new[] { "Idle", "Walk", "Run", "Light", "Heavy", "Thrust", "BossSlam", "Guard", "Parry", "Dodge", "Hurt", "Death" })
                {
                    object kind = Enum.Parse(actionType, action);
                    var sample = type.GetMethod("SamplePose", Internal);
                    sample.Invoke(visual, new object[] { kind, .05f });
                    var firstHand = hand.position;
                    var firstFoot = Bone(HumanBodyBones.LeftFoot).position;
                    float phase = action == "Death" ? .95f : .5f;
                    if (action == "Light" || action == "Heavy" || action == "Thrust" || action == "BossSlam")
                        phase = (float)type.GetMethod("MapAttackPhase", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { kind, .48f });
                    sample.Invoke(visual, new object[] { kind, phase });
                    Require(grip.parent == hand && (grip.localPosition - gripPosition).sqrMagnitude < .0001f, role + " sword detached in " + action);
                    object[] palmArguments = { hand, Vector3.zero };
                    bool hasPalm = (bool)type.GetMethod("TrySkinBoneCenter", Internal).Invoke(visual, palmArguments);
                    if (hasPalm)
                    {
                        float palmDistance = Vector3.Distance(grip.position, (Vector3)palmArguments[1]);
                        Require(palmDistance < .09f, role + " hilt offset from skinned palm in " + action + " by " + palmDistance);
                    }
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    float minimumY = float.PositiveInfinity;
                    foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var baked = new Mesh(); skin.BakeMesh(baked, false);
                        foreach (var vertex in baked.vertices)
                            minimumY = Mathf.Min(minimumY, (skin.transform.position + skin.transform.rotation * vertex).y);
                        Object.DestroyImmediate(baked);
                    }
                    Debug.Log("RODIN POSE " + role + " " + action + " soleMin=" + minimumY + " rendererMin=" + bounds.min.y + " LFoot=" + Bone(HumanBodyBones.LeftFoot).position + " RFoot=" + Bone(HumanBodyBones.RightFoot).position);
                    Capture(camera, target, Path.Combine(output, role + "_" + action + ".png"));
                    if (action == "Idle") idleGround = minimumY;
                    Require(!float.IsNaN(bounds.size.x) && bounds.size.magnitude < 8, role + " exploded skin in " + action);
                    if (action == "Walk" || action == "Run" || action == "Light" || action == "Heavy" || action == "BossSlam" || action == "Death")
                        Require(Vector3.Distance(firstHand, hand.position) + Vector3.Distance(firstFoot, Bone(HumanBodyBones.LeftFoot).position) > .005f,
                            role + " pose did not animate in " + action);
                }
                Require(idleGround > -.08f && idleGround < .08f, role + " idle feet off ground " + idleGround);
                RecordLocomotion(role, visual, type, actionType, animator, output, camera, target);
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(lightObject);
                Object.DestroyImmediate(actor);
            }
        }

        static void RecordLocomotion(string role, Component visual, Type type, Type actionType, Animator animator, string output, Camera camera, RenderTexture target)
        {
            var csv = new StringBuilder("action,phase,hips_y,left_foot_y,right_foot_y,skin_bottom_y\n");
            var sample = type.GetMethod("SamplePose", Internal);
            var bottom = type.GetMethod("BakedBottom", Internal);
            Transform Bone(HumanBodyBones bone) => (Transform)type.GetMethod("Bone", Internal).Invoke(visual,new object[]{bone});
            foreach (string action in new[] { "Idle", "Walk", "Run" })
            {
                object kind = Enum.Parse(actionType, action);
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                for (int i = 0; i <= 60; i++)
                {
                    float phase = i / 60f;
                    sample.Invoke(visual, new object[] { kind, phase });
                    float sole = (float)bottom.Invoke(visual, null);
                    min = Mathf.Min(min, sole); max = Mathf.Max(max, sole);
                    csv.AppendLine(FormattableString.Invariant($"{action},{phase:F4},{Bone(HumanBodyBones.Hips).position.y:F4},{Bone(HumanBodyBones.LeftFoot).position.y:F4},{Bone(HumanBodyBones.RightFoot).position.y:F4},{sole:F4}"));
                    if(i%15==0) Capture(camera,target,Path.Combine(output,role+"_Native_"+action+"_"+i.ToString("D2")+".png"));
                }
                Debug.Log($"RODIN LOCOMOTION {role} {action} skinned sole range {min:F4} .. {max:F4} m");
            }
            File.WriteAllText(Path.Combine(output, role + "_Locomotion.csv"), csv.ToString());
        }

        static void Capture(Camera camera, RenderTexture target, string path)
        {
            camera.Render();
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);
        }
    }
}
