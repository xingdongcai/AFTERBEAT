using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    // Isolated, deterministic verification. This menu never enters Play, saves a scene,
    // changes timeScale, or accesses the running duel's objects.
    public static class WuxiaVfxValidation
    {
        const string Menu = "AFTERBEAT/Validate Wuxia VFX (Isolated Preview)";
        const string Output = "Docs/WuxiaBossDuel/VFXRedesign/Validation";
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly List<string> checks = new List<string>();

        sealed class Fixture
        {
            public GameObject root;
            public Component fx;
            public Type fxType, strikeType, contactType, actionType;
            public object hero, boss;
            public Transform heroRoot, bossRoot, heroBase, heroTip, bossBase, bossTip;
            public Component heroVisual, bossVisual;
            public Camera camera;
            public RenderTexture target;
            public Material floorMaterial;
        }

        [MenuItem(Menu, true)]
        static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        [MenuItem(Menu)]
        public static void Run()
        {
            if (!CanRun()) throw new InvalidOperationException("Exit Play and finish script compilation before isolated VFX validation.");
            checks.Clear();
            Directory.CreateDirectory(Output);
            string report = Path.Combine(Output, "Validation.txt");
            File.WriteAllText(report, "RUNNING — isolated editor preview; no gameplay scene changes.\n");
            float originalTimeScale = Time.timeScale;
            var originalScene = SceneManager.GetActiveScene();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var dirty = new Dictionary<Scene, bool>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var existing = SceneManager.GetSceneAt(i);
                dirty[existing] = existing.isDirty;
            }
            var previousTarget = RenderTexture.active;
            var preview = EditorSceneManager.NewPreviewScene();
            var fixture = new Fixture();
            Exception failure = null;
            try
            {
                BuildFixture(preview, fixture);
                VerifyBindingsAndRibbons(fixture);
                VerifyTelegraphs(fixture);
                VerifyMaterials(fixture);
                VerifySurfaceAndPause(fixture);
                VerifyContactAndPoolBudget(fixture);
                VerifyLegacySurfaceHeights(fixture);
                VerifyReset(fixture);
                Require(Time.timeScale == originalTimeScale, "Effects leave global timeScale unchanged");
            }
            catch (Exception error)
            {
                failure = error is TargetInvocationException && error.InnerException != null ? error.InnerException : error;
                Debug.LogException(failure);
            }
            finally
            {
                RenderTexture.active = previousTarget;
                if (fixture.camera) fixture.camera.targetTexture = null;
                if (fixture.root) Object.DestroyImmediate(fixture.root);
                if (fixture.target) { fixture.target.Release(); Object.DestroyImmediate(fixture.target); }
                if (fixture.floorMaterial) Object.DestroyImmediate(fixture.floorMaterial);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                try
                {
                    var restored = EditorSceneManager.GetSceneManagerSetup();
                    Require(setup.Length == restored.Length && setup.Select(Signature).SequenceEqual(restored.Select(Signature)),
                        "Original loaded scene setup and active scene are unchanged");
                    Require(SceneManager.GetActiveScene() == originalScene, "Original active scene is unchanged");
                    foreach (var pair in dirty)
                    {
                        var scene = pair.Key;
                        Require(scene.IsValid() && scene.isDirty == pair.Value, "Original scene dirty state preserved: " + scene.name);
                    }
                    Require(Time.timeScale == originalTimeScale, "Cleanup leaves global timeScale unchanged");
                }
                catch (Exception cleanupError) { failure = failure ?? cleanupError; Debug.LogException(cleanupError); }
                File.WriteAllText(report, (failure == null ? "PASS" : "FAIL") + " — " + checks.Count + " assertions\n"
                    + "UTC: " + DateTime.UtcNow.ToString("O") + "\n"
                    + string.Join("\n", checks.Select(c => "PASS " + c)) + "\n"
                    + (failure == null ? "" : failure + "\n")
                    + "Preview captures are isolated Unity renders, not full-game performance certification.\n");
            }
            if (failure != null) throw new InvalidOperationException("Wuxia VFX validation failed. See " + report, failure);
            Debug.Log("WUXIA VFX PASS " + checks.Count + " assertions; report and preview captures: " + Path.GetFullPath(Output));
        }

        static string Signature(UnityEditor.SceneManagement.SceneSetup s) => s.path + "|" + s.isLoaded + "|" + s.isActive;
        static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
            checks.Add(label);
            Debug.Log("WUXIA VFX PASS " + label);
        }

        static object Call(object owner, string method, params object[] args)
        {
            var target = owner.GetType().GetMethod(method, Members);
            if (target == null) throw new MissingMethodException(owner.GetType().Name, method);
            return target.Invoke(owner, args);
        }
        static T Read<T>(object owner, string name)
        {
            var property = owner.GetType().GetProperty(name, Members);
            if (property != null) return (T)property.GetValue(owner);
            var field = owner.GetType().GetField(name, Members);
            if (field != null) return (T)field.GetValue(owner);
            throw new MissingMemberException(owner.GetType().Name, name);
        }
        static object Kind(Type type, string name) => Enum.Parse(type, name);
        static void Step(Fixture f, float dt) => Call(f.fx, "EditorSimulate", dt);
        static void Reset(Fixture f) => Call(f.fx, "ResetEffects");
        static void Window(Fixture f, bool boss, bool active, string kind = "Light")
            => Call(f.fx, "SetBladeWindow", boss, active, Kind(f.strikeType, kind));
        static void Pose(Fixture f, bool boss, string action, float phase)
            => Call(boss ? f.bossVisual : f.heroVisual, "SamplePose", Kind(f.actionType, action), phase);
        static void Contact(Fixture f, Vector3 point, string kind)
            => Call(f.fx, "PlayContact", point, Vector3.right, Kind(f.contactType, kind));

        static void BuildFixture(Scene scene, Fixture f)
        {
            var assembly = typeof(WuxiaBossDuel).Assembly;
            f.fxType = assembly.GetType("MidnightMusicRoom.WuxiaCombatEffects", true);
            f.strikeType = assembly.GetType("MidnightMusicRoom.WuxiaStrikeKind", true);
            f.contactType = assembly.GetType("MidnightMusicRoom.WuxiaContactKind", true);
            f.actionType = assembly.GetType("MidnightMusicRoom.DuelAction", true);
            f.root = new GameObject("Wuxia VFX isolated validation");
            SceneManager.MoveGameObjectToScene(f.root, scene);
            var artType = assembly.GetType("MidnightMusicRoom.DuelArt", true);
            var fighterType = assembly.GetType("MidnightMusicRoom.DuelFighter", true);
            var art = f.root.AddComponent(artType);
            Call(art, "Prepare");
            f.hero = Activator.CreateInstance(fighterType, Members, null, new object[] { art, false }, null);
            f.boss = Activator.CreateInstance(fighterType, Members, null, new object[] { art, true }, null);
            f.heroRoot = Read<Transform>(f.hero, "Root");
            f.bossRoot = Read<Transform>(f.boss, "Root");
            f.heroVisual = Read<Component>(f.hero, "rodin");
            f.bossVisual = Read<Component>(f.boss, "rodin");
            Require(f.heroVisual && f.bossVisual, "Both actual Rodin Humanoid character visuals are present");
            // Multiple manual pose samples can render in one editor update. Refresh the
            // skinning matrices per render so bodies and hand-attached swords agree.
            foreach (var skin in f.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.forceMatrixRecalculationPerRender = true;
            f.heroRoot.position = new Vector3(-.85f, 0, -3.4f);
            f.bossRoot.position = new Vector3(.85f, 0, -2.3f);
            f.bossRoot.rotation = Quaternion.Euler(0, 180, 0);
            f.heroBase = BladeAnchor(f.hero, true);
            f.heroTip = BladeAnchor(f.hero, false);
            f.bossBase = BladeAnchor(f.boss, true);
            f.bossTip = BladeAnchor(f.boss, false);
            foreach (var oldTrail in f.root.GetComponentsInChildren<TrailRenderer>(true)) { oldTrail.Clear(); oldTrail.enabled = false; }
            foreach (var oldLine in f.root.GetComponentsInChildren<LineRenderer>(true)) oldLine.enabled = false;
            var effectRoot = new GameObject("Isolated combat effects");
            effectRoot.transform.SetParent(f.root.transform, false);
            f.fx = effectRoot.AddComponent(f.fxType);
            Call(f.fx, "BindFighter", false, f.heroRoot, f.heroBase, f.heroTip);
            Call(f.fx, "BindFighter", true, f.bossRoot, f.bossBase, f.bossTip);
            Require(Read<bool>(f.fx, "IsInitialized") && Read<int>(f.fx, "BoundFighterCount") == 2, "Both actual sword anchors bind to initialized effects");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Preview slate (not a gameplay surface)";
            floor.transform.SetParent(f.root.transform, false);
            floor.transform.position = new Vector3(0, -.035f, -3);
            floor.transform.localScale = new Vector3(1.5f, 1, 1.5f);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            f.floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            f.floorMaterial.SetColor("_BaseColor", new Color(.12f, .17f, .19f));
            f.floorMaterial.SetFloat("_Smoothness", .6f);
            floor.GetComponent<Renderer>().sharedMaterial = f.floorMaterial;
            var lightObject = new GameObject("Preview light");
            lightObject.transform.SetParent(f.root.transform, false);
            lightObject.transform.rotation = Quaternion.Euler(38, -28, 0);
            var light = lightObject.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.8f;
            var cameraObject = new GameObject("Preview camera");
            cameraObject.transform.SetParent(f.root.transform, false);
            f.camera = cameraObject.AddComponent<Camera>();
            f.camera.scene = scene;
            f.camera.clearFlags = CameraClearFlags.SolidColor;
            f.camera.backgroundColor = new Color(.045f, .065f, .075f);
            f.camera.transform.position = new Vector3(2.8f, 2.2f, -6f);
            f.camera.transform.LookAt(new Vector3(0, .9f, -2.8f));
            f.camera.fieldOfView = 38;
            f.target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            f.target.Create(); f.camera.targetTexture = f.target;
        }

        // Use the integration's authored anchors, never replace them with a synthetic stick.
        static Transform BladeAnchor(object fighter, bool bladeBase)
        {
            string[] names = bladeBase ? new[] { "BladeBase", "SwordBase" } : new[] { "BladeTip", "SwordTip" };
            foreach (var name in names)
            {
                var property = fighter.GetType().GetProperty(name, Members);
                if (property != null && property.GetValue(fighter) is Transform anchor) return anchor;
            }
            throw new MissingMemberException("DuelFighter requires a real blade " + (bladeBase ? "base" : "tip") + " anchor (BladeBase/SwordBase, BladeTip/SwordTip).");
        }

        static MeshFilter EffectMesh(Fixture f, string name)
        {
            var filter = f.fx.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == name);
            if (!filter || !filter.sharedMesh) throw new InvalidOperationException("Expected effect mesh: " + name);
            return filter;
        }

        static void VerifyBindingsAndRibbons(Fixture f)
        {
            foreach (bool boss in new[] { false, true })
            {
                Reset(f);
                string role = boss ? "Boss" : "Hero";
                var root = boss ? f.bossRoot : f.heroRoot;
                var from = boss ? f.bossBase : f.heroBase;
                var tip = boss ? f.bossTip : f.heroTip;
                Require(from.IsChildOf(root) && tip.IsChildOf(root), role + " blade endpoints belong to actual fighter hierarchy");
                float length = Vector3.Distance(from.position, tip.position);
                Require(length > .35f && length < 1.6f, role + " actual blade length is plausible: " + length.ToString("F3") + " m");
                Pose(f, boss, "Light", .29f);
                var oldTip = tip.position;
                Window(f, boss, true);
                for (int i = 0; i < 8; i++) { Pose(f, boss, "Light", .30f + i * .037f); Step(f, 1f / 60f); }
                var ribbon = EffectMesh(f, role + "BladeRibbon");
                Require(Vector3.Distance(oldTip, tip.position) > .015f, role + " blade follows retargeted sword action");
                Require(Read<int>(f.fx, "ActiveBladeWindowCount") == 1, role + " emission window opens independently");
                Require(Read<int>(f.fx, "RibbonVertexCount") >= 4 && ribbon.sharedMesh.vertexCount >= 4, role + " sword motion produces ribbon vertices");
                Require(MeshArea(ribbon) > .0001f, role + " ribbon contains non-degenerate world-space triangles");
                var vertices = ribbon.sharedMesh.vertices.Select(ribbon.transform.TransformPoint).ToArray();
                Require(vertices.All(v => Finite(v) && Vector3.Distance(v, root.position) < 4), role + " ribbon vertices stay finite and near actual sword");
                CaptureBlade(f, ribbon, root, role + "-BladeRibbon.png");
                Window(f, boss, false);
                Step(f, .6f);
                Require(Read<int>(f.fx, "ActiveBladeWindowCount") == 0, role + " emission window closes");
                Require(Read<int>(f.fx, "RibbonVertexCount") == 0, role + " residual ribbon expires after emission closes");
            }
        }

        static float MeshArea(MeshFilter filter)
        {
            var vertices = filter.sharedMesh.vertices; var indices = filter.sharedMesh.triangles; float sum = 0;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                var a = filter.transform.TransformPoint(vertices[indices[i]]);
                var b = filter.transform.TransformPoint(vertices[indices[i + 1]]);
                var c = filter.transform.TransformPoint(vertices[indices[i + 2]]);
                sum += Vector3.Cross(b - a, c - a).magnitude * .5f;
            }
            return sum;
        }
        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)
            || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        static void VerifyTelegraphs(Fixture f)
        {
            float[] ranges = { 2.1f, 2f, 2.5f }, halfAngles = { 76, 32, 76 }, durations = { .65f, .82f, 1.16f };
            for (int i = 0; i < ranges.Length; i++)
            {
                Reset(f);
                // The actual controller can settle on the -0.04 m collision plinth.
                var origin = new Vector3(-.2f, i == 0 ? -.04f : 0, -3.7f);
                var forward = Quaternion.Euler(0, 21, 0) * Vector3.forward;
                Call(f.fx, "BeginTelegraph", origin, forward, ranges[i], halfAngles[i], durations[i], i == 2);
                Step(f, .04f);
                Require(Read<bool>(f.fx, "TelegraphActive"), "Boss move " + i + " enables telegraph");
                Require(Mathf.Abs(Read<float>(f.fx, "TelegraphRadius") - ranges[i]) < .0001f
                    && Mathf.Abs(Read<float>(f.fx, "TelegraphHalfAngle") - halfAngles[i]) < .0001f
                    && Mathf.Abs(Read<float>(f.fx, "TelegraphDuration") - durations[i]) < .0001f,
                    "Boss move " + i + " retains exact gameplay radius, half-angle and windup duration");
                Require(Read<bool>(f.fx, "TelegraphUnblockable") == (i == 2), "Only heavy boss telegraph is unblockable");
                ValidateSectorMesh(f, origin, forward, ranges[i], halfAngles[i], "Boss move " + i);
                if (i == 0)
                {
                    var indicator = EffectMesh(f, "AttackTelegraph");
                    Require(indicator.sharedMesh.vertices.All(v => indicator.transform.TransformPoint(v).y >= .0279f),
                        "Negative controller origin keeps actual telegraph mesh above stone and shallow water");
                    Require(Mathf.Abs(Read<Vector3>(f.fx, "TelegraphOrigin").y + .04f) < .0001f,
                        "Surface projection preserves the original gameplay origin");
                    Require(indicator.GetComponent<Renderer>().sharedMaterial.renderQueue > 3000,
                        "Telegraph explicitly renders after transparent shallow water");
                }
                if (i == 0) Capture(f, "Opening-Blockable-Telegraph.png");
                origin += new Vector3(.61f, 0, .32f);
                forward = Quaternion.Euler(0, -43, 0) * Vector3.forward;
                Call(f.fx, "UpdateTelegraph", origin, forward);
                Step(f, .02f);
                Require(Vector3.Distance(Read<Vector3>(f.fx, "TelegraphOrigin"), origin) < .0001f,
                    "Boss move " + i + " telegraph follows moving strike origin");
                Require(Vector3.Angle(Read<Vector3>(f.fx, "TelegraphForward"), forward) < .01f,
                    "Boss move " + i + " telegraph follows current facing");
                ValidateSectorMesh(f, origin, forward, ranges[i], halfAngles[i], "Moved boss move " + i);
                // Review the readable late-windup state, not only its initial fade-in.
                if (i == 1 || i == 2) Step(f, durations[i] * .7f);
                if (i == 1) Capture(f, "Moving-Thrust-Telegraph.png");
                if (i == 2) Capture(f, "Unblockable-Telegraph.png");
                if (i == 0)
                {
                    Step(f, durations[i] + .2f);
                    Require(Read<bool>(f.fx, "TelegraphActive") && Read<int>(f.fx, "TelegraphVertexCount") > 0,
                        "Visual clock cannot clear a warning before the authoritative gameplay contact");
                }
                Call(f.fx, "ClearTelegraph");
                Require(!Read<bool>(f.fx, "TelegraphActive"), "Boss move " + i + " telegraph clears explicitly");
            }
        }

        static void ValidateSectorMesh(Fixture f, Vector3 origin, Vector3 forward, float radius, float halfAngle, string label)
        {
            var filter = EffectMesh(f, "AttackTelegraph");
            Require(Read<int>(f.fx, "TelegraphVertexCount") >= 6 && MeshArea(filter) > .00001f, label + " has nonempty sector geometry");
            var radial = filter.sharedMesh.vertices.Select(v => Vector3.ProjectOnPlane(filter.transform.TransformPoint(v) - origin, Vector3.up))
                .Where(v => v.sqrMagnitude > .00001f).ToArray();
            Require(radial.Length > 2 && radial.All(Finite), label + " sector geometry is finite");
            float maxRadius = radial.Max(v => v.magnitude);
            Require(Mathf.Abs(maxRadius - radius) < .025f && radial.All(v => v.magnitude <= radius + .025f), label + " drawn outer edge matches authoritative radius");
            var angles = radial.Select(v => Vector3.SignedAngle(forward, v, Vector3.up)).ToArray();
            Require(angles.All(a => Mathf.Abs(a) <= halfAngle + .8f)
                && angles.Max() >= halfAngle - .8f && angles.Min() <= -halfAngle + .8f,
                label + " both drawn side edges match authoritative half-angle");
        }

        static void VerifyMaterials(Fixture f)
        {
            var materials = f.fx.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToArray();
            Require(materials.Length > 0, "Effect renderers have explicit materials");
            foreach (var material in materials)
            {
                Require(material && material.shader && material.shader.isSupported
                    && !material.shader.name.Contains("InternalErrorShader"), "Supported non-error shader: " + (material ? material.name : "missing"));
                Require(material.renderQueue >= 3000 && material.GetTag("RenderType", false) == "Transparent",
                    "Effect material uses transparent render queue: " + material.name);
            }
            Require(Read<int>(f.fx, "OwnedMaterialCount") > 0 && Read<int>(f.fx, "OwnedMeshCount") > 0,
                "Effect geometry and materials have tracked ownership");
            Require(f.fx.GetComponentsInChildren<Collider>(true).Length == 0, "VFX add no damage or movement colliders");
        }

        static void VerifyContactAndPoolBudget(Fixture f)
        {
            Reset(f);
            var point = new Vector3(0, 1.1f, -3.2f);
            foreach (string contact in new[] { "Hit", "HeavyHit", "Guard", "Parry", "Hurt", "GuardBreak" })
            {
                Reset(f); Contact(f, point, contact); Step(f, .025f);
                Require(Read<int>(f.fx, "ActiveParticleCount") + Read<int>(f.fx, "ActiveFlashCount") > 0,
                    contact + " produces contact-local feedback");
                if (contact == "Guard" || contact == "Parry") CaptureClash(f, contact, contact + "-Contact.png");
            }
            int nodeCount = f.fx.GetComponentsInChildren<Transform>(true).Length;
            int systemCount = f.fx.GetComponentsInChildren<ParticleSystem>(true).Length;
            int materialCount = Read<int>(f.fx, "OwnedMaterialCount"), meshCount = Read<int>(f.fx, "OwnedMeshCount");
            Require(Read<int>(f.fx, "ParticleCapacity") > 0 && Read<int>(f.fx, "ParticleCapacity") <= 2048,
                "Declared total particle budget is finite and at most 2048");
            Require(Read<int>(f.fx, "ParticleSystemCount") == systemCount && systemCount <= 24,
                "Declared particle-system count matches actual fixed pool (at most 24)");
            Require(Read<int>(f.fx, "RippleCapacity") > 0 && Read<int>(f.fx, "RippleCapacity") <= 32
                && Read<int>(f.fx, "FlashCapacity") > 0 && Read<int>(f.fx, "FlashCapacity") <= 32,
                "Ripple and contact-flash pools are bounded (at most 32 each)");
            var kinds = new[] { "Hit", "HeavyHit", "Guard", "Parry", "Hurt", "GuardBreak" };
            for (int i = 0; i < 240; i++)
            {
                Contact(f, point, kinds[i % kinds.Length]);
                Call(f.fx, "PlayStep", new Vector3(0, 0, -3), i % 2 == 0);
                Call(f.fx, "PlayDodge", new Vector3(0, 0, -3), Vector3.right);
                if (i % 12 == 0) Call(f.fx, "PlayDeath", new Vector3(0, 0, -3));
            }
            Step(f, .016f);
            Require(f.fx.GetComponentsInChildren<Transform>(true).Length == nodeCount
                && f.fx.GetComponentsInChildren<ParticleSystem>(true).Length == systemCount
                && Read<int>(f.fx, "OwnedMaterialCount") == materialCount && Read<int>(f.fx, "OwnedMeshCount") == meshCount,
                "Burst stress creates no extra objects, systems, materials or meshes");
            Require(Read<int>(f.fx, "ActiveParticleCount") <= Read<int>(f.fx, "ParticleCapacity")
                && Read<int>(f.fx, "ActiveRippleCount") <= Read<int>(f.fx, "RippleCapacity")
                && Read<int>(f.fx, "ActiveFlashCount") <= Read<int>(f.fx, "FlashCapacity"),
                "Burst stress remains within all declared pools");
            foreach (var system in f.fx.GetComponentsInChildren<ParticleSystem>(true))
                Require(system.main.maxParticles > 0 && system.particleCount <= system.main.maxParticles,
                    "Particle system obeys local budget: " + system.name);
        }

        static void VerifySurfaceAndPause(Fixture f)
        {
            var systems = f.fx.GetComponentsInChildren<ParticleSystem>(true);
            var dust = systems.Single(s => s.name == "StoneDust");
            var water = systems.Single(s => s.name == "WaterDroplets");
            Reset(f);
            Call(f.fx, "PlayStep", new Vector3(0, 0, 4), false);
            Step(f, .025f);
            Require(Read<int>(f.fx, "ActiveRippleCount") == 0 && water.particleCount == 0 && dust.particleCount > 0,
                "Dry-court step emits dust without water droplets or ripples");
            CaptureFootstep(f, new Vector3(0, 0, 4), "Step-Stone.png");
            Reset(f);
            Call(f.fx, "PlayStep", new Vector3(0, 0, -3), false);
            Step(f, .025f);
            Require(Read<int>(f.fx, "ActiveRippleCount") > 0 && water.particleCount > 0 && dust.particleCount == 0,
                "Shallow-water step emits water droplets and ripples without dry dust");
            CaptureFootstep(f, new Vector3(0, 0, -3), "Step-Water.png");

            Window(f, false, true);
            for (int i = 0; i < 4; i++) { Pose(f, false, "Light", .30f + i * .04f); Step(f, .016f); }
            Call(f.fx, "BeginTelegraph", new Vector3(0, 0, -3), Vector3.forward, 2.5f, 76f, 1.16f, true);
            Step(f, .02f);
            var ribbon = EffectMesh(f, "HeroBladeRibbon").sharedMesh;
            var beforeVertices = ribbon.vertices;
            int beforeRipples = Read<int>(f.fx, "ActiveRippleCount");
            var activeRenderers = f.fx.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
            var beforeMatrices = activeRenderers.Select(r => r.transform.localToWorldMatrix).ToArray();
            var beforeColors = activeRenderers.Select(RendererTint).ToArray();
            Require(beforeVertices.Length >= 4 && beforeRipples > 0 && Read<bool>(f.fx, "TelegraphActive"),
                "Pause fixture has active blade ribbon, water ripple and telegraph");
            for (int i = 0; i < 8; i++) Step(f, 0);
            Require(Read<bool>(f.fx, "TelegraphActive") && Read<int>(f.fx, "ActiveRippleCount") == beforeRipples
                && Read<int>(f.fx, "ActiveBladeWindowCount") == 1 && ribbon.vertices.SequenceEqual(beforeVertices),
                "Zero-delta pause retains active effects and identical sword-ribbon geometry");
            Require(activeRenderers.All(r => r.enabled)
                && activeRenderers.Select(r => r.transform.localToWorldMatrix).SequenceEqual(beforeMatrices)
                && activeRenderers.Select(RendererTint).SequenceEqual(beforeColors),
                "Zero-delta pause does not advance ripple growth or telegraph opacity");
        }

        static Color RendererTint(Renderer renderer)
        {
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            return properties.GetColor("_BaseColor");
        }

        static void VerifyLegacySurfaceHeights(Fixture f)
        {
            var levelType = typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.WuxiaLegacyLevel", true);
            var activeProperty = levelType.GetProperty("Active", BindingFlags.Static | BindingFlags.Public);
            var originalActive = activeProperty.GetValue(null) as Component;
            var prefab = Resources.Load<GameObject>("Wuxia/LegacyLevel/WuxiaLegacyCollision");
            Require(prefab, "Baked original Clockyard collision prefab is available for surface regression");
            GameObject levelRoot = null;
            IDisposable activeScope = null;
            try
            {
                // Instantiate collision only. Do not call Create/Dress: they register global
                // state or change lighting. The editor scope restores any previous Active.
                levelRoot = Object.Instantiate(prefab, f.root.transform, false);
                var level = levelRoot.GetComponent(levelType);
                Require(level && level.gameObject.scene == f.fx.gameObject.scene,
                    "Real legacy collision adapter belongs to the isolated VFX scene");
                activeScope = Call(level, "EditorActivateForValidation") as IDisposable;
                Require(activeScope != null && activeProperty.GetValue(null) as Component == level,
                    "Scoped editor activation selects the isolated legacy adapter");
                Physics.SyncTransforms();
                var cases = new[]
                {
                    (name: "Entrance", point: new Vector3(0, 0, -10.6f), height: 0f, water: false),
                    (name: "Upper guard court", point: new Vector3(30.6f, .36f, 51.6f), height: .36f, water: false),
                    (name: "Lower dry floor", point: new Vector3(50.2f, -3.24f, 44.5f), height: -3.24f, water: false),
                    (name: "Lower shallow water", point: new Vector3(60.6f, -3.24f, 53.4f), height: -3.24f, water: true)
                };
                foreach (var sample in cases)
                {
                    Reset(f);
                    Require(GroundHeight(level, sample.point, out float ground) && Mathf.Abs(ground - sample.height) < .015f,
                        sample.name + " queries the actual baked ground height");
                    bool water = (bool)Call(level, "IsWaterAt", sample.point);
                    Require(water == sample.water, sample.name + " uses the legacy map's water classification");
                    float surface = water ? Mathf.Max(ground, (float)Call(level, "WaterSurfaceHeightAt", sample.point)) : ground;
                    if (water) Require(Mathf.Abs(surface - (-3.237f)) < .001f,
                        "Legacy shallow water retains its authored world surface at -3.237 m");
                    Vector3 origin = sample.point - Vector3.up * .04f;
                    Call(f.fx, "BeginTelegraph", origin, Vector3.forward, 2.1f, 76f, .65f, false);
                    RequireTelegraphHeight(f, surface + .028f, sample.name);
                    Require(Vector3.Distance(Read<Vector3>(f.fx, "TelegraphOrigin"), origin) < .0001f,
                        sample.name + " surface projection does not modify authoritative attack origin");
                    Call(f.fx, "ClearTelegraph");
                    Call(f.fx, "PlayStep", origin, false);
                    Require(Read<int>(f.fx, "ActiveParticleCount") > 0,
                        sample.name + " emits outside the original small court bounds");
                    RequireParticleHeight(f, water ? "WaterDroplets" : "StoneDust", surface + .035f, water ? .037f : .082f,
                        sample.name + " step particles use actual surface height");
                    Require(Particles(f, water ? "StoneDust" : "WaterDroplets").Length == 0,
                        sample.name + " does not emit the opposite surface material");
                    if (water) RequireRippleHeight(f, surface, sample.name);
                    else Require(Read<int>(f.fx, "ActiveRippleCount") == 0, sample.name + " has no water ripple");
                }

                // Updating the existing warning must move its actual mesh between floors.
                Reset(f);
                var upper = cases[1].point; var lower = cases[2].point;
                Call(f.fx, "BeginTelegraph", upper, Vector3.forward, 2f, 32f, .82f, false);
                RequireTelegraphHeight(f, .36f + .028f, "Cross-floor warning at upper floor");
                Call(f.fx, "UpdateTelegraph", lower, Vector3.right);
                RequireTelegraphHeight(f, -3.24f + .028f, "Cross-floor warning at lower floor");
                ValidateSectorMesh(f, lower, Vector3.right, 2f, 32f, "Cross-floor warning");

                // Dodge shares the same ground query and must keep both secondary rings low.
                Reset(f);
                Call(f.fx, "PlayDodge", cases[3].point, Vector3.right);
                RequireParticleHeight(f, "WaterDroplets", -3.237f + .04f, .001f,
                    "Lower-floor dodge droplets retain their surface-relative launch height");
                RequireRippleHeight(f, -3.237f, "Lower-floor dodge");

                Reset(f);
                Call(f.fx, "PlayDeath", cases[3].point);
                RequireParticleHeight(f, "StoneDust", -3.237f + .12f, .082f,
                    "Supported lower-floor death dust stays relative to its surface, never clamped to zero");
                RequireRippleHeight(f, -3.237f, "Supported lower-floor death");

                var absent = new Vector3(999, -5.4f, 999);
                Require(!GroundHeight(level, absent, out _), "Missing-ground fixture has no legacy support collider");
                Reset(f);
                Call(f.fx, "BeginTelegraph", absent, Vector3.forward, 2.5f, 76f, 1.16f, true);
                RequireTelegraphHeight(f, absent.y + .028f, "Missing-ground warning preserves supplied negative height");
                Reset(f);
                Call(f.fx, "PlayStep", absent, false);
                Call(f.fx, "PlayDodge", absent, Vector3.right);
                Require(Read<int>(f.fx, "ActiveParticleCount") == 0 && Read<int>(f.fx, "ActiveRippleCount") == 0,
                    "Missing-ground steps and dodges emit no floating dust or water");
                Call(f.fx, "PlayDeath", absent);
                RequireParticleHeight(f, "StoneDust", absent.y + .12f, .082f,
                    "Missing-ground death dust retains supplied negative height");
                RequireParticleHeight(f, "MapleLeaves", absent.y + .16f, .182f,
                    "Missing-ground death leaves retain supplied negative height");
                Require(Read<int>(f.fx, "ActiveRippleCount") == 0, "Missing-ground death creates no water ripple");

                Reset(f);
                Step(f, 2.39f); Step(f, .02f);
                var leaves = Particles(f, "MapleLeaves");
                var bounds = Read<Bounds>(level, "BossBounds");
                Require(leaves.Length > 0 && leaves.All(p => p.x >= bounds.min.x && p.x <= bounds.max.x
                    && p.z >= bounds.min.z && p.z <= bounds.max.z && p.y >= bounds.min.y - .02f && p.y <= bounds.max.y + .02f),
                    "Ambient leaves stay inside legacy BossBounds in world space (2 cm simulation tolerance)");
                VerifyForeignSceneIsolation(f, level, activeProperty);
            }
            finally
            {
                Reset(f);
                activeScope?.Dispose();
                if (levelRoot) Object.DestroyImmediate(levelRoot);
            }
            Require(activeProperty.GetValue(null) as Component == originalActive,
                "Legacy preview restores the previously active level adapter");
        }

        static bool GroundHeight(Component level, Vector3 point, out float height)
        {
            object[] args = { point, 0f };
            bool found = (bool)Call(level, "TryGroundHeight", args);
            height = (float)args[1];
            return found;
        }

        static void RequireTelegraphHeight(Fixture f, float expected, string label)
        {
            var filter = EffectMesh(f, "AttackTelegraph");
            var vertices = filter.sharedMesh.vertices;
            Require(Read<bool>(f.fx, "TelegraphActive") && vertices.Length > 0
                && vertices.All(v => Mathf.Abs(filter.transform.TransformPoint(v).y - expected) < .004f),
                label + " has actual warning geometry at world Y=" + expected.ToString("F3"));
        }

        static Vector3[] Particles(Fixture f, string name)
        {
            var system = f.fx.GetComponentsInChildren<ParticleSystem>(true).Single(p => p.name == name);
            var buffer = new ParticleSystem.Particle[system.main.maxParticles];
            int count = system.GetParticles(buffer);
            var positions = new Vector3[count];
            var space = system.main.simulationSpace;
            var basis = space == ParticleSystemSimulationSpace.Custom ? system.main.customSimulationSpace : system.transform;
            for (int i = 0; i < count; i++)
                positions[i] = space == ParticleSystemSimulationSpace.World ? buffer[i].position : basis.TransformPoint(buffer[i].position);
            return positions;
        }

        static void RequireParticleHeight(Fixture f, string system, float expected, float tolerance, string label)
        {
            var particles = Particles(f, system);
            Require(particles.Length > 0 && particles.All(p => Finite(p) && Mathf.Abs(p.y - expected) <= tolerance), label);
        }

        static void RequireRippleHeight(Fixture f, float surface, string label)
        {
            var rings = f.fx.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.enabled && r.name.StartsWith("WaterRipple_", StringComparison.Ordinal)).ToArray();
            Require(rings.Length > 0 && rings.All(r => r.transform.position.y >= surface + .0279f
                && r.transform.position.y <= surface + .0301f), label + " actual water rings sit above their own surface");
        }

        static void VerifyForeignSceneIsolation(Fixture f, Component activeLevel, PropertyInfo activeProperty)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var other = new Fixture { root = new GameObject("Foreign-scene VFX isolation") };
            SceneManager.MoveGameObjectToScene(other.root, scene);
            try
            {
                other.fx = other.root.AddComponent(f.fxType);
                Require(activeLevel.gameObject.scene != other.fx.gameObject.scene,
                    "Cross-scene regression uses an adapter in a different preview scene");
                Call(other.fx, "BeginTelegraph", new Vector3(0, -.04f, -3), Vector3.forward, 2.1f, 76f, .65f, false);
                RequireTelegraphHeight(other, .028f, "Foreign adapter cannot override original court anti-burial projection");
                Reset(other);
                Call(other.fx, "PlayStep", new Vector3(0, 0, -3), false);
                RequireParticleHeight(other, "WaterDroplets", .035f, .037f,
                    "Foreign adapter cannot change original court shallow-water classification");
                RequireRippleHeight(other, 0, "Foreign-adapter original court");
                Require(Particles(other, "StoneDust").Length == 0,
                    "Foreign legacy dry-floor query cannot replace original court water with dust");
                Require(activeProperty.GetValue(null) as Component == activeLevel,
                    "Cross-scene checks do not replace the active legacy adapter");
            }
            finally
            {
                if (other.root) Object.DestroyImmediate(other.root);
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void VerifyReset(Fixture f)
        {
            Window(f, false, true); Window(f, true, true, "Heavy");
            for (int i = 0; i < 4; i++) { Pose(f, false, "Light", .3f + i * .06f); Pose(f, true, "Heavy", .3f + i * .06f); Step(f, .016f); }
            Call(f.fx, "BeginTelegraph", new Vector3(0, 0, -3), Vector3.forward, 2.5f, 76f, 1.16f, true);
            Reset(f);
            foreach (string count in new[] { "ActiveBladeWindowCount", "RibbonVertexCount", "ActiveParticleCount", "ActiveRippleCount", "ActiveFlashCount" })
                Require(Read<int>(f.fx, count) == 0, "Reset clears " + count);
            Require(!Read<bool>(f.fx, "TelegraphActive"), "Reset clears active telegraph");
            Require(Read<int>(f.fx, "BoundFighterCount") == 2, "Reset preserves both fighter bindings");
            foreach (var system in f.fx.GetComponentsInChildren<ParticleSystem>(true))
                Require(system.particleCount == 0, "Reset removes actual particles: " + system.name);
            Require(EffectMesh(f, "HeroBladeRibbon").sharedMesh.vertexCount == 0
                && EffectMesh(f, "BossBladeRibbon").sharedMesh.vertexCount == 0, "Reset clears actual blade meshes");
        }

        static void CaptureBlade(Fixture f, MeshFilter ribbon, Transform actor, string file)
        {
            var cameraPosition = f.camera.transform.position;
            var cameraRotation = f.camera.transform.rotation;
            float fov = f.camera.fieldOfView;
            try
            {
                // Face the actual swept surface instead of viewing a thin ribbon edge-on.
                var vertices = ribbon.sharedMesh.vertices;
                var triangles = ribbon.sharedMesh.triangles;
                Vector3 face = actor.right; float largest = 0;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a = ribbon.transform.TransformPoint(vertices[triangles[i]]);
                    var b = ribbon.transform.TransformPoint(vertices[triangles[i + 1]]);
                    var c = ribbon.transform.TransformPoint(vertices[triangles[i + 2]]);
                    var normal = Vector3.Cross(b - a, c - a);
                    if (normal.sqrMagnitude <= largest) continue;
                    largest = normal.sqrMagnitude; face = normal.normalized;
                }
                Vector3 center = actor.position + Vector3.up * .95f;
                if (Vector3.Dot(face, cameraPosition - center) < 0) face = -face;
                Vector3 side = Vector3.ProjectOnPlane(face, Vector3.up);
                if (side.sqrMagnitude < .02f) side = actor.right;
                Vector3 view = (side.normalized * .85f + Vector3.up * Mathf.Clamp(Mathf.Abs(face.y), .25f, .7f)).normalized;
                f.camera.transform.position = center + view * 4.05f;
                f.camera.transform.LookAt(center);
                f.camera.fieldOfView = 38;
                Capture(f, file);
            }
            finally
            {
                f.camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                f.camera.fieldOfView = fov;
            }
        }

        static void CaptureClash(Fixture f, string kind, string file)
        {
            var cameraPosition = f.camera.transform.position;
            var cameraRotation = f.camera.transform.rotation;
            float fov = f.camera.fieldOfView;
            var heroPosition = f.heroRoot.position; var heroRotation = f.heroRoot.rotation;
            var bossPosition = f.bossRoot.position; var bossRotation = f.bossRoot.rotation;
            try
            {
                // This is only the isolated review fixture: put the spark on touching steel.
                Reset(f);
                Vector3 facing = Vector3.ProjectOnPlane(bossPosition - heroPosition, Vector3.up).normalized;
                f.heroRoot.rotation = Quaternion.LookRotation(facing);
                f.bossRoot.rotation = Quaternion.LookRotation(-facing);
                Pose(f, false, "Guard", .5f); Pose(f, true, "Light", .48f);
                ClosestBladePoints(f.heroBase.position, f.heroTip.position, f.bossBase.position, f.bossTip.position,
                    out var heroContact, out var bossContact);
                f.bossRoot.position += heroContact - bossContact;
                Contact(f, heroContact, kind); Step(f, .06f);
                Vector3 center = heroContact + Vector3.up * .12f;
                Vector3 view = (Vector3.Cross(facing, Vector3.up) * .65f - facing * .6f + Vector3.up * .32f).normalized;
                f.camera.transform.position = center + view * 3.2f;
                f.camera.transform.LookAt(center);
                f.camera.fieldOfView = 36;
                Capture(f, file);
            }
            finally
            {
                f.heroRoot.SetPositionAndRotation(heroPosition, heroRotation);
                f.bossRoot.SetPositionAndRotation(bossPosition, bossRotation);
                f.camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                f.camera.fieldOfView = fov;
            }
        }

        static void CaptureFootstep(Fixture f, Vector3 eventPoint, string file)
        {
            var cameraPosition = f.camera.transform.position;
            var cameraRotation = f.camera.transform.rotation;
            float fov = f.camera.fieldOfView;
            var heroPosition = f.heroRoot.position; var heroRotation = f.heroRoot.rotation;
            var otherRenderers = f.bossRoot.GetComponentsInChildren<Renderer>(true);
            var otherEnabled = otherRenderers.Select(r => r.enabled).ToArray();
            var heroRenderers = f.heroRoot.GetComponentsInChildren<Renderer>(true);
            var heroEnabled = heroRenderers.Select(r => r.enabled).ToArray();
            try
            {
                // Keep the existing verified event at its water/dry-court coordinates.
                // Only place the review character and lens around that same contact point.
                f.heroRoot.SetPositionAndRotation(eventPoint, Quaternion.identity);
                Pose(f, false, "Idle", .15f);
                foreach (var renderer in otherRenderers) renderer.enabled = false;
                Step(f, .06f);
                f.camera.transform.position = eventPoint + new Vector3(1.2f, .58f, 1.35f);
                f.camera.transform.LookAt(eventPoint + Vector3.up * .12f);
                f.camera.fieldOfView = 36;
                Capture(f, file);
                // Preserve the actor-context image, then inspect the same particles at
                // the same instant without a newly retargeted boot occluding them.
                foreach (var renderer in heroRenderers) renderer.enabled = false;
                Capture(f, Path.GetFileNameWithoutExtension(file) + "-EffectsOnly.png");
            }
            finally
            {
                for (int i = 0; i < otherRenderers.Length; i++) otherRenderers[i].enabled = otherEnabled[i];
                for (int i = 0; i < heroRenderers.Length; i++) heroRenderers[i].enabled = heroEnabled[i];
                f.heroRoot.SetPositionAndRotation(heroPosition, heroRotation);
                f.camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                f.camera.fieldOfView = fov;
            }
        }

        static void ClosestBladePoints(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 a, out Vector3 b)
        {
            Vector3 da = a1 - a0, db = b1 - b0, r = a0 - b0;
            float aa = Vector3.Dot(da, da), bb = Vector3.Dot(db, db), ab = Vector3.Dot(da, db);
            float ar = Vector3.Dot(da, r), br = Vector3.Dot(db, r);
            float determinant = aa * bb - ab * ab;
            float s = determinant > .000001f ? Mathf.Clamp01((ab * br - ar * bb) / determinant) : 0;
            float t = bb > .000001f ? (ab * s + br) / bb : 0;
            if (t < 0) { t = 0; s = aa > .000001f ? Mathf.Clamp01(-ar / aa) : 0; }
            else if (t > 1) { t = 1; s = aa > .000001f ? Mathf.Clamp01((ab - ar) / aa) : 0; }
            a = a0 + da * s; b = b0 + db * t;
        }

        static void Capture(Fixture f, string file)
        {
            f.camera.Render();
            RenderTexture.active = f.target;
            var pixels = new Texture2D(f.target.width, f.target.height, TextureFormat.RGB24, false);
            try
            {
                pixels.ReadPixels(new Rect(0, 0, f.target.width, f.target.height), 0, 0); pixels.Apply();
                var data = pixels.GetPixels32();
                int pink = data.Count(c => c.r > 190 && c.b > 190 && c.g < 65);
                Require(pink < data.Length * .002f, "Preview has no material-error magenta region: " + file);
                Require(data.Count(c => c.r + c.g + c.b > 150) > data.Length * .005f, "Preview contains visible rendered content: " + file);
                File.WriteAllBytes(Path.Combine(Output, file), pixels.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(pixels); }
        }
    }
}
