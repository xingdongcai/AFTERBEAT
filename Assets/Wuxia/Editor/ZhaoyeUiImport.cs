using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.EditorTools
{
    public sealed class ZhaoyeUiImport : AssetPostprocessor
    {
        const string Folder = "Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = assetPath.EndsWith("title-background.png",StringComparison.Ordinal) ? 2048 : 1024;
        }

        [MenuItem("AFTERBEAT/Validate Zhaoye UI Resources")]
        public static void ValidateResources()
        {
            string[] required = { "title-background", "logo-zhaoye", "sword-seal", "menu-default", "menu-focus", "menu-pressed", "menu-disabled", "panel-dark", "divider", "keycap", "icon-light", "icon-heavy", "icon-guard", "icon-dodge" };
            foreach (var id in required)
                if (!Resources.Load<Texture2D>("Wuxia/UI/Zhaoye/"+id)) throw new Exception("Missing Zhaoye UI texture: "+id);
            foreach (var id in new[]{"MaShanZheng-Regular","NotoSansSC-Regular"})
                if (!Resources.Load<Font>("Wuxia/UI/Zhaoye/"+id)) throw new Exception("Missing Zhaoye UI font: "+id);
            Debug.Log("ZHAOYE UI PASS: 14 required textures and both Chinese fonts available. Controller integration and Play Mode flow must also be validated.");
        }
    }
}
