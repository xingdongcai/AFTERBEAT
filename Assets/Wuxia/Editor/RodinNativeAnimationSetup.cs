using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>Imports each character's own Rodin model, skeleton and complete native takes.</summary>
    public static class RodinNativeAnimationSetup
    {
        public const string SourceFolder = "Assets/Wuxia/Editor/AnimationSources/Native";
        const string ResourceRoot = "Assets/Wuxia/Resources/Wuxia/Rodin";
        const string AnimationRoot = ResourceRoot + "/Animations";
        static readonly string[] Names = { "Idle", "Walk", "Light", "Heavy", "Thrust", "Guard", "Dodge", "Hurt", "Death", "Parry", "BossSlam", "Run" };
        [Serializable] sealed class TravelMetrics { public string role, sourceSha256; public float walkSpeed, runSpeed; }

        // Historical travel reference only: never run this on the in-place export.
        public static void RecordTravelMetrics()
        {
            foreach(string role in new[]{"Hero","Boss"})
            {
                string path=SourceFolder+"/"+role+"NativeReviewRaw.fbx";
                var raw=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try {
                    foreach(var animator in raw.GetComponentsInChildren<Animator>()) animator.enabled=false;
                    FindTake(path,"human_000093").SampleAnimation(raw,0);
                    float scale=(role=="Hero"?1.78f:1.87f)/SkinBounds(raw).size.y;
                    var hips=raw.GetComponentsInChildren<Transform>().Single(t=>t.name=="Hips");
                    float Speed(string id){var clip=FindTake(path,id);clip.SampleAnimation(raw,0);var start=hips.position;clip.SampleAnimation(raw,clip.length);var delta=hips.position-start;delta.y=0;return delta.magnitude/clip.length*scale;}
                    var data=new TravelMetrics{role=role,walkSpeed=Speed("human_000089"),runSpeed=Speed("human_000067"),sourceSha256=BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant()};
                    if(data.walkSpeed<.5f || data.runSpeed<2f) throw new InvalidOperationException("Travel metrics require the archived traveling source, not in-place clips.");
                    File.WriteAllText(SourceFolder+"/"+role+"Travel.json",JsonUtility.ToJson(data,true));
                }finally{Object.DestroyImmediate(raw);}
            }
        }

        [Serializable] sealed class RestRow
        {
            public string path;
            public Vector3 donorPosition, nativePosition, donorScale, nativeScale, donorWorld, nativeWorld;
            public Quaternion donorRotation, nativeRotation;
            public float rotationDelta;
        }
        [Serializable] sealed class BindRow { public string path; public float[] donor, native; }
        [Serializable] sealed class SkinRow
        {
            public string path;
            public Vector3 donorBoundsCenter, nativeBoundsCenter, donorBoundsSize, nativeBoundsSize;
            public Vector3[] donorVertices, nativeVertices;
            public Vector3 vertexDeltaMinimum, vertexDeltaMaximum;
            public float[] donorMeshWorld, nativeMeshWorld;
            public BindRow[] binds;
        }
        [Serializable] sealed class RestReport { public string role; public RestRow[] bones; public SkinRow[] skins; }

        [MenuItem("AFTERBEAT/Dump Rodin Native Rest")]
        public static void DumpRest()
        {
            string output = "Docs/WuxiaBossDuel/NativeLocomotion";
            Directory.CreateDirectory(output);
            foreach (string role in new[] { "Hero", "Boss" })
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFolder + "/" + role + "Native.fbx");
                var donorSource = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFolder + "/" + role + "NativeCombatDonor.fbx");
                if (!source || !donorSource) continue;
                var native = Object.Instantiate(source); var donor = Object.Instantiate(donorSource);
                try
                {
                    foreach (var animator in native.GetComponentsInChildren<Animator>()) animator.enabled = false;
                    foreach (var animator in donor.GetComponentsInChildren<Animator>()) animator.enabled = false;
                    var donorBones = donor.GetComponentsInChildren<Transform>().ToDictionary(t => AnimationUtility.CalculateTransformPath(t, donor.transform));
                    var rows = new List<RestRow>();
                    foreach (var n in native.GetComponentsInChildren<Transform>())
                    {
                        string path = AnimationUtility.CalculateTransformPath(n, native.transform);
                        if (!donorBones.TryGetValue(path, out var d)) throw new InvalidOperationException("Donor missing " + path);
                        rows.Add(new RestRow { path = path, donorPosition = d.localPosition, nativePosition = n.localPosition,
                            donorScale = d.localScale, nativeScale = n.localScale, donorRotation = d.localRotation,
                            nativeRotation = n.localRotation, donorWorld = d.position, nativeWorld = n.position,
                            rotationDelta = Quaternion.Angle(d.localRotation, n.localRotation) });
                    }
                    float[] Matrix(Matrix4x4 matrix) => Enumerable.Range(0, 16).Select(i => matrix[i]).ToArray();
                    var skinRows = new List<SkinRow>();
                    foreach (var n in native.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        string path = AnimationUtility.CalculateTransformPath(n.transform, native.transform);
                        var d = donor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => AnimationUtility.CalculateTransformPath(s.transform, donor.transform) == path);
                        var nv = n.sharedMesh.vertices; var dv = d.sharedMesh.vertices;
                        var min = Vector3.one * float.PositiveInfinity; var max = Vector3.one * float.NegativeInfinity;
                        if (nv.Length != dv.Length) throw new InvalidOperationException("Mesh vertex count differs at " + path);
                        for (int i = 0; i < nv.Length; i++) { var delta = dv[i] - nv[i]; min = Vector3.Min(min, delta); max = Vector3.Max(max, delta); }
                        var donorBind = d.bones.Select((bone, i) => new { path = AnimationUtility.CalculateTransformPath(bone, donor.transform), matrix = d.sharedMesh.bindposes[i] }).ToDictionary(b => b.path, b => b.matrix);
                        var binds = n.bones.Select((bone, i) => new BindRow { path = AnimationUtility.CalculateTransformPath(bone, native.transform), native = Matrix(n.sharedMesh.bindposes[i]) }).ToArray();
                        foreach (var bind in binds) bind.donor = Matrix(donorBind[bind.path]);
                        skinRows.Add(new SkinRow { path = path, donorBoundsCenter = d.sharedMesh.bounds.center, nativeBoundsCenter = n.sharedMesh.bounds.center,
                            donorBoundsSize = d.sharedMesh.bounds.size, nativeBoundsSize = n.sharedMesh.bounds.size,
                            donorVertices = dv.Take(8).ToArray(), nativeVertices = nv.Take(8).ToArray(), vertexDeltaMinimum = min, vertexDeltaMaximum = max,
                            donorMeshWorld = Matrix(d.transform.localToWorldMatrix), nativeMeshWorld = Matrix(n.transform.localToWorldMatrix), binds = binds });
                    }
                    File.WriteAllText(output + "/" + role + "RestAudit.json", JsonUtility.ToJson(new RestReport { role = role, bones = rows.ToArray(), skins = skinRows.ToArray() }, true));
                }
                finally { Object.DestroyImmediate(native); Object.DestroyImmediate(donor); }
            }
            Debug.Log("Dumped native/derived rest transforms without sampling or changing assets.");
        }

        [MenuItem("AFTERBEAT/Prepare Rodin Native Animations")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before preparing the native Rodin models.");
            foreach (string role in new[] { "Hero", "Boss" })
                if (!File.Exists(SourceFolder + "/" + role + "Native.fbx"))
                    throw new FileNotFoundException("The complete same-character Rodin output is required: " + role);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PrepareRole("Hero", 1.78f);
            PrepareRole("Boss", 1.87f);
            AssetDatabase.SaveAssets();
            Debug.Log("Prepared same-character Rodin Generic models, full forward in-place Idle/Walking/Running and mechanical CC0 combat clips.");
        }

        static void PrepareRole(string role, float targetHeight)
        {
            string sourcePath = SourceFolder + "/" + role + "Native.fbx";
            string folder = ResourceRoot + "/" + role;
            string output = folder + "/NativeAnimations";
            Directory.CreateDirectory(output);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(sourcePath);

            // Measure the original take on its own untouched hierarchy. No Humanoid retarget,
            // time reversal, masks, mirrored pose selection or per-bone offsets are involved.
            ConfigureGeneric(importer, false);
            var raw = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath));
            SourceMeasure measure;
            try
            {
                foreach (var animator in raw.GetComponentsInChildren<Animator>()) animator.enabled = false;
                var idle = FindTake(sourcePath, "human_000093");
                var walk = FindTake(sourcePath, "human_000089");
                var run = FindTake(sourcePath, "human_000067");
                idle.SampleAnimation(raw, 0);
                var bounds = SkinBounds(raw);
                var hips = raw.GetComponentsInChildren<Transform>().Single(t => t.name == "Hips");
                walk.SampleAnimation(raw, 0); var start = hips.position;
                walk.SampleAnimation(raw, walk.length); var travel = hips.position - start; travel.y = 0;
                run.SampleAnimation(raw, 0); start = hips.position;
                run.SampleAnimation(raw, run.length); var runTravel = hips.position - start; runTravel.y = 0;
                if (bounds.size.y < .5f || bounds.size.y > 5 || travel.magnitude > .02f || runTravel.magnitude > .02f)
                    throw new InvalidOperationException(role + " requires the complete Rodin in_place=true export.");
                var travelMetrics=JsonUtility.FromJson<TravelMetrics>(File.ReadAllText(SourceFolder+"/"+role+"Travel.json"));
                if(travelMetrics.walkSpeed<.5f || travelMetrics.runSpeed<2f) throw new InvalidOperationException("Invalid original Rodin travel speed reference.");
                measure = new SourceMeasure
                {
                    floor = bounds.min.y, height = bounds.size.y, center = bounds.center,
                    scale = targetHeight / bounds.size.y,
                    facing = Quaternion.identity,
                    walkSpeed = travelMetrics.walkSpeed / (targetHeight / bounds.size.y),
                    runSpeed = travelMetrics.runSpeed / (targetHeight / bounds.size.y)
                };
            }
            finally { Object.DestroyImmediate(raw); }

            ConfigureGeneric(importer, true);
            string nativePrefabPath = folder + "/" + role + "Native.prefab";
            var prefab = CreatePrefab(sourcePath, nativePrefabPath, role, measure, measure.floor, false);

            // This grounded derivative is only a same-skeleton Humanoid donor for converting
            // existing CC0 actions. The native source FBX and its locomotion curves stay intact.
            string donorPath = SourceFolder + "/" + role + "NativeCombatDonor.fbx";
            GroundDonor(sourcePath, donorPath, -measure.floor);
            var donorImporter = (ModelImporter)AssetImporter.GetAtPath(donorPath);
            donorImporter.importAnimation = false;
            donorImporter.importCameras = donorImporter.importLights = false;
            donorImporter.optimizeGameObjects = false;
            donorImporter.isReadable = true;
            donorImporter.animationType = ModelImporterAnimationType.Human;
            donorImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            donorImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            donorImporter.SaveAndReimport();
            var human = donorImporter.humanDescription;
            int hipsIndex = Array.FindIndex(human.human, bone => bone.humanName == "Hips");
            if (hipsIndex >= 0 && human.human[hipsIndex].boneName != "Hips")
            {
                human.human[hipsIndex].boneName = "Hips";
                donorImporter.humanDescription = human;
                donorImporter.SaveAndReimport();
            }
            CreatePrefab(donorPath, SourceFolder + "/" + role + "NativeCombatDonor.prefab", role, measure, 0, true);
            var donor = AssetDatabase.LoadAssetAtPath<GameObject>(donorPath);
            var nativeTarget = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            var set = AssetDatabase.LoadAssetAtPath<RodinNativeAnimationSet>(folder + "/NativeSet.asset");
            if (!set)
            {
                set = ScriptableObject.CreateInstance<RodinNativeAnimationSet>();
                AssetDatabase.CreateAsset(set, folder + "/NativeSet.asset");
            }
            set.model = prefab;
            set.sourceMotionBone = "Hips";
            set.nativeInPlace = true;
            set.runPreset = "human_000067";
            set.sourceIdleFloor = measure.floor;
            set.naturalWalkSpeed = measure.walkSpeed * measure.scale;
            set.naturalRunSpeed = measure.runSpeed * measure.scale;
            set.clips = new AnimationClip[Names.Length];
            for (int index = 0; index < Names.Length; index++)
            {
                string name = Names[index];
                string destination = output + "/" + name + ".anim";
                string preset = name == "Idle" ? "human_000093" : name == "Walk" ? "human_000089" : name == "Run" ? "human_000067" : null;
                if (preset != null) set.clips[index] = CopyNative(FindTake(sourcePath, preset), destination, name);
                else
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "/" + name + ".anim");
                    if (!clip || !clip.isHumanMotion) throw new InvalidOperationException("Missing documented CC0 combat clip: " + name);
                    set.clips[index] = RodinNativeCombatBake.Bake(donor, nativeTarget, clip, destination);
                }
                if (!set.clips[index] || set.clips[index].isHumanMotion)
                    throw new InvalidOperationException(role + " " + name + " must bind to the same Generic skeleton.");
            }
            CopyNative(FindTake(sourcePath, "human_000029"), output + "/Jogging.anim", "Jogging");
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.LogFormat("RODIN NATIVE {0}: source floor={1:R}, height={2:R}, parent scale={3:R}, walk={4:R}m/s, run={5:R}m/s, yaw={6:R}",
                role, measure.floor, measure.height, measure.scale, set.naturalWalkSpeed, set.naturalRunSpeed, measure.facing.eulerAngles.y);
        }

        static void ConfigureGeneric(ModelImporter importer, bool extractMotion)
        {
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = extractMotion ? ModelImporterAvatarSetup.CreateFromThisModel : ModelImporterAvatarSetup.NoAvatar;
            // Rodin performs its own in-place export. Keep every original hip curve;
            // Unity must not strip hips translation/rotation as root motion.
            importer.motionNodeName = "";
            var description = importer.humanDescription;
            description.rootMotionBoneName = "";
            importer.humanDescription = description;
            importer.optimizeGameObjects = false;
            importer.isReadable = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.skinWeights = ModelImporterSkinWeights.Custom;
            importer.maxBonesPerVertex = 32;
            importer.minBoneWeight = .001f;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.loopTime = extractMotion;
                clip.loopPose = false;
                clip.mirror = false;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = clip.takeName == "Armature|human_000093";
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static AnimationClip FindTake(string source, string preset)
        {
            var take = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .SingleOrDefault(clip => clip.GetType() == typeof(AnimationClip) && clip.name == "Armature|" + preset);
            if (!take) throw new InvalidOperationException("Missing complete native take " + preset + " in " + source);
            return take;
        }

        static AnimationClip CopyNative(AnimationClip source, string path, string name)
        {
            var result = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!result)
            {
                result = new AnimationClip();
                EditorUtility.CopySerialized(source, result);
                AssetDatabase.CreateAsset(result, path);
            }
            else EditorUtility.CopySerialized(source, result);
            result.name = name;
            result.legacy = false;
            EditorUtility.SetDirty(result);
            AssetDatabase.SaveAssetIfDirty(result);
            if (!File.ReadAllText(path).Contains("--- !u!74 "))
                throw new InvalidOperationException("Native clip must be a standalone AnimationClip, not an editor preview: " + path);
            return result;
        }

        static GameObject CreatePrefab(string source, string destination, string role, SourceMeasure measure, float floor, bool human)
        {
            var wrapper = new GameObject(role + (human ? "NativeCombatDonor" : "Native"));
            try
            {
                var correction = new GameObject("Visual").transform;
                correction.SetParent(wrapper.transform, false);
                correction.localRotation = measure.facing;
                correction.localScale = Vector3.one * measure.scale;
                correction.localPosition = -(measure.facing * new Vector3(measure.center.x, floor, measure.center.z)) * measure.scale;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source));
                model.name = "RodinModel";
                model.transform.SetParent(correction, false);
                var animator = model.GetComponent<Animator>();
                if (!animator) animator = model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(source).OfType<Avatar>().FirstOrDefault();
                if (!animator.avatar || !animator.avatar.isValid || animator.avatar.isHuman != human)
                    throw new InvalidOperationException("Invalid same-character " + (human ? "Humanoid donor" : "Generic Avatar") + " in " + source);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var material = AssetDatabase.LoadAssetAtPath<Material>(ResourceRoot + "/" + role + "/Materials/Material_0.mat");
                if (!material) throw new InvalidOperationException("Missing prepared same-character PBR atlas material: " + role);
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                    renderer.updateWhenOffscreen = true;
                    renderer.forceMatrixRecalculationPerRender = true;
                    renderer.quality = SkinQuality.Auto;
                }
                return PrefabUtility.SaveAsPrefabAsset(wrapper, destination);
            }
            finally { Object.DestroyImmediate(wrapper); }
        }

        static Bounds SkinBounds(GameObject model)
        {
            // Evaluate the native skin's complete bone weights in world coordinates. This avoids
            // introducing FBX centimetre scale twice through a renderer-space BakeMesh result.
            bool first = true;
            var bounds = new Bounds();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = skin.sharedMesh;
                var vertices = mesh.vertices;
                var bind = mesh.bindposes;
                var bones = skin.bones;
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
                        if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                        else bounds.Encapsulate(world);
                    }
                }
            }
            if (first) throw new InvalidOperationException("Native Rodin output has no skinned geometry.");
            return bounds;
        }

        static void GroundDonor(string source, string destination, float up)
        {
            string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            var start = new ProcessStartInfo("/usr/bin/python3")
            {
                Arguments = Quote(Path.GetFullPath("Tools/Animation/normalize_rodin_fbx_origin.py")) + " " + Quote(Path.GetFullPath(source)) + " " +
                    Quote(Path.GetFullPath(destination)) + " --up " + up.ToString("R", CultureInfo.InvariantCulture) + " --record " + Quote(Path.GetFullPath(Path.ChangeExtension(destination, ".json"))),
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = Process.Start(start))
            {
                if (!process.WaitForExit(20000)) { process.Kill(); throw new TimeoutException("Same-rig donor coordinate conversion timed out."); }
                if (process.ExitCode != 0) throw new InvalidOperationException(process.StandardError.ReadToEnd());
            }
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        struct SourceMeasure
        {
            public float floor, height, scale, walkSpeed, runSpeed;
            public Vector3 center;
            public Quaternion facing;
        }
    }
}
