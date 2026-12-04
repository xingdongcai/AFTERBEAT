using System.IO;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.EditorTools
{
    public static class WuxiaOutdoorMaterials
    {
        const string Root="Assets/Wuxia/Resources/Wuxia/Environment/OutdoorPainted";
        [MenuItem("AFTERBEAT/Prepare Outdoor Painted Materials")]
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(string name in new[]{"Stone","Rock","Sky"})
            {
                string path=Root+"/"+name+"Painted.png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(!importer)throw new FileNotFoundException(path);
                importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;
                importer.maxTextureSize=name=="Sky"?4096:2048;
                importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Repeat;
                importer.filterMode=FilterMode.Bilinear;importer.anisoLevel=name=="Sky"?1:8;
                importer.alphaSource=TextureImporterAlphaSource.None;importer.SaveAndReimport();
                string matPath=Root+"/"+name+"Painted.mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                var shader=name=="Sky"?Resources.Load<Shader>("Clockyard/ClockyardBackdrop"):Shader.Find("Universal Render Pipeline/Lit");
                if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,matPath);}else material.shader=shader;
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                material.SetColor("_BaseColor",Color.white);
                if(name!="Sky")
                {
                    material.SetFloat("_Metallic",0);material.SetFloat("_Smoothness",.045f);
                    material.SetFloat("_SpecularHighlights",0);material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    material.SetFloat("_EnvironmentReflections",0);material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    material.DisableKeyword("_NORMALMAP");material.SetFloat("_Cull",2);
                }
                material.enableInstancing=true;EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
