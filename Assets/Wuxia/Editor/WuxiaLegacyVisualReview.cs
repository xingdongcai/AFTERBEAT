using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    public static class WuxiaLegacyVisualReview
    {
        const string Output = "Docs/WuxiaBossDuel/OutdoorArtDirection/FlatOutdoorReview";
        [MenuItem("AFTERBEAT/Capture Legacy Level Art")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before review.");
            Directory.CreateDirectory(Output);
            Scene previous = SceneManager.GetActiveScene();
            // Disposable additive scene gives the preview its own RenderSettings and lights.
            // The previous scene and its serialized environment never change.
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scratch);
            RenderTexture target = null;
            var previousTarget = RenderTexture.active;
            IDisposable activeScope = null;
            try
            {
                var prefab = Resources.Load<GameObject>(WuxiaLegacyLevel.ResourcePath);
                if (!prefab) throw new InvalidOperationException("Bake the original level physics first.");
                var level = Object.Instantiate(prefab).GetComponent<WuxiaLegacyLevel>();
                activeScope = level.EditorActivateForValidation();
                level.Dress();
                for (int i = 0; i < level.gates.Length; i++) level.SetGateOpen(i, true);
                Physics.SyncTransforms();
                var camera = new GameObject("Legacy art inspection camera").AddComponent<Camera>();
                camera.scene = scratch; camera.clearFlags = CameraClearFlags.Skybox;
                camera.fieldOfView = 60; camera.nearClipPlane = .05f; camera.farClipPlane = 360;
                var data = camera.GetUniversalAdditionalCameraData();
                data.requiresColorTexture = true; data.requiresDepthTexture = true;
                data.renderPostProcessing = false;
                target = new RenderTexture(1600, 900, 24); camera.targetTexture = target;
                var report = new StringBuilder("Flat outdoor adaptation: one continuous Y=0 stone-textured ground; original route XZ; sparse Rodin props; no raised terrain, steps, water, wall or ceiling.\n");
                foreach (var renderer in level.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (!material || !material.shader || !material.shader.isSupported || ShaderUtil.ShaderHasError(material.shader))
                            throw new InvalidOperationException("Unsupported material: " + renderer.name + " / " + (material ? material.name : "missing"));
                report.AppendLine("Renderers: " + level.GetComponentsInChildren<Renderer>(true).Length);
                report.AppendLine("Physical colliders: " + level.GetComponentsInChildren<Collider>(true).Count(c => c.enabled));
                Capture(camera,target,"01_Entrance",new Vector3(0,3.8f,-14.8f),new Vector3(0,1.3f,5));
                Capture(camera,target,"02_Corridor",new Vector3(0,2.8f,23),new Vector3(0,1.6f,39));
                Capture(camera,target,"03_FlatPath",new Vector3(17,7.5f,39.5f),new Vector3(19,.5f,47.4f));
                Capture(camera,target,"04_FlatCourtyardApproach",new Vector3(36.2f,2.9f,53.4f),new Vector3(45,1.0f,53.4f));
                Capture(camera,target,"05_FinalCourtyard",new Vector3(61,3.2f,44.6f),new Vector3(59,1.0f,57));
                File.WriteAllText(Path.Combine(Output,"Inspection.txt"),report.ToString());
            }
            finally
            {
                activeScope?.Dispose();
                RenderTexture.active = previousTarget;
                foreach (var camera in scratch.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))) camera.targetTexture = null;
                if (target) Object.DestroyImmediate(target);
                // Switching active scene restores its own fog, sky, ambient light and sun.
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scratch,true);
            }
            Debug.Log("Outdoor art review captured all five original-route views: " + Output);
        }
        static void Capture(Camera camera,RenderTexture target,string name,Vector3 eye,Vector3 look)
        {
            camera.transform.position = eye; camera.transform.LookAt(look);
            camera.Render(); camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0); image.Apply();
            File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
    }
}
