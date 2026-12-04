using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.EditorTools
{
    public static class RodinAnimationSetup
    {
        const string Standard = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV32/Quaternius_UAL1_Standard.fbx";
        const string Combat = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/KayKit_Medium_Combat.fbx";
        const string Advanced = "Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/Quaternius_UAL2_Standard.fbx";
        const string Output = "Assets/Wuxia/Resources/Wuxia/Rodin/Animations";

        [MenuItem("AFTERBEAT/Prepare Open Source Combat Clips")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            Copy(Combat, "Melee_1H_Attack_Slice_Horizontal", "Light", false);
            Copy(Combat, "Melee_1H_Attack_Slice_Diagonal", "Heavy", false);
            Copy(Advanced, "Armature|Sword_Regular_C", "BossSlam", false);
            Copy(Combat, "Melee_1H_Attack_Stab", "Thrust", false);
            Copy(Combat, "Melee_Blocking", "Guard", true);
            Copy(Combat, "Melee_Block_Hit", "Parry", false);
            Copy(Standard, "Armature|Roll", "Dodge", false);
            Copy(Standard, "Armature|Hit_Chest", "Hurt", false);
            Copy(Standard, "Armature|Death01", "Death", false);
            AssetDatabase.SaveAssets();
        }

        static void Copy(string source, string clipName, string destination, bool loop)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
            if (!clip || !clip.isHumanMotion) throw new InvalidOperationException("Missing Humanoid source " + clipName);
            string path = Output + "/" + destination + ".anim";
            var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (copy) EditorUtility.CopySerialized(clip, copy);
            else { copy = UnityEngine.Object.Instantiate(clip); AssetDatabase.CreateAsset(copy, path); }
            copy.name = destination;
            if (source == Standard || source == Advanced) RotateRootForward(copy);
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = loop;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionXZ = true;
            settings.keepOriginalPositionY = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionXZ = true;
            settings.loopBlendPositionY = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            EditorUtility.SetDirty(copy);
        }
        // Quaternius UAL1 exports its Humanoid body facing -Z; the duel uses +Z.
        internal static void RotateRootForward(AnimationClip clip)
        {
            AnimationCurve Curve(string property) => AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Animator), property));
            var x = Curve("RootQ.x"); var y = Curve("RootQ.y");
            var z = Curve("RootQ.z"); var w = Curve("RootQ.w");
            void Write(string property, AnimationCurve curve, float sign)
            {
                var keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value *= sign;
                    keys[i].inTangent *= sign;
                    keys[i].outTangent *= sign;
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), new AnimationCurve(keys));
            }
            Write("RootQ.x", z, 1); Write("RootQ.y", w, 1);
            Write("RootQ.z", x, -1); Write("RootQ.w", y, -1);
            Write("RootT.x", Curve("RootT.x"), -1);
            Write("RootT.z", Curve("RootT.z"), -1);
        }
    }
}
