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
        const string Rodin = "Assets/Wuxia/Editor/AnimationSources/RodinOfficialLocomotion.fbx";
        const string Output = "Assets/Wuxia/Resources/Wuxia/Rodin/Animations";

        [MenuItem("AFTERBEAT/Prepare Rodin Animations")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            PrepareRodinSource();
            Copy(Rodin, "Armature|human_000093", "Idle", true);
            Copy(Rodin, "Armature|human_000089", "Walk", true);
            Copy(Combat, "Melee_1H_Attack_Slice_Horizontal", "Light", false);
            Copy(Combat, "Melee_1H_Attack_Slice_Diagonal", "Heavy", false);
            Copy(Advanced, "Armature|Sword_Regular_C", "BossSlam", false);
            Copy(Combat, "Melee_1H_Attack_Stab", "Thrust", false);
            Copy(Combat, "Melee_Blocking", "Guard", true);
            Copy(Combat, "Melee_Block_Hit", "Parry", false);
            Copy(Standard, "Armature|Roll", "Dodge", false);
            Copy(Standard, "Armature|Hit_Chest", "Hurt", false);
            Copy(Standard, "Armature|Death01", "Death", false);
            var walking=AssetDatabase.LoadAssetAtPath<AnimationClip>(Output+"/Walk.anim");
            string mirrorPath=Output+"/WalkMirror.anim";
            var mirror=AssetDatabase.LoadAssetAtPath<AnimationClip>(mirrorPath);
            if(mirror) EditorUtility.CopySerialized(walking,mirror);
            else { mirror=UnityEngine.Object.Instantiate(walking); AssetDatabase.CreateAsset(mirror,mirrorPath); }
            mirror.name="WalkMirror";
            var mirrorSettings=AnimationUtility.GetAnimationClipSettings(mirror); mirrorSettings.mirror=true;
            AnimationUtility.SetAnimationClipSettings(mirror,mirrorSettings); EditorUtility.SetDirty(mirror);
            AssetDatabase.SaveAssets();
        }

        static void PrepareStopMotion()
        {
            const string source = "Assets/Wuxia/Editor/AnimationSources/RodinStopCandidatesGrounded.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .SingleOrDefault(c => c.name == "Armature|human_000106" && c.isHumanMotion);
            if (!clip) throw new InvalidOperationException("Prepare and review the original grounded Rodin stop source first.");
            var data = AssetDatabase.LoadAssetAtPath<RodinStopMotion>(Output + "/StopMotion.asset");
            if (!data) { data = ScriptableObject.CreateInstance<RodinStopMotion>(); AssetDatabase.CreateAsset(data, Output + "/StopMotion.asset"); }
            data.rootX = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"));
            data.rootZ = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.z"));
            if (data.rootX == null || data.rootZ == null) throw new InvalidOperationException("Original Rodin stop root curves are missing.");
            foreach (bool mirror in new[] { false, true })
            {
                string path = Output + (mirror ? "/StopMirror.anim" : "/Stop.anim");
                var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                bool editorPreview = File.Exists(path) && File.ReadAllText(path).Contains("--- !u!1108 ");
                if (!copy || editorPreview)
                {
                    // Never persist the Editor-only __preview__ native type (1108): it is
                    // stripped from standalone builds. Overwrite at the same path, retaining its meta.
                    string originalGuid = AssetDatabase.AssetPathToGUID(path);
                    copy = new AnimationClip();
                    EditorUtility.CopySerialized(clip, copy);
                    AssetDatabase.CreateAsset(copy, path);
                    if (!string.IsNullOrEmpty(originalGuid) && AssetDatabase.AssetPathToGUID(path) != originalGuid)
                        throw new InvalidOperationException("Stop clip GUID unexpectedly changed: " + path);
                }
                else EditorUtility.CopySerialized(clip, copy);
                copy.name = mirror ? "StopMirror" : "Stop";
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = false; settings.mirror = mirror;
                settings.keepOriginalOrientation = settings.keepOriginalPositionY = true;
                settings.loopBlendOrientation = settings.loopBlendPositionY = true;
                settings.keepOriginalPositionXZ = settings.loopBlendPositionXZ = false;
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                // One fixed source-specific floor-origin adjustment measured on the existing
                // target avatar. Existing Idle/CC0/BossSlam and global sole calibration stay intact.
                var yBinding = EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y");
                var curve = AnimationUtility.GetEditorCurve(copy, yBinding); var keys = curve.keys;
                for (int i = 0; i < keys.Length; i++) keys[i].value += .041869f / (1.12742364f * .912550f);
                AnimationUtility.SetEditorCurve(copy, yBinding, new AnimationCurve(keys));
                if (mirror) data.mirrored = copy; else data.normal = copy;
                EditorUtility.SetDirty(copy);
                if (!copy.isHumanMotion)
                    throw new InvalidOperationException("Stop export must be a runtime Humanoid AnimationClip: " + path);
                AssetDatabase.SaveAssetIfDirty(copy);
                if (!File.ReadAllText(path).Contains("--- !u!74 "))
                    throw new InvalidOperationException("Stop export native class must be AnimationClip (74): " + path);
            }
            data.firstPhase = .98f; data.lastPhase = .8f; data.duration = .3f;
            EditorUtility.SetDirty(data);
        }

        static void PrepareRodinSource()
        {
            AssetDatabase.ImportAsset(Rodin, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(Rodin) as ModelImporter;
            if (!importer) throw new InvalidOperationException("Missing original Rodin locomotion FBX.");
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var selected = importer.defaultClipAnimations.Where(c =>
                c.takeName == "Armature|human_000093" || c.takeName == "Armature|human_000089").ToArray();
            if (selected.Length != 2) throw new InvalidOperationException("Original Rodin Idle/Walking takes are missing.");
            foreach (var clip in selected)
            {
                clip.loopTime = true;
                if (clip.takeName == "Armature|human_000089")
                {
                    // Walking translates its Hips beneath a static source armature. Extract that
                    // planar body travel; baking it into the pose produces a ~1.85m loop snap.
                    clip.lockRootPositionXZ = false;
                    clip.keepOriginalPositionXZ = false;
                }
            }
            importer.clipAnimations = selected;
            importer.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Rodin).OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isHuman || !avatar.isValid)
                throw new InvalidOperationException("Rodin locomotion source requires a valid Humanoid Avatar.");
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
            if (source == Rodin && destination == "Walk")
            {
                settings.keepOriginalPositionXZ = false;
                settings.loopBlendPositionXZ = false;
            }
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
