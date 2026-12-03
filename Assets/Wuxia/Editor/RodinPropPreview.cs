using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    public static class RodinPropPreview
    {
        [MenuItem("AFTERBEAT/Review Rodin Props")]
        public static void Run()
        {
            string output = Path.GetFullPath("Docs/WuxiaBossDuel/RodinProps");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            var report = new StringBuilder();
            try
            {
                foreach (string role in new[] { "Maple", "Lantern", "Flag", "Rocks", "Steps", "Sword" })
                    Capture(scene, role, output, report);
                File.WriteAllText(Path.Combine(output, "Inspection.txt"), report.ToString());
                Debug.Log("RODIN PROPS rendered six independent generated assets.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void Capture(Scene scene, string role, string output, StringBuilder report)
        {
            var prefab = Resources.Load<GameObject>($"Wuxia/Rodin/{role}/{role}");
            if (!prefab) throw new InvalidOperationException(role + " prefab is missing");
            var model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            var cameraObject = new GameObject("Prop inspection camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.13f, .15f, .17f);
            camera.orthographic = true;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 100;
            var key = MakeLight(scene, "Prop key", Quaternion.Euler(42, -33, 0), 2.1f);
            var fill = MakeLight(scene, "Prop fill", Quaternion.Euler(12, 139, 0), .8f);
            var target = new RenderTexture(1000, 1000, 24);
            var previous = RenderTexture.active;
            try
            {
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException(role + " has no mesh");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                report.AppendLine(role + " bounds center=" + bounds.center.ToString("F3") + " size=" + bounds.size.ToString("F3"));
                foreach (var renderer in renderers)
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material || !material.shader || !material.shader.isSupported)
                        throw new InvalidOperationException(role + " has unsupported material");
                    report.AppendLine("  " + material.name + " shader=" + material.shader.name + " emission=" + material.IsKeywordEnabled("_EMISSION"));
                }
                Vector3 direction = role == "Sword" || role == "Flag" ? new Vector3(0, .035f, 1) : new Vector3(.55f, .3f, 1);
                camera.transform.position = bounds.center + direction.normalized * 22;
                camera.transform.LookAt(bounds.center);
                camera.orthographicSize = Mathf.Max(bounds.size.y, Mathf.Max(bounds.size.x, bounds.size.z)) * .62f;
                camera.targetTexture = target;
                Save(camera, target, Path.Combine(output, role + ".png"));
                if (role == "Maple")
                {
                    var artType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelArt");
                    var art = model.AddComponent(artType);
                    const System.Reflection.BindingFlags methods = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    artType.GetMethod("Prepare", methods).Invoke(art, null);
                    artType.GetMethod("MapleFoliage", methods).Invoke(art, new object[] { model.transform, new System.Random(415) });
                    Save(camera, target, Path.Combine(output, "Maple_Foliage.png"));
                }
                if (role == "Sword")
                {
                    camera.transform.position = bounds.center + Vector3.right * 22;
                    camera.transform.LookAt(bounds.center);
                    Save(camera, target, Path.Combine(output, "Sword_Side.png"));
                }
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(key);
                Object.DestroyImmediate(fill);
            }
        }

        static GameObject MakeLight(Scene scene, string name, Quaternion rotation, float intensity)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, scene);
            instance.transform.rotation = rotation;
            var light = instance.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            return instance;
        }

        static void Save(Camera camera, RenderTexture target, string path)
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
