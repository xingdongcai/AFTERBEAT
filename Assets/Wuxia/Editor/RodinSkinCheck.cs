using System;
using System.Collections.Generic;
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
    public static class RodinSkinCheck
    {
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("AFTERBEAT/Inspect Rodin Skin Binding")]
        public static void Run()
        {
            const string folder = "/tmp/afterbeat-skin-check";
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            var scene = EditorSceneManager.NewPreviewScene();
            var meshes = new List<Mesh>();
            var previous = RenderTexture.active;
            var target = new RenderTexture(1024, 1024, 24);
            try
            {
                var cameraObject = new GameObject("Skin comparison camera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.AddComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.15f, .17f, .19f);
                camera.transform.position = new Vector3(2.7f, 1.8f, 3.6f);
                camera.transform.LookAt(new Vector3(0, .95f, 0));
                camera.fieldOfView = 34;
                camera.targetTexture = target;
                var lamp = new GameObject("Skin comparison light");
                SceneManager.MoveGameObjectToScene(lamp, scene);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 2;
                lamp.transform.rotation = Quaternion.Euler(35, -35, 0);
                var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
                var actionType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
                var sample = type.GetMethod("SamplePose", Internal);
                foreach (string role in new[] { "Hero", "Boss" })
                {
                    var actor = new GameObject(role + " skin binding");
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    var visual = actor.AddComponent(type);
                    var prefab = Resources.Load<GameObject>("Wuxia/Rodin/" + role + "/" + role);
                    type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { prefab, actor.transform });
                    var animator = actor.GetComponentInChildren<Animator>();
                    var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
                    sample.Invoke(visual, new object[] { Enum.Parse(actionType, "Idle"), .5f });
                    Capture(camera, target, Path.Combine(folder, role + "_Idle_GPU.png"));
                    sample.Invoke(visual, new object[] { Enum.Parse(actionType, "Light"), .20f });
                    Capture(camera, target, Path.Combine(folder, role + "_Light_GPU_Cached.png"));
                    foreach (var skin in skins) skin.forceMatrixRecalculationPerRender = true;
                    Capture(camera, target, Path.Combine(folder, role + "_Light_GPU_Refreshed.png"));
                    var grip = (Transform)type.GetProperty("SwordGrip", Internal).GetValue(visual);
                    report.AppendLine(role + " grip=" + grip.position.ToString("F4"));
                    foreach (var boneKind in new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightLittleProximal })
                    {
                        var bone = animator.GetBoneTransform(boneKind);
                        report.AppendLine(boneKind + " bone=" + (bone ? bone.name + " entity=" + bone.GetEntityId() + " world=" + bone.position.ToString("F4") : "MISSING"));
                        object[] arguments = { bone, Vector3.zero };
                        bool hasCenter = bone && (bool)type.GetMethod("TrySkinBoneCenter", Internal).Invoke(visual, arguments);
                        report.AppendLine("  weighted center available=" + hasCenter + " world=" + ((Vector3)arguments[1]).ToString("F4"));
                        foreach (var skin in skins)
                        {
                            int index = Array.IndexOf(skin.bones, bone);
                            int affected = 0, dominant = 0;
                            float total = 0;
                            foreach (var weight in skin.sharedMesh.boneWeights)
                            {
                                float value = (weight.boneIndex0 == index ? weight.weight0 : 0) + (weight.boneIndex1 == index ? weight.weight1 : 0)
                                    + (weight.boneIndex2 == index ? weight.weight2 : 0) + (weight.boneIndex3 == index ? weight.weight3 : 0);
                                if (value > .001f) affected++;
                                if (value >= .55f) dominant++;
                                total += value;
                            }
                            report.AppendLine("  renderer=" + skin.name + " identical bone index=" + index + " affected=" + affected + " dominant=" + dominant + " totalWeight=" + total.ToString("F3"));
                        }
                    }
                    var proxies = new List<GameObject>();
                    foreach (var skin in skins)
                    {
                        var mesh = new Mesh();
                        skin.BakeMesh(mesh, false);
                        meshes.Add(mesh);
                        var proxy = new GameObject(skin.name + " CPU baked");
                        SceneManager.MoveGameObjectToScene(proxy, scene);
                        proxy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                        // BakeMesh already includes this FBX's unit conversion; never apply its scale twice.
                        proxy.transform.localScale = Vector3.one;
                        proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                        proxy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                        skin.enabled = false;
                        proxies.Add(proxy);
                    }
                    Capture(camera, target, Path.Combine(folder, role + "_Light_CPU.png"));
                    foreach (var proxy in proxies) Object.DestroyImmediate(proxy);
                    Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Path.Combine(folder, "SkinBinding.txt"), report.ToString());
                Debug.Log("RODIN SKIN DIAGNOSTIC " + folder + "\n" + report);
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var mesh in meshes) Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(target);
            }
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
