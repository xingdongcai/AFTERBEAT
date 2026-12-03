using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>Prepares independently generated Rodin assets for the water court.</summary>
    [InitializeOnLoad]
    public static class RodinAssetSetup
    {
        public const string Root = "Assets/Wuxia/Resources/Wuxia/Rodin";
        const string CommandPath = "/tmp/afterbeat-rodin-command.json";
        const string ResultPath = "/tmp/afterbeat-rodin-result.json";
        static readonly string[] Roles = { "Hero", "Boss", "Maple", "Lantern", "Flag", "Rocks", "Steps", "Sword", "RocksWide", "RocksTall" };
        static readonly float[] Heights = { 1.78f, 1.87f, 5.8f, 2f, 3.8f, 2.2f, .65f, 1.06f, 1.1f, 2.8f };
        static double nextCheck;
        [Serializable] sealed class Command { public string action; public string menuPath; }
        [Serializable] sealed class Result { public bool success; public string action; public string message; }

        static RodinAssetSetup() { EditorApplication.update += ProcessCommand; }

        static void ProcessCommand()
        {
            if (EditorApplication.timeSinceStartup < nextCheck || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            nextCheck = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(CommandPath)) return;
            var command = JsonUtility.FromJson<Command>(File.ReadAllText(CommandPath));
            File.Delete(CommandPath);
            try
            {
                if(command.action=="stop")
                {
                    EditorApplication.ExitPlaymode();
                    File.WriteAllText(ResultPath, JsonUtility.ToJson(new Result {success=true,action="stop",message="Exiting Play Mode"},true));
                    return;
                }
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before preparing assets.");
                switch (command.action)
                {
                    case "prepare": Prepare(); break;
                    case "build": DuelBuild.Build(); break;
                    case "refresh": AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); break;
                    case "open": EditorSceneManager.OpenScene(DuelBuild.Scene); break;
                    case "menu":
                        if (!EditorApplication.ExecuteMenuItem(command.menuPath)) throw new InvalidOperationException("Menu item could not run.");
                        break;
                    default: throw new ArgumentException("Unknown Rodin editor action.");
                }
                File.WriteAllText(ResultPath, JsonUtility.ToJson(new Result { success = true, action = command.action, message = "Completed" }, true));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                File.WriteAllText(ResultPath, JsonUtility.ToJson(new Result { success = false, action = command.action, message = exception.ToString() }, true));
            }
        }

        [MenuItem("AFTERBEAT/Prepare Rodin Assets")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before preparing Rodin assets.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int count = 0;
            for (int i = 0; i < Roles.Length; i++)
            {
                string folder = Root + "/" + Roles[i];
                if (!Directory.Exists(folder)) continue;
                var paths = Directory.GetFiles(folder, "*.fbx", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(path => Path.GetFileName(path).IndexOf("rig", StringComparison.OrdinalIgnoreCase) >= 0)
                    .ThenBy(path => path, StringComparer.Ordinal).ToArray();
                if (paths.Length == 0 || (i < 2 && !Path.GetFileName(paths[0]).Contains("Rig"))) continue;
                PrepareModel(paths[0].Replace('\\', '/'), Roles[i], Heights[i], i < 2);
                count++;
            }
            RodinAnimationSetup.Prepare();
            AssetDatabase.SaveAssets();
            Debug.Log("Prepared " + count + " Rodin asset prefabs.");
        }

        static void PrepareModel(string path, string role, float height, bool human)
        {
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            string textures = folder + "/Textures";
            Directory.CreateDirectory(textures);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importCameras = importer.importLights = false;
            importer.optimizeGameObjects = false;
            importer.importAnimation = human;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.animationType = human ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (human) importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.ExtractTextures(textures);
            importer.SaveAndReimport();
            if (human)
            {
                // Rodin's Unity template includes both a scene Root and the anatomical Hips.
                // Unity's automatic mapper can choose Root, which doubles the pelvis offset.
                var description = importer.humanDescription;
                if (description.skeleton.Any(bone => bone.name == "Hips"))
                {
                    int hip = Array.FindIndex(description.human, bone => bone.humanName == "Hips");
                    if (hip >= 0 && description.human[hip].boneName != "Hips")
                    {
                        description.human[hip].boneName = "Hips";
                        importer.humanDescription = description;
                        importer.SaveAndReimport();
                    }
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureTextures(folder);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var wrapper = new GameObject(role);
            try
            {
                var correction = new GameObject("Visual").transform;
                correction.SetParent(wrapper.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.name = "RodinModel";
                model.transform.SetParent(correction, false);
                var animator = model.GetComponent<Animator>();
                if (human)
                {
                    if (!animator) animator = model.AddComponent<Animator>();
                    animator.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    if (!animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                        throw new InvalidOperationException(role + " requires a valid Rodin Humanoid rig. Source: " + path);
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    // Shoulder cross product resolves the imported character's facing direction.
                    var left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    var facing = Vector3.Cross(right.position - left.position, Vector3.up);
                    facing.y = 0;
                    if (facing.sqrMagnitude > .001f)
                        correction.rotation = Quaternion.FromToRotation(facing.normalized, Vector3.forward);
                    // The final stripped Rodin human rigs face opposite their shoulder basis.
                    // Front/back reference renders verify this 180-degree mesh correction.
                    correction.rotation = Quaternion.Euler(0, 180, 0) * correction.rotation;
                }
                if (role == "Sword")
                {
                    var bounds = BoundsOf(model);
                    Vector3 axis = bounds.size.x > bounds.size.y && bounds.size.x > bounds.size.z ? Vector3.right :
                        bounds.size.z > bounds.size.y ? Vector3.forward : Vector3.up;
                    correction.rotation = Quaternion.Euler(0, 0, 180) * Quaternion.FromToRotation(axis, Vector3.up);
                }
                var originalBounds = BoundsOf(model);
                if (originalBounds.size.y < .00001f) throw new InvalidOperationException("Empty bounds for " + role);
                correction.localScale = Vector3.one * (height / originalBounds.size.y);
                var scaled = BoundsOf(model);
                correction.position -= new Vector3(scaled.center.x, scaled.min.y, scaled.center.z);
                if (role == "Sword") correction.position -= Vector3.up * .16f;
                RemapMaterials(model, folder, role);
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) renderer.updateWhenOffscreen = true;
                PrefabUtility.SaveAsPrefabAsset(wrapper, folder + "/" + role + ".prefab");
                Debug.Log("RODIN READY " + role + " height=" + height + " humanoid=" + human);
            }
            finally { Object.DestroyImmediate(wrapper); }
        }

        static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Model has no mesh renderer.");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void ConfigureTextures(string folder)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer) continue;
                bool normal = name.Contains("normal");
                bool linear = normal || name.Contains("rough") || name.Contains("metal") || name.Contains("occlusion");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !linear;
                importer.maxTextureSize = 2048;
                importer.isReadable = name.Contains("rough") || name.Contains("metal") || name.Contains("diffuse");
                importer.SaveAndReimport();
            }
        }

        static Texture FindTexture(string folder, params string[] words)
        {
            var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => Path.GetDirectoryName(path).Replace('\\', '/') == folder ? 0 : 1)
                .ThenBy(path => path, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!name.StartsWith("urp_") && words.Any(name.Contains)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        static Texture2D SaveMap(Texture2D texture, string path, bool srgb)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D CreateMetallicSmoothness(string folder, string output)
        {
            var metal = FindTexture(folder, "metallic") as Texture2D;
            var rough = FindTexture(folder, "roughness") as Texture2D;
            if (!metal && !rough) return null;
            var source = metal ? metal : rough;
            int width = source.width, height = source.height;
            var map = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            var colors = new Color[width * height];
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) / width, v = (y + .5f) / height;
                float metallic = metal ? metal.GetPixelBilinear(u, v).r : 0;
                float smoothness = rough ? 1 - rough.GetPixelBilinear(u, v).r : .18f;
                colors[y * width + x] = new Color(metallic, 0, 0, smoothness);
            }
            map.SetPixels(colors); map.Apply();
            return SaveMap(map, output + "/URP_MetallicSmoothness.png", false);
        }

        static Texture2D CreateLampEmission(string folder, string output)
        {
            var albedo = FindTexture(folder, "diffuse", "basecolor", "albedo") as Texture2D;
            if (!albedo || !albedo.isReadable) return null;
            var map = new Texture2D(albedo.width, albedo.height, TextureFormat.RGBA32, false);
            var colors = albedo.GetPixels();
            for (int i = 0; i < colors.Length; i++)
            {
                Color c = colors[i];
                float brightness = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, .9f, c.r));
                float warmth = Mathf.Clamp01((c.r - c.b) * 5) * Mathf.Clamp01(c.g * 2);
                colors[i] = c * brightness * warmth;
            }
            map.SetPixels(colors); map.Apply();
            return SaveMap(map, output + "/URP_LampEmission.png", true);
        }

        static void RemapMaterials(GameObject model, string folder, string role)
        {
            string materialFolder = folder + "/Materials";
            Directory.CreateDirectory(materialFolder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader missing.");
            var metallic = CreateMetallicSmoothness(folder, materialFolder);
            var emission = role == "Lantern" ? CreateLampEmission(folder, materialFolder) : null;
            var remapped = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (!source) continue;
                    if (!remapped.TryGetValue(source, out var material))
                    {
                        string safeName = string.Concat(source.name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));
                        string destination = materialFolder + "/" + safeName + ".mat";
                        material = AssetDatabase.LoadAssetAtPath<Material>(destination);
                        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, destination); }
                        material.shader = shader;
                        Texture albedo = source.mainTexture ? source.mainTexture : FindTexture(folder, "basecolor", "base_color", "albedo", "diffuse");
                        material.SetColor("_BaseColor", Color.white);
                        material.SetTexture("_BaseMap", albedo);
                        var normal = FindTexture(folder, "normal");
                        if (normal) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
                        material.SetFloat("_Smoothness", role == "Sword" ? .5f : .18f);
                        material.SetFloat("_Metallic", role == "Sword" ? .65f : 0);
                        if (metallic)
                        {
                            material.SetTexture("_MetallicGlossMap", metallic);
                            material.SetFloat("_Metallic", 1);
                            material.SetFloat("_Smoothness", 1);
                            material.EnableKeyword("_METALLICSPECGLOSSMAP");
                        }
                        if (role == "Maple") material.SetFloat("_Cull", 0);
                        if (emission)
                        {
                            material.EnableKeyword("_EMISSION");
                            material.SetTexture("_EmissionMap", emission);
                            material.SetColor("_EmissionColor", new Color(1,.75f,.45f) * 2.4f);
                        }
                        EditorUtility.SetDirty(material);
                        remapped.Add(source, material);
                    }
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
        }
    }
}
