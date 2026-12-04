using System.IO;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.EditorTools
{
    public static class WuxiaOpenGroundSetup
    {
        const string Root="Assets/Wuxia/Resources/Wuxia/Environment/OpenGround";
        [MenuItem("AFTERBEAT/Prepare Open Ground Material")]
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string texturePath=Root+"/Soil.png";
            var importer=AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if(!importer) throw new FileNotFoundException(texturePath);
            importer.textureType=TextureImporterType.Default;
            importer.textureShape=TextureImporterShape.Texture2D;
            importer.sRGBTexture=true; importer.mipmapEnabled=true;
            importer.maxTextureSize=2048; importer.wrapMode=TextureWrapMode.Repeat;
            importer.filterMode=FilterMode.Bilinear; importer.anisoLevel=8;
            importer.alphaSource=TextureImporterAlphaSource.None; importer.SaveAndReimport();
            string path=Root+"/Soil.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material) { material=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material,path); }
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_Metallic",0); material.SetFloat("_Smoothness",0);
            material.SetFloat("_SpecularHighlights",0); material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_EnvironmentReflections",0); material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.enableInstancing=true; EditorUtility.SetDirty(material); AssetDatabase.SaveAssets();
            Debug.Log("Open ground ready: knik1985 CC0 Text2.png, original bytes, flat handpainted soil.");
        }
    }
}
