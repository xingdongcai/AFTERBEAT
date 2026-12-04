using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>Mechanical sampling of documented combat clips onto a character's own Rodin skeleton.</summary>
    public static class RodinNativeCombatBake
    {
        static readonly HashSet<string> CombatNames = new(StringComparer.Ordinal)
            { "Light", "Heavy", "Thrust", "Guard", "Parry", "Dodge", "Hurt", "Death", "BossSlam" };
        static readonly string[] Properties = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
            "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w",
            "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };

        sealed class Track
        {
            public string path;
            public Transform donor;
            public Vector3 donorPosition, donorScale;
            public Vector3 sceneOriginOffset;
            public Quaternion donorRotation, previous;
            public bool hasPrevious;
            public readonly List<Keyframe>[] keys = Enumerable.Range(0,10).Select(_ => new List<Keyframe>()).ToArray();
        }

        [Serializable] sealed class Provenance
        {
            public string method = "Mechanical Humanoid-to-same-source Generic transform sampling; no authored motion curves.";
            public string sourcePath, sourceGuid, sourceName, donorPath, nativePath;
            public long sourceLocalId;
            public float duration, sourceFrameRate, minimumSampleRate = 60;
            public int sampleCount, transformCount;
            public bool humanoidFootIK = true, applyRootMotion = false;
            public float maximumBindPoseError;
            public string coordinates = "Same mesh bindposes/bone paths verified after the recorded rigid donor Y-origin conversion; copy sampled donor bone-local P/Q/S directly. Only known Armature/Mesh_0 fixed scene-root origin translation is removed. Imported default take poses are not bind rests and are never added to the action.";
            public string timing = "Forward original source time; union of original frame times and 60Hz, including exact end; no retiming, reversal or pose correction.";
            public string sourceProvenance = "Docs/WuxiaBossDuel/AssetProvenance.md (original CC0 source licensing remains authoritative).";
        }

        public static AnimationClip Bake(GameObject humanoidDonorPrefab, GameObject nativeTargetPrefab,
            AnimationClip source, string outputPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake combat in Edit Mode.");
            if (!humanoidDonorPrefab || !nativeTargetPrefab || !source || !source.isHumanMotion)
                throw new ArgumentException("A same-source Humanoid donor, Generic target and original Humanoid combat clip are required.");
            string action = Path.GetFileNameWithoutExtension(outputPath);
            if (!CombatNames.Contains(action)) throw new InvalidOperationException("This exporter never processes Idle/Walk/Run/Stop: " + action);
            if (!outputPath.StartsWith("Assets/",StringComparison.Ordinal) || !outputPath.EndsWith(".anim",StringComparison.Ordinal))
                throw new ArgumentException("Output must be an Assets/.../*.anim path.");
            if (source.length <= 0) throw new InvalidOperationException("Source clip has no duration.");
            var scene = EditorSceneManager.NewPreviewScene();
            PlayableGraph graph = default;
            AnimationClip baked = null;
            try
            {
                var donor = Object.Instantiate(humanoidDonorPrefab);
                var native = Object.Instantiate(nativeTargetPrefab);
                SceneManager.MoveGameObjectToScene(donor,scene); SceneManager.MoveGameObjectToScene(native,scene);
                var animator = donor.GetComponentInChildren<Animator>(true);
                var nativeAnimator = native.GetComponentInChildren<Animator>(true);
                if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                    throw new InvalidOperationException("Donor must contain its own valid Humanoid avatar.");
                if (!nativeAnimator || !nativeAnimator.avatar || !nativeAnimator.avatar.isValid || nativeAnimator.avatar.isHuman)
                    throw new InvalidOperationException("Target must contain its own valid Generic avatar.");
                // The setup passes raw FBX assets. Height, facing and floor normalization belong
                // to the runtime Visual parent, above this Animator and its clip-binding root.
                var tracks = MatchSkeletonBindings(animator.transform,nativeAnimator.transform,out float bindError);
                nativeAnimator.enabled = false;
                animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.enabled = true;
                graph = PlayableGraph.Create("Rodin CC0 mechanical combat bake");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var player = AnimationClipPlayable.Create(graph,source);
                player.SetSpeed(0); player.SetApplyFootIK(true); player.SetApplyPlayableIK(false);
                AnimationPlayableOutput.Create(graph,"Humanoid donor",animator).SetSourcePlayable(player);
                graph.Play();
                var times = SampleTimes(source);
                foreach (float time in times)
                {
                    // Reset only the sampling clone to the measured original rest before an
                    // absolute-time evaluation. No generated curve gets a grounding correction.
                    foreach (var track in tracks)
                    {
                        track.donor.localPosition=track.donorPosition;
                        track.donor.localRotation=track.donorRotation;
                        track.donor.localScale=track.donorScale;
                    }
                    player.SetTime(time); player.SetDone(false); graph.Evaluate(0);
                    foreach (var track in tracks) Record(track,time);
                }
                baked = new AnimationClip { name=action, frameRate=Mathf.Max(60,source.frameRate), legacy=false };
                foreach (var track in tracks) for(int channel=0;channel<Properties.Length;channel++)
                {
                    var curve=new AnimationCurve(track.keys[channel].ToArray());
                    for(int key=0;key<curve.length;key++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve,key,AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(curve,key,AnimationUtility.TangentMode.Linear);
                    }
                    AnimationUtility.SetEditorCurve(baked,EditorCurveBinding.FloatCurve(track.path,typeof(Transform),Properties[channel]),curve);
                }
                baked.EnsureQuaternionContinuity();
                var sourceSettings=AnimationUtility.GetAnimationClipSettings(source);
                var settings=AnimationUtility.GetAnimationClipSettings(baked);
                settings.startTime=0; settings.stopTime=source.length; settings.loopTime=sourceSettings.loopTime;
                settings.keepOriginalOrientation=true; settings.keepOriginalPositionXZ=true; settings.keepOriginalPositionY=true;
                settings.loopBlendOrientation=sourceSettings.loopBlendOrientation;
                settings.loopBlendPositionY=sourceSettings.loopBlendPositionY;
                settings.loopBlendPositionXZ=sourceSettings.loopBlendPositionXZ;
                AnimationUtility.SetAnimationClipSettings(baked,settings);
                AnimationUtility.SetAnimationEvents(baked,AnimationUtility.GetAnimationEvents(source));
                if(baked.isHumanMotion || AnimationUtility.GetCurveBindings(baked).Any(b=>b.type!=typeof(Transform)))
                    throw new InvalidOperationException("Baked clip must contain only Generic transform curves.");
                if(Mathf.Abs(baked.length-source.length)>.0001f)
                    throw new InvalidOperationException("Mechanical export changed source duration.");

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                var result=AssetDatabase.LoadAssetAtPath<AnimationClip>(outputPath);
                if(result) EditorUtility.CopySerialized(baked,result);
                else
                {
                    if(AssetDatabase.LoadMainAssetAtPath(outputPath)) throw new InvalidOperationException("Output is not an AnimationClip: "+outputPath);
                    AssetDatabase.CreateAsset(baked,outputPath); result=baked; baked=null;
                }
                EditorUtility.SetDirty(result); AssetDatabase.SaveAssetIfDirty(result);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source,out string sourceGuid,out long sourceId);
                var provenance=new Provenance { sourcePath=AssetDatabase.GetAssetPath(source),sourceGuid=sourceGuid,sourceLocalId=sourceId,
                    sourceName=source.name,donorPath=AssetDatabase.GetAssetPath(humanoidDonorPrefab),nativePath=AssetDatabase.GetAssetPath(nativeTargetPrefab),
                    duration=source.length,sourceFrameRate=source.frameRate,sampleCount=times.Count,transformCount=tracks.Count,
                    maximumBindPoseError=bindError };
                var importer=AssetImporter.GetAtPath(outputPath);
                if(importer) { importer.userData=JsonUtility.ToJson(provenance,true); AssetDatabase.WriteImportSettingsIfDirty(outputPath); }
                if(!File.ReadAllText(outputPath).Contains("--- !u!74 "))
                    throw new InvalidOperationException("Export must be runtime AnimationClip class 74, never Editor preview 1108: "+outputPath);
                Debug.Log($"RODIN GENERIC COMBAT {action}: {times.Count} forward samples, {tracks.Count} transforms, duration={source.length:R}, FootIK=True during donor retarget only, source={provenance.sourcePath}, target={provenance.nativePath}");
                return result;
            }
            finally
            {
                if(graph.IsValid())graph.Destroy();
                if(baked)Object.DestroyImmediate(baked);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static List<float> SampleTimes(AnimationClip source)
        {
            var times=new SortedSet<float>{0,source.length};
            foreach(float rate in new[]{60f,Mathf.Max(1,source.frameRate)})
                for(int frame=1;frame<Mathf.CeilToInt(source.length*rate);frame++)times.Add(frame/rate);
            return times.ToList();
        }

        static List<Track> MatchSkeletonBindings(Transform donorRoot,Transform nativeRoot,out float bindError)
        {
            Dictionary<string,Transform> Map(Transform root)
            {
                var result=new Dictionary<string,Transform>(StringComparer.Ordinal);
                foreach(var bone in root.GetComponentsInChildren<Transform>(true))
                {
                    string path=AnimationUtility.CalculateTransformPath(bone,root);
                    if(result.ContainsKey(path))throw new InvalidOperationException("Ambiguous duplicate transform path: "+path);
                    result.Add(path,bone);
                }
                return result;
            }
            var donor=Map(donorRoot);var native=Map(nativeRoot);
            if(donor.Count!=native.Count || native.Keys.Any(path=>!donor.ContainsKey(path)))
                throw new InvalidOperationException("Donor/target are not the same skeleton hierarchy; no name-only cross-character fallback is allowed.");
            var donorSkins=donorRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var nativeSkins=nativeRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(donorSkins.Sum(s=>s.sharedMesh?s.sharedMesh.vertexCount:0)!=nativeSkins.Sum(s=>s.sharedMesh?s.sharedMesh.vertexCount:0))
                throw new InvalidOperationException("Donor and target must derive from the same character mesh.");
            // Generic imports may expose the first take pose; Human imports expose another
            // reference pose. Neither is a reliable bind rest. Compare the actual mesh-to-bone
            // bind matrices, where the donor's rigid world-origin translation cancels out.
            // The grounded FBX donor shifts its cluster bind origins by this same rigid Y offset.
            // Bone-local axes and vertex arrays are unchanged; compare the known translated matrices,
            // never the differing imported first-frame poses.
            Vector3 originDelta = donor["Armature"].localPosition - native["Armature"].localPosition;
            if (Mathf.Abs(originDelta.x) > 1e-5f || Mathf.Abs(originDelta.z) > 1e-5f)
                throw new InvalidOperationException("Only the recorded vertical donor origin is supported.");
            Matrix4x4 bindOrigin = Matrix4x4.Translate(originDelta);
            bindError=0;
            if(donorSkins.Length==0 || donorSkins.Length!=nativeSkins.Length)
                throw new InvalidOperationException("Same-source skin bindings are required.");
            foreach(var skin in donorSkins)
            {
                string skinPath=AnimationUtility.CalculateTransformPath(skin.transform,donorRoot);
                var target=nativeSkins.SingleOrDefault(s=>AnimationUtility.CalculateTransformPath(s.transform,nativeRoot)==skinPath);
                if(!target || !skin.sharedMesh || !target.sharedMesh)
                    throw new InvalidOperationException("Missing same-source skin: "+skinPath);
                var sourceBinds=skin.sharedMesh.bindposes;var targetBinds=target.sharedMesh.bindposes;
                if(sourceBinds.Length!=skin.bones.Length || targetBinds.Length!=target.bones.Length || sourceBinds.Length!=targetBinds.Length)
                    throw new InvalidOperationException("Skin bindpose/bone counts differ: "+skinPath);
                var targetIndices=new Dictionary<string,int>(StringComparer.Ordinal);
                for(int i=0;i<target.bones.Length;i++)targetIndices.Add(AnimationUtility.CalculateTransformPath(target.bones[i],nativeRoot),i);
                for(int i=0;i<skin.bones.Length;i++)
                {
                    string path=AnimationUtility.CalculateTransformPath(skin.bones[i],donorRoot);
                    if(!targetIndices.TryGetValue(path,out int targetIndex))throw new InvalidOperationException("Missing bind bone: "+path);
                    Matrix4x4 expected = bindOrigin * targetBinds[targetIndex];
                    for(int element=0;element<16;element++)bindError=Mathf.Max(bindError,Mathf.Abs(sourceBinds[i][element]-expected[element]));
                }
            }
            Debug.Log($"RODIN GENERIC BIND CHECK: maxMatrixError={bindError:R}, skins={donorSkins.Length}");
            if(bindError>1e-5f)throw new InvalidOperationException("Same-source bind matrices differ; refusing coordinate guess. maxError="+bindError.ToString("R"));
            var result=new List<Track>();
            Vector3? sceneOffset=null;
            foreach(var pair in native.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                var d=donor[pair.Key];var n=pair.Value;
                bool sceneRoot=d==donorRoot || d.parent==donorRoot;
                Vector3 offset=Vector3.zero;
                if(sceneRoot)
                {
                    if(Quaternion.Angle(d.localRotation,n.localRotation)>.05f || (d.localScale-n.localScale).sqrMagnitude>1e-8f)
                        throw new InvalidOperationException("Scene-root rotation/scale mismatch at "+pair.Key);
                    offset=d.localPosition-n.localPosition;
                    if(Mathf.Abs(offset.x)>1e-5f || Mathf.Abs(offset.z)>1e-5f)
                        throw new InvalidOperationException("Unexpected non-Y origin conversion at "+pair.Key);
                    if(d!=donorRoot)
                    {
                        if(pair.Key!="Armature" && pair.Key!="Mesh_0")
                            throw new InvalidOperationException("Unexpected translated scene root: "+pair.Key);
                        if(sceneOffset.HasValue && (sceneOffset.Value-offset).sqrMagnitude>1e-10f)
                            throw new InvalidOperationException("Skeleton and mesh scene-root origin shifts differ.");
                        sceneOffset=offset;
                    }
                }
                if(Mathf.Abs(d.localScale.x*d.localScale.y*d.localScale.z)<1e-12f)
                    throw new InvalidOperationException("Zero rest scale at "+pair.Key);
                result.Add(new Track { path=pair.Key,donor=d,donorPosition=d.localPosition,donorRotation=d.localRotation,donorScale=d.localScale,
                    sceneOriginOffset=offset });
            }
            return result;
        }

        static void Record(Track track,float time)
        {
            Vector3 p=track.donor.localPosition-track.sceneOriginOffset;
            Quaternion q=track.donor.localRotation.normalized;
            if(track.hasPrevious && Quaternion.Dot(track.previous,q)<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
            track.previous=q;track.hasPrevious=true;
            Vector3 s=track.donor.localScale;
            var values=new[]{p.x,p.y,p.z,q.x,q.y,q.z,q.w,s.x,s.y,s.z};
            for(int i=0;i<values.Length;i++)
            {
                if(float.IsNaN(values[i])||float.IsInfinity(values[i]))throw new InvalidOperationException("Non-finite sampled transform: "+track.path);
                track.keys[i].Add(new Keyframe(time,values[i]));
            }
        }
    }
}
