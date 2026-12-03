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
            }
            finally
            {
                for (int i = 0; i < otherRenderers.Length; i++) otherRenderers[i].enabled = otherEnabled[i];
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
