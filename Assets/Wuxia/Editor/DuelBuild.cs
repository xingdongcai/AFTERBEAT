using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace MidnightMusicRoom.EditorTools
{
    public static class DuelBuild
    {
        public const string Scene="Assets/Scenes/WuxiaBossDuel.unity";
        [MenuItem("AFTERBEAT/Play Wuxia Boss Duel")]
        public static void Play()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.OpenScene(Scene);
            EditorApplication.EnterPlaymode();
        }
        [MenuItem("AFTERBEAT/Build Wuxia Boss Duel for macOS")]
        public static void Build()
        {
            string original=PlayerSettings.productName;
            try
            {
                PlayerSettings.productName="AFTERBEAT - Water Court";
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{Scene}, locationPathName="Builds/WuxiaBossDuel.app",
                    target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
                if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Wuxia build failed");
            }
            finally { PlayerSettings.productName=original; AssetDatabase.SaveAssets(); }
        }
    }
}
