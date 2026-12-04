using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    public static class RodinStopCandidatesReview
    {
        const string OriginalSource = "Assets/Wuxia/Editor/AnimationSources/RodinStopCandidates.fbx";
        const string Source = "Assets/Wuxia/Editor/AnimationSources/RodinStopCandidatesGrounded.fbx";
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

        // Historical rejected Humanoid/Stop experiment; no public menu.
        public static void InspectLayerMask()
        {
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/WalkingReview/StopLayerMask"); Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var actor = new GameObject("Original stop layer mask comparison"); SceneManager.MoveGameObjectToScene(actor, scene);
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var kinds = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
            var visual = actor.AddComponent(type);
            type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { Resources.Load<GameObject>("Wuxia/Rodin/Hero/Hero"), actor.transform });
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var animator = actor.GetComponentInChildren<Animator>();
            var left = animator.GetBoneTransform(HumanBodyBones.LeftToes); var right = animator.GetBoneTransform(HumanBodyBones.RightToes);
            var layers = (AnimationLayerMixerPlayable)type.GetField("bodyLayers", Internal).GetValue(visual);
            var stop = (AnimationClipPlayable)type.GetField("stopNormal", Internal).GetValue(visual);
            var stops = (AnimationMixerPlayable)type.GetField("stopMixer", Internal).GetValue(visual);
            var mask = (AvatarMask)type.GetField("stopMask", Internal).GetValue(visual);
            var clip = Resources.Load<AnimationClip>("Wuxia/Rodin/Animations/Stop");
            if (!File.ReadAllText("Assets/Wuxia/Resources/Wuxia/Rodin/Animations/Stop.anim").Contains("--- !u!74 "))
                throw new InvalidOperationException("Layer comparison requires native runtime clip 74.");
            type.GetMethod("SetReviewClip", Internal).Invoke(visual, new object[] { Enum.Parse(kinds, "Walk"), clip });
            var cameraGo = new GameObject("Mask comparison camera"); SceneManager.MoveGameObjectToScene(cameraGo, scene);
            var camera = cameraGo.AddComponent<Camera>(); camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .18f, .20f); camera.fieldOfView = 35;
            camera.transform.position = new Vector3(2.7f, 1.8f, 3.6f); camera.transform.LookAt(new Vector3(0, .95f, 0));
            var lightGo = new GameObject("Mask comparison light"); SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2; lightGo.transform.rotation = Quaternion.Euler(35, -35, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.005f, 0); floor.transform.localScale = Vector3.one * .5f;
            var target = new RenderTexture(512, 512, 24); camera.targetTexture = target; var previous = RenderTexture.active;
            var csv = new StringBuilder("mode,phase,left_x,left_y,left_z,right_x,right_y,right_z,sole_min_y\n");
            try
            {
                foreach (string mode in new[] { "Raw106", "LayerWithoutFootIK", "LayerWithFootIK" }) foreach (float phase in new[] { .3f, .6f, .8f })
                {
                    bool raw = mode == "Raw106", ik = mode == "LayerWithFootIK";
                    layers.SetInputWeight(1, raw ? 0 : 1);
                    mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, ik);
                    mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, ik);
                    layers.SetLayerMaskFromAvatarMask(1, mask);
                    stops.SetInputWeight(0, 1); stops.SetInputWeight(1, 0); stop.SetTime(phase * clip.length);
                    type.GetMethod("SamplePose", Internal).Invoke(visual, new object[] { Enum.Parse(kinds, raw ? "Walk" : "Idle"), raw ? phase : 0f });
                    var l = left.position; var r = right.position;
                    float sole = (float)type.GetMethod("BakedBottom", Internal).Invoke(visual, null);
                    csv.AppendFormat(CultureInfo.InvariantCulture,"{0},{1:F4},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6},{8:F6}\n",mode,phase,l.x,l.y,l.z,r.x,r.y,r.z,sole);
                    camera.Render(); RenderTexture.active = target;
                    var pixels = new Texture2D(512,512,TextureFormat.RGB24,false); pixels.ReadPixels(new Rect(0,0,512,512),0,0); pixels.Apply();
                    File.WriteAllBytes(Path.Combine(folder,mode + "_" + Mathf.RoundToInt(phase*100).ToString("D2") + ".png"),pixels.EncodeToPNG()); Object.DestroyImmediate(pixels);
                }
                File.WriteAllText(Path.Combine(folder,"Mask.csv"),csv.ToString()); Debug.Log("RODIN STOP LAYER MASK comparison: " + folder);
            }
            finally { camera.targetTexture=null; RenderTexture.active=previous; Object.DestroyImmediate(target); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("AFTERBEAT/Review Rodin Native Locomotion")]
        public static void InspectNative()
        {
            foreach (string role in new[] { "Hero", "Boss" }) InspectOriginalNative(role);
        }

        static void InspectOriginalNative(string role)
        {
            string original = "Assets/Wuxia/Editor/AnimationSources/Native/" + role + "Native.fbx";
            string raw = "Assets/Wuxia/Editor/AnimationSources/Native/" + role + "NativeReviewRaw.fbx";
            // The production source importer belongs to NativeAnimationSetup. Only this
            // byte-identical review copy is configured here, independently of combat baking.
            File.Copy(original, raw, true);
            AssetDatabase.ImportAsset(raw, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(raw);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importAnimation = true; importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.isReadable = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.clipAnimations = importer.defaultClipAnimations;
            importer.SaveAndReimport();
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/NativeLocomotion/Original" + role); Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(raw)); SceneManager.MoveGameObjectToScene(model, scene);
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.SetColor("_BaseColor", new Color(.7f, .72f, .75f));
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
            var cameraGo = new GameObject("Native original camera"); SceneManager.MoveGameObjectToScene(cameraGo, scene);
            var camera = cameraGo.AddComponent<Camera>(); camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .15f, .18f);
            var lightGo = new GameObject("Native original light"); SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2; lightGo.transform.rotation = Quaternion.Euler(35, -35, 0);
            var target = new RenderTexture(512, 512, 24); camera.targetTexture = target; var previous = RenderTexture.active;
            var data = new StringBuilder("clip,phase,hips_y,left_foot_y,right_foot_y,skin_min_y,skin_max_y,model_scale_y\n");
            var transforms = model.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => transforms.FirstOrDefault(t => t.name == name);
            Bounds BakedBounds()
            {
                var bounds = new Bounds(); bool first = true;
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = skin.sharedMesh; var vertices = mesh.vertices;
                    var bind = mesh.bindposes; var bones = skin.bones;
                    var matrices = new Matrix4x4[bind.Length];
                    for (int i = 0; i < bind.Length; i++) matrices[i] = bones[i].localToWorldMatrix * bind[i];
                    using (var counts = mesh.GetBonesPerVertex())
                    using (var weights = mesh.GetAllBoneWeights())
                    {
                        int at = 0;
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            var world = Vector3.zero;
                            for (int j = 0; j < counts[i]; j++)
                            {
                                var weight = weights[at++];
                                world += matrices[weight.boneIndex].MultiplyPoint3x4(vertices[i]) * weight.weight;
                            }
                            if (counts[i] == 0) world = skin.transform.TransformPoint(vertices[i]);
                            if (first) { bounds = new Bounds(world, Vector3.zero); first = false; } else bounds.Encapsulate(world);
                        }
                    }
                }
                return bounds;
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(raw).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var idle = clips.Single(c => c.name == "Armature|human_000093"); idle.SampleAnimation(model, 0);
            var rest = BakedBounds(); float floorHeight = rest.min.y;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, floorHeight - .005f, 0); floor.transform.localScale = Vector3.one * 4;
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); floorMat.SetColor("_BaseColor", new Color(.22f, .24f, .27f)); floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            try
            {
                foreach (string id in new[] { "human_000093", "human_000089", "human_000029" })
                {
                    var clip = clips.Single(c => c.name == "Armature|" + id);
                    for (int i = 0; i <= 24; i++)
                    {
                        float phase = i / 24f; clip.SampleAnimation(model, phase * clip.length);
                        var bounds = BakedBounds();
                        data.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6}\n", id, phase,
                            Bone("Hips").position.y, Bone("LeftFoot").position.y, Bone("RightFoot").position.y, bounds.min.y, bounds.max.y, model.transform.lossyScale.y);
                        var center = new Vector3(bounds.center.x, floorHeight + rest.size.y * .52f, bounds.center.z);
                        camera.transform.position = center + new Vector3(1.4f, .45f, 1.8f) * rest.size.y;
                        camera.transform.LookAt(center); camera.fieldOfView = 34;
                        camera.Render(); RenderTexture.active = target;
                        var pixels = new Texture2D(512, 512, TextureFormat.RGB24, false); pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
                        File.WriteAllBytes(Path.Combine(folder, id + "_" + i.ToString("D2") + ".png"), pixels.EncodeToPNG()); Object.DestroyImmediate(pixels);
                    }
                }
                File.WriteAllText(Path.Combine(folder, "NativeTrajectories.csv"), data.ToString());
                File.WriteAllText(Path.Combine(folder,"Playback.txt"),
                    "Direct original model and native bones from " + original + ". Byte-identical review copy imported Generic/NoAvatar; production source importer untouched. Complete clips sampled monotonically 0..1; no Humanoid retargeting, reverse, cropping, mirroring, masks, foot placement, or held lower body.\n"+
                    "093 = Standing idle; 089 = Walking; 029 = Jogging. These are this character's own Rodin model, rig and full original takes.\n"+
                    "Only the camera follows the mesh; floor stays at the original idle mesh minimum. Model/bones are never corrected after SampleAnimation. Grey material is for shape inspection.\n"+
                    string.Join("\n",clips.Where(c=>c.name=="Armature|human_000093"||c.name=="Armature|human_000089"||c.name=="Armature|human_000029").Select(c=>c.name+" duration="+c.length.ToString("R",CultureInfo.InvariantCulture))));
                Debug.Log("RODIN NATIVE SOURCE sampled directly without Humanoid retargeting: " + folder);
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                Object.DestroyImmediate(target); Object.DestroyImmediate(material); Object.DestroyImmediate(floorMat); EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Historical rejected Humanoid/Stop experiment; no public menu.
        public static void Run()
        {
            AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(Source) as ModelImporter;
            if (!importer) throw new InvalidOperationException("Rodin stop sampling source is missing.");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true; importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.humanDescription = new HumanDescription
            {
                human = Array.Empty<HumanBone>(), skeleton = Array.Empty<SkeletonBone>(),
                upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
                armStretch = .05f, legStretch = .05f
            };
            var takes = importer.defaultClipAnimations;
            foreach (var take in takes)
            {
                take.loopTime = !take.takeName.Contains("human_000106");
                take.keepOriginalPositionXZ = false; take.lockRootPositionXZ = false;
            }
            importer.clipAnimations = takes; importer.SaveAndReimport();
            var sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Avatar>().FirstOrDefault();
            if (!sourceAvatar || !sourceAvatar.isHuman || !sourceAvatar.isValid)
                throw new InvalidOperationException("Sampled original source has an invalid explicitly mapped Humanoid Avatar.");
            // Keep Unity's solved T-pose, not the FBX's raw A-pose. Only correct a wrong
            // anatomical name if the mapper chose a scene root for the pelvis.
            var description = sourceAvatar.humanDescription;
            int hipsIndex = Array.FindIndex(description.human, h => h.humanName == "Hips");
            if (hipsIndex < 0) throw new InvalidOperationException("Sampled source has no mapped pelvis.");
            if (description.human[hipsIndex].boneName != "Hips")
            {
                description.human[hipsIndex].boneName = "Hips";
                importer.humanDescription = description; importer.SaveAndReimport();
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<AnimationClip>()
                .Where(c => c.isHumanMotion && c.name.Contains("human_") && !c.name.StartsWith("__preview__")).ToArray();
            if (clips.Length != 7) throw new InvalidOperationException("Expected seven official sampled takes; found " + clips.Length);
            string folder = Path.GetFullPath("Docs/WuxiaBossDuel/WalkingReview/StopCandidates");
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var actor = new GameObject("Original Rodin stop preview"); SceneManager.MoveGameObjectToScene(actor, scene);
            var type = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
            var kind = Enum.Parse(typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction"), "Walk");
            var visual = actor.AddComponent(type);
            type.GetMethod("Initialize", Internal).Invoke(visual, new object[] { Resources.Load<GameObject>("Wuxia/Rodin/Hero/Hero"), actor.transform });
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var animator = actor.GetComponentInChildren<Animator>();
            var left = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var right = animator.GetBoneTransform(HumanBodyBones.RightToes);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var cameraGo = new GameObject("Original motion review camera"); SceneManager.MoveGameObjectToScene(cameraGo, scene);
            var camera = cameraGo.AddComponent<Camera>(); camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.16f, .18f, .20f);
            camera.transform.position = new Vector3(2.7f, 1.8f, 3.6f); camera.transform.LookAt(new Vector3(0, .95f, 0)); camera.fieldOfView = 35;
            var lightGo = new GameObject("Original motion review light"); SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
            lightGo.transform.rotation = Quaternion.Euler(35, -35, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.005f, 0); floor.transform.localScale = Vector3.one * .5f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.SetColor("_BaseColor", new Color(.25f, .27f, .29f));
            floor.GetComponent<Renderer>().sharedMaterial = material;
            var target = new RenderTexture(512, 512, 24); camera.targetTexture = target; var previous = RenderTexture.active;
            var csv = new StringBuilder("clip,phase,time,left_x,left_y,left_z,right_x,right_y,right_z,hips_x,hips_y,hips_z,sole_min_y\n");
            var summary = new StringBuilder("One paid 0.5-credit sample; original takes only. No runtime source selection changed.\n");
            try
            {
                foreach (var source in clips.OrderBy(c => c.name))
                {
                    var clip = Object.Instantiate(source);
                    var settings = AnimationUtility.GetAnimationClipSettings(clip);
                    settings.keepOriginalOrientation = settings.keepOriginalPositionY = true;
                    settings.loopBlendOrientation = settings.loopBlendPositionY = true;
                    settings.keepOriginalPositionXZ = settings.loopBlendPositionXZ = false;
                    AnimationUtility.SetAnimationClipSettings(clip, settings);
                    type.GetMethod("SetReviewClip", Internal).Invoke(visual, new[] { kind, (object)clip });
                    summary.AppendLine($"{source.name} length={clip.length:R} speed={clip.averageSpeed.ToString("F6")}");
                    string id = source.name.Substring(source.name.IndexOf("human_", StringComparison.Ordinal));
                    bool stop = id == "human_000106";
                    for (int i = 0; i <= 120; i++)
                    {
                        float phase = i / 120f;
                        type.GetMethod("SamplePose", Internal).Invoke(visual, new[] { kind, (object)phase });
                        float bottom = (float)type.GetMethod("BakedBottom", Internal).Invoke(visual, null);
                        var l = left.position; var r = right.position; var h = hips.position;
                        csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F6},{2:F6},{3:F6},{4:F6},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F6},{11:F6},{12:F6}\n",
                            id, phase, phase * clip.length, l.x, l.y, l.z, r.x, r.y, r.z, h.x, h.y, h.z, bottom);
                        if (i % (stop ? 6 : 30) != 0) continue;
                        camera.Render(); RenderTexture.active = target;
                        var pixels = new Texture2D(512, 512, TextureFormat.RGB24, false);
                        pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
                        File.WriteAllBytes(Path.Combine(folder, id + "_" + i.ToString("D3") + ".png"), pixels.EncodeToPNG());
                        Object.DestroyImmediate(pixels);
                    }
                    Object.DestroyImmediate(clip);
                }
                File.WriteAllText(Path.Combine(folder, "SourceTrajectories.csv"), csv.ToString());
                File.WriteAllText(Path.Combine(folder, "Sources.txt"), summary.ToString());
                Debug.Log("RODIN ORIGINAL STOP CANDIDATES reviewed seven takes at " + folder);
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                Object.DestroyImmediate(target); Object.DestroyImmediate(material); EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
