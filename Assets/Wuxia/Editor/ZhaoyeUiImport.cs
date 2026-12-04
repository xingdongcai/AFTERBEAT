using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.EditorTools
{
    public sealed class ZhaoyeUiImport : AssetPostprocessor
    {
        const string Folder = "Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/";
        const string ResourceRoot = "Wuxia/UI/Zhaoye/";
        const string ReportPath = "Docs/UI-Zhaoye-v1/source/unity-resource-validation.json";
        static readonly string[] TextureNames = {
            "title-background", "logo-zhaoye", "sword-seal", "menu-default", "menu-focus", "menu-pressed", "menu-disabled",
            "panel-dark", "divider", "keycap", "icon-light", "icon-heavy", "icon-guard", "icon-dodge", "icon-sword", "icon-warning",
            "health-frame", "health-fill", "boss-frame", "boss-fill", "gold-fill"
        };
        static readonly string[] FontNames = { "ZhiMangXing-Regular", "NotoSansSC-Regular" };

        static readonly string[] ShaderNames = { "ZhaoyeUiTexture", "ZhaoyeInkText" };

        [Serializable]
        sealed class Probe
        {
            public string stage, assetPath, resourcePath, guid, importer, mainAssetType, databaseType, resourceType, untypedResourceType, loadedResourcePath;
            public bool sourceExists, passed, textureSrgb, shaderSupported, shaderHasErrors;
            public string textureType, textureShape, npotScale;
            public int width, height;
        }
        [Serializable]
        sealed class Report
        {
            public string unityVersion, projectPath, checkedUtc;
            public bool passed, forcedUiReimport;
            public List<string> importErrors = new List<string>();
            public List<Probe> probes = new List<Probe>();
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            // The explicit UI shader samples sRGB PNGs into linear RGB. Do not use
            // the legacy GUI texture importer or its implicit gamma conversion.
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = assetPath.EndsWith("title-background.png",StringComparison.Ordinal) ? 2048 : 1024;
        }

        [MenuItem("AFTERBEAT/Validate Zhaoye UI Resources")]
        public static void ValidateResources() => Validate(false);

        [MenuItem("AFTERBEAT/Reimport Zhaoye UI Resources")]
        public static void ReimportResources()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before reimporting Zhaoye UI resources.");
            Validate(true);
        }

        static void Validate(bool forceUiReimport)
        {
            var report = new Report {
                unityVersion = Application.unityVersion, projectPath = Application.dataPath,
                checkedUtc = DateTime.UtcNow.ToString("o")
            };
            bool passed = ProbeAll("before", report);
            if ((forceUiReimport || !passed) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // No global Refresh/StartAssetEditing: only this UI's concrete PNG/TTF paths.
                report.forcedUiReimport = true;
                foreach (string id in TextureNames) Reimport(Folder + id + ".png", report);
                foreach (string id in FontNames) Reimport(Folder + id + ".ttf", report);
                foreach (string id in ShaderNames) Reimport(Folder + id + ".shader", report);
                passed = ProbeAll("after-synchronous-ui-import", report);
            }
            report.passed = passed && report.importErrors.Count == 0;
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            if (!report.passed)
                throw new InvalidOperationException("ZHAOYE UI resource validation failed. AssetDatabase and Resources results are in " + ReportPath + ". No editor-only loading fallback is accepted as a runtime pass.");
            Debug.Log("ZHAOYE UI PASS: 21 textures, 2 Chinese fonts and 2 explicit UI shaders load through both AssetDatabase and Resources at matching paths. Report: " + ReportPath);
        }

        static void Reimport(string path, Report report)
        {
            if (!File.Exists(path)) { report.importErrors.Add("Missing source: " + path); return; }
            try { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport); }
            catch (Exception ex) { report.importErrors.Add(path + ": " + ex.Message); }
        }

        static bool ProbeAll(string stage, Report report)
        {
            bool passed = true;
            foreach (string id in TextureNames) passed &= ProbeAsset<Texture2D>(id, ".png", stage, report);
            foreach (string id in FontNames) passed &= ProbeAsset<Font>(id, ".ttf", stage, report);
            foreach (string id in ShaderNames) passed &= ProbeAsset<Shader>(id, ".shader", stage, report);
            return passed;
        }

        static bool ProbeAsset<T>(string id, string extension, string stage, Report report) where T : UnityEngine.Object
        {
            string path = Folder + id + extension, resourcePath = ResourceRoot + id;
            T direct = AssetDatabase.LoadAssetAtPath<T>(path);
            T runtime = Resources.Load<T>(resourcePath);
            UnityEngine.Object untyped = Resources.Load(resourcePath);
            var importer = AssetImporter.GetAtPath(path);
            var probe = new Probe {
                stage = stage, assetPath = path, resourcePath = resourcePath, guid = AssetDatabase.AssetPathToGUID(path),
                sourceExists = File.Exists(path), importer = importer ? importer.GetType().FullName : "null",
                mainAssetType = AssetDatabase.GetMainAssetTypeAtPath(path)?.FullName ?? "null",
                databaseType = direct ? direct.GetType().FullName : "null", resourceType = runtime ? runtime.GetType().FullName : "null",
                untypedResourceType = untyped ? untyped.GetType().FullName : "null",
                loadedResourcePath = runtime ? AssetDatabase.GetAssetPath(runtime) : untyped ? AssetDatabase.GetAssetPath(untyped) : "null"
            };
            if (runtime is Texture2D texture) { probe.width = texture.width; probe.height = texture.height; }
            probe.passed = direct && runtime && direct == runtime && string.Equals(probe.loadedResourcePath, path, StringComparison.Ordinal);
            if (importer is TextureImporter textureImporter)
            {
                probe.textureType = textureImporter.textureType.ToString();
                probe.textureShape = textureImporter.textureShape.ToString();
                probe.textureSrgb = textureImporter.sRGBTexture;
                probe.npotScale = textureImporter.npotScale.ToString();
                probe.passed &= textureImporter.textureType == TextureImporterType.Default
                    && textureImporter.textureShape == TextureImporterShape.Texture2D
                    && textureImporter.sRGBTexture && textureImporter.npotScale == TextureImporterNPOTScale.None;
            }
            if (runtime is Shader shader)
            {
                probe.shaderSupported = shader.isSupported;
                probe.shaderHasErrors = ShaderUtil.ShaderHasError(shader);
                probe.passed &= probe.shaderSupported && !probe.shaderHasErrors;
            }
            report.probes.Add(probe);
            Debug.Log("ZHAOYE UI PROBE " + JsonUtility.ToJson(probe));
            return probe.passed;
        }
    }
}
