using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    public enum WuxiaStrikeKind { Light, Heavy, Thrust }
    public enum WuxiaContactKind { Hit, HeavyHit, Guard, Parry, Hurt, GuardBreak }

    /// <summary>
    /// Visual-only water-court effects. Gameplay owns all contacts, ranges and blade windows.
    /// Mesh ribbons sample the two real blade anchors after animation, without moving either actor.
    /// All transient objects and ParticleSystems are allocated once and reused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WuxiaCombatEffects : MonoBehaviour
    {
        const int RibbonSamples = 36, RippleSlots = 24, FlashSlots = 16;
        const int SparkLimit = 256, WaterLimit = 256, DustLimit = 96, LeafLimit = 32, InkLimit = 96;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly Color Paper = Hex(0xD9D5CB), Fog = Hex(0xA7ADB0), Gold = Hex(0xD99A4B),
            Cinnabar = Hex(0x982F31), Ink = Hex(0x25282D), Water = Hex(0xA7BBC0);

        [Serializable]
        sealed class ArtProfile
        {
            public float lightRibbonLifetime = .115f, heavyRibbonLifetime = .15f, thrustRibbonLifetime = .09f;
            public float ribbonOpacity = .37f, heavyRibbonOpacity = .48f, ribbonIntensity = 1.15f, inkBreakup = .72f;
            public float sparkIntensity = 1.65f, contactIntensity = 1.8f;
            public float telegraphStartOpacity = .34f, blockableEndOpacity = .56f, unblockableEndOpacity = .64f;
            public float ambientLeafIntervalMin = 1.8f, ambientLeafIntervalMax = 3.3f;
            internal void Validate()
            {
                lightRibbonLifetime = Safe(lightRibbonLifetime, .115f, .04f, .22f);
                heavyRibbonLifetime = Safe(heavyRibbonLifetime, .15f, .04f, .22f);
                thrustRibbonLifetime = Safe(thrustRibbonLifetime, .09f, .04f, .22f);
                ribbonOpacity = Safe(ribbonOpacity, .37f, 0, .65f); heavyRibbonOpacity = Safe(heavyRibbonOpacity, .48f, 0, .65f);
                ribbonIntensity = Safe(ribbonIntensity, 1.15f, .1f, 2); inkBreakup = Safe(inkBreakup, .72f, 0, 1);
                sparkIntensity = Safe(sparkIntensity, 1.65f, .1f, 2.5f); contactIntensity = Safe(contactIntensity, 1.8f, .1f, 2.5f);
                telegraphStartOpacity = Safe(telegraphStartOpacity, .34f, .1f, .5f);
                blockableEndOpacity = Safe(blockableEndOpacity, .56f, telegraphStartOpacity, .7f);
                unblockableEndOpacity = Safe(unblockableEndOpacity, .64f, telegraphStartOpacity, .75f);
                ambientLeafIntervalMin = Safe(ambientLeafIntervalMin, 1.8f, 1, 15);
                ambientLeafIntervalMax = Safe(ambientLeafIntervalMax, 3.3f, ambientLeafIntervalMin, 20);
            }
            static float Safe(float value, float fallback, float min, float max) => Finite(value) ? Mathf.Clamp(value, min, max) : fallback;
        }

        sealed class Blade
        {
            internal Transform root, bladeBase, bladeTip;
            internal bool active;
            internal WuxiaStrikeKind kind;
            internal Mesh mesh;
            internal MeshRenderer renderer;
            internal readonly Vector3[] bases = new Vector3[RibbonSamples], tips = new Vector3[RibbonSamples];
            internal readonly float[] times = new float[RibbonSamples];
            internal int count;
            internal readonly List<Vector3> vertices = new List<Vector3>(RibbonSamples * 3);
            internal readonly List<Vector2> uv = new List<Vector2>(RibbonSamples * 3);
            internal readonly List<Color> colors = new List<Color>(RibbonSamples * 3);
            internal readonly List<int> indices = new List<int>((RibbonSamples - 1) * 12);
        }
        sealed class Ripple
        {
            internal Transform transform;
            internal MeshRenderer renderer;
            internal MaterialPropertyBlock properties = new MaterialPropertyBlock();
            internal float started, duration, startRadius, endRadius, alpha;
            internal bool active;
        }
        sealed class Flash
        {
            internal Transform transform;
            internal MeshRenderer renderer;
            internal MaterialPropertyBlock properties = new MaterialPropertyBlock();
            internal float started, duration, scale;
            internal Color color;
            internal bool active;
        }

        readonly Blade[] blades = { new Blade(), new Blade() };
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<GameObject> ownedNodes = new List<GameObject>();
        readonly List<ParticleSystem> systems = new List<ParticleSystem>();
        readonly Ripple[] ripples = new Ripple[RippleSlots];
        readonly Flash[] flashes = new Flash[FlashSlots];
        readonly System.Random random = new System.Random(41527);
        readonly List<Vector3> telegraphVertices = new List<Vector3>(1024);
        readonly List<Vector2> telegraphUv = new List<Vector2>(1024);
        readonly List<Color> telegraphColors = new List<Color>(1024);
        readonly List<int> telegraphIndices = new List<int>(2048);
        ParticleSystem sparks, droplets, dust, leaves, inkChips;
        Mesh telegraphMesh;
        Transform telegraphTransform;
        MeshRenderer telegraphRenderer;
        MaterialPropertyBlock telegraphProperties;
        bool initialized, telegraphActive;
        float clock, nextLeafAt = 2.4f, telegraphStarted, telegraphRadius, telegraphHalfAngle, telegraphDuration;
        Vector3 telegraphOrigin, telegraphForward = Vector3.forward;
        bool telegraphUnblockable;
        int nextRipple, nextFlash, ownedMaterials, ownedMeshes;
        ArtProfile profile = new ArtProfile();

        public bool IsInitialized => initialized;
        public int BoundFighterCount => (ValidBlade(blades[0]) ? 1 : 0) + (ValidBlade(blades[1]) ? 1 : 0);
        public int ActiveBladeWindowCount => (blades[0].active ? 1 : 0) + (blades[1].active ? 1 : 0);
        public int RibbonVertexCount => (blades[0].mesh ? blades[0].mesh.vertexCount : 0) + (blades[1].mesh ? blades[1].mesh.vertexCount : 0);
        public int ActiveParticleCount { get { int count = 0; foreach (var ps in systems) if (ps) count += ps.particleCount; return count; } }
        public int ParticleCapacity => initialized ? SparkLimit + WaterLimit + DustLimit + LeafLimit + InkLimit : 0;
        public int ParticleSystemCount => systems.Count;
        public int ActiveRippleCount { get { int count = 0; foreach (var r in ripples) if (r != null && r.active) count++; return count; } }
        public int RippleCapacity => initialized ? RippleSlots : 0;
        public int ActiveFlashCount { get { int count = 0; foreach (var f in flashes) if (f != null && f.active) count++; return count; } }
        public int FlashCapacity => initialized ? FlashSlots : 0;
        public bool TelegraphActive => telegraphActive;
        public Vector3 TelegraphOrigin => telegraphOrigin;
        public Vector3 TelegraphForward => telegraphForward;
        public float TelegraphRadius => telegraphRadius;
        public float TelegraphHalfAngle => telegraphHalfAngle;
        public float TelegraphDuration => telegraphDuration;
        public bool TelegraphUnblockable => telegraphUnblockable;
        public int TelegraphVertexCount => telegraphMesh ? telegraphMesh.vertexCount : 0;
        public int OwnedMaterialCount => ownedMaterials;
        public int OwnedMeshCount => ownedMeshes;

        static Color Hex(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool ValidBlade(Blade blade) => blade.root && blade.bladeBase && blade.bladeTip;
        static Vector3 Direction(Vector3 direction)
        {
            if (!Finite(direction) || direction.sqrMagnitude < .000001f) return Vector3.forward;
            return direction.normalized;
        }
        static Vector3 GroundDirection(Vector3 direction)
        {
            direction.y = 0;
            return Direction(direction);
        }
        static bool InCourt(Vector3 point) => Mathf.Abs(point.x) <= 7.1f && Mathf.Abs(point.z) <= 9.1f;
        WuxiaLegacyLevel LegacyLevel
        {
            get
            {
                var level = WuxiaLegacyLevel.Active;
                // Editor preview scenes must not query the loaded gameplay level.
                return level && level.gameObject.scene == gameObject.scene ? level : null;
            }
        }
        bool TrySurface(Vector3 point, out float surfaceY, out bool water)
        {
            var level = LegacyLevel;
            surfaceY = point.y; water = false;
            if (level)
            {
                // Query with the unmodified event Y so stacked floors stay distinct.
                if (!level.TryGroundHeight(point, out float groundY) || !Finite(groundY)) return false;
                surfaceY = groundY;
                water = level.IsWaterAt(point);
                if (water)
                {
                    float waterY = level.WaterSurfaceHeightAt(point);
                    if (Finite(waterY)) surfaceY = Mathf.Max(groundY, waterY);
                    else water = false;
                }
                return true;
            }
            // The original isolated water court has one authored surface near Y=0.
            surfaceY = 0;
            water = DuelArt.IsOriginalCourtWaterAt(point);
            return InCourt(point);
        }
        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
        Vector3 Scatter() => new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1));

        void EnsureInitialized()
        {
            if (initialized) return;
            var ribbonShader = Resources.Load<Shader>("Wuxia/VFX/Shaders/Ribbon");
            var particleShader = Resources.Load<Shader>("Wuxia/VFX/Shaders/Particle");
            if (!ribbonShader || !particleShader)
                throw new InvalidOperationException("Water-court VFX shaders are missing from Resources/Wuxia/VFX/Shaders.");
            var profileAsset = Resources.Load<TextAsset>("Wuxia/VFX/WaterCourtVfxProfile");
            if (profileAsset) profile = JsonUtility.FromJson<ArtProfile>(profileAsset.text) ?? new ArtProfile();
            profile.Validate();
            Material ribbonMaterial = NewMaterial("VFX · 纸白墨尾剑迹", ribbonShader, Color.white, profile.ribbonIntensity);
            ribbonMaterial.SetFloat("_Breakup", profile.inkBreakup);
            Material sparkMaterial = NewMaterial("VFX · 钢火", particleShader, Gold, profile.sparkIntensity);
            sparkMaterial.SetFloat("_HotCore", 1);
            sparkMaterial.SetFloat("_UseMaterialTint", 1);
            Material waterMaterial = NewMaterial("VFX · 水珠", particleShader, Water, 1f);
            waterMaterial.SetFloat("_UseMaterialTint", 1);
            Material rippleMaterial = NewMaterial("VFX · 水纹", particleShader, Color.white, 1f);
            rippleMaterial.renderQueue = 3050;
            Material dustMaterial = NewMaterial("VFX · 薄尘", particleShader, Fog, .85f);
            dustMaterial.SetFloat("_UseMaterialTint", 1);
            dustMaterial.SetFloat("_Softness", 1);
            Material leafMaterial = NewMaterial("VFX · 朱枫", particleShader, Cinnabar, .75f);
            leafMaterial.SetFloat("_UseMaterialTint", 1);
            Material chipMaterial = NewMaterial("VFX · 墨屑", particleShader, Color.Lerp(Ink, Cinnabar, .25f), .8f);
            chipMaterial.SetFloat("_UseMaterialTint", 1);
            Material flashMaterial = NewMaterial("VFX · 触刃瞬光", particleShader, Color.white, profile.contactIntensity);
            Material warningMaterial = NewMaterial("VFX · 扇形预警", particleShader, Color.white, 1f);
            // Shallow water is transparent at 3000. Explicit ordering avoids its
            // large bounds being sorted over a small indicator on the surface.
            warningMaterial.renderQueue = 3100;
            for (int i = 0; i < blades.Length; i++)
            {
                var b = blades[i];
                b.mesh = NewMesh(i == 0 ? "HeroBladeRibbonMesh" : "BossBladeRibbonMesh", true);
                b.renderer = MeshNode(i == 0 ? "HeroBladeRibbon" : "BossBladeRibbon", b.mesh, ribbonMaterial).GetComponent<MeshRenderer>();
                b.renderer.enabled = false;
            }
            Mesh sparkMesh = MakeSparkMesh();
            Mesh dropMesh = MakeOctahedron("VFX · 水滴", new Vector3(.48f, .8f, .48f));
            Mesh chipMesh = MakeOctahedron("VFX · 细碎片", new Vector3(.65f, .19f, .95f));
            Mesh leafMesh = MakeLeaf();
            sparks = MakeParticles("SteelSparks", SparkLimit, sparkMaterial, sparkMesh, .72f, .18f, true);
            droplets = MakeParticles("WaterDroplets", WaterLimit, waterMaterial, dropMesh, 1, .08f, true);
            dust = MakeParticles("StoneDust", DustLimit, dustMaterial, null, -.025f, .4f, false);
            leaves = MakeParticles("MapleLeaves", LeafLimit, leafMaterial, leafMesh, .06f, .2f, false);
            inkChips = MakeParticles("InkFragments", InkLimit, chipMaterial, chipMesh, .48f, .24f, false);
            Mesh ringMesh = MakeRipple();
            for (int i = 0; i < ripples.Length; i++)
            {
                var node = MeshNode("WaterRipple_" + i.ToString("00"), ringMesh, rippleMaterial);
                var ripple = new Ripple { transform = node, renderer = node.GetComponent<MeshRenderer>() };
                ripple.renderer.enabled = false;
                ripples[i] = ripple;
            }
            Mesh flashMesh = MakeFlash();
            for (int i = 0; i < flashes.Length; i++)
            {
                var node = MeshNode("BladeContact_" + i.ToString("00"), flashMesh, flashMaterial);
                var flash = new Flash { transform = node, renderer = node.GetComponent<MeshRenderer>() };
                flash.renderer.enabled = false;
                flashes[i] = flash;
            }
            telegraphMesh = NewMesh("AttackTelegraphMesh", true);
            telegraphTransform = MeshNode("AttackTelegraph", telegraphMesh, warningMaterial);
            telegraphRenderer = telegraphTransform.GetComponent<MeshRenderer>();
            telegraphRenderer.enabled = false;
            telegraphProperties = new MaterialPropertyBlock();
            initialized = true;
        }

        Material NewMaterial(string label, Shader shader, Color color, float intensity)
        {
            var material = new Material(shader) { name = label };
            material.SetColor(BaseColorId, color);
            material.SetFloat(IntensityId, intensity);
            owned.Add(material); ownedMaterials++;
            return material;
        }
        Mesh NewMesh(string label, bool dynamic = false)
        {
            var mesh = new Mesh { name = label };
            if (dynamic) mesh.MarkDynamic();
            owned.Add(mesh); ownedMeshes++;
            return mesh;
        }
        Transform NewNode(string label)
        {
            var node = new GameObject(label);
            node.transform.SetParent(transform, false);
            ownedNodes.Add(node);
            return node.transform;
        }
        Transform MeshNode(string label, Mesh mesh, Material material)
        {
            var node = NewNode(label);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return node;
        }
        ParticleSystem MakeParticles(string label, int capacity, Material material, Mesh mesh, float gravity, float drag, bool velocityAligned)
        {
            var ps = NewNode(label).gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 5;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = capacity; main.startSpeed = 0; main.startLifetime = 1;
            main.gravityModifier = gravity; main.startSize = .05f;
            main.startRotation3D = mesh != null;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.stopAction = ParticleSystemStopAction.None;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .045f), new GradientAlphaKey(.7f, .4f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .7f), new Keyframe(.12f, 1), new Keyframe(1, .15f)));
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = drag;
            limit.multiplyDragByParticleSize = false; limit.multiplyDragByParticleVelocity = true;
            if (!velocityAligned)
            {
                var rotation = ps.rotationOverLifetime; rotation.enabled = true; rotation.separateAxes = true;
                rotation.x = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
                rotation.y = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);
                rotation.z = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            }
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mesh ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
            if (mesh) renderer.mesh = mesh;
            // This compact custom shader consumes CPU-expanded particle geometry and COLOR.
            // Do not use Unity's mesh-instancing layout without its procedural-instancing macros.
            renderer.enableGPUInstancing = false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
            renderer.alignment = velocityAligned ? ParticleSystemRenderSpace.Velocity : ParticleSystemRenderSpace.World;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.maxParticleSize = .035f;
            ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(415 + systems.Count * 37);
            ps.Play(); systems.Add(ps);
            return ps;
        }

        public void BindFighter(bool isBoss, Transform root, Transform bladeBase, Transform bladeTip)
        {
            EnsureInitialized();
            var blade = blades[isBoss ? 1 : 0];
            blade.root = root; blade.bladeBase = bladeBase; blade.bladeTip = bladeTip;
            blade.active = false; blade.count = 0; blade.mesh.Clear(); blade.renderer.enabled = false;
        }
        public void SetBladeWindow(bool isBoss, bool active, WuxiaStrikeKind kind = WuxiaStrikeKind.Light)
        {
            EnsureInitialized();
            var blade = blades[isBoss ? 1 : 0];
            active &= ValidBlade(blade);
            if (active && (!blade.active || blade.kind != kind))
            {
                blade.count = 0;
                blade.mesh.Clear();
            }
            blade.active = active; blade.kind = kind;
        }

        public void PlayContact(Vector3 point, Vector3 direction, WuxiaContactKind kind)
        {
            if (!Finite(point) || !Finite(direction)) return;
            EnsureInitialized();
            direction = Direction(direction);
            int sparkCount = 0, chipCount = 3;
            float speed = 2.7f, flashSize = .15f, flashLife = .065f;
            Color contactColor = Paper;
            switch (kind)
            {
                case WuxiaContactKind.HeavyHit: chipCount = 6; speed = 2.4f; flashSize = .21f; break;
                case WuxiaContactKind.Guard: sparkCount = 12; chipCount = 0; speed = 3.2f; contactColor = Gold; break;
                case WuxiaContactKind.Parry: sparkCount = 20; chipCount = 2; speed = 4.1f; flashSize = .29f; flashLife = .09f; contactColor = Color.Lerp(Gold, Paper, .46f); break;
                case WuxiaContactKind.Hurt: sparkCount = 0; chipCount = 6; speed = 1.8f; flashSize = .1f; contactColor = Fog; break;
                case WuxiaContactKind.GuardBreak: chipCount = 12; speed = 2.1f; flashSize = .23f; flashLife = .085f; contactColor = Color.Lerp(Cinnabar, Paper, .2f); break;
            }
            Vector3 tangent = Vector3.Cross(direction, Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.right;
            tangent.Normalize();
            for (int i = 0; i < sparkCount; i++)
            {
                // Fans follow the impact tangent and reflected strike, not a spherical explosion.
                float side = kind == WuxiaContactKind.Guard ? 1 : (i % 2 == 0 ? 1 : -1);
                Vector3 velocity = Direction(-direction * Range(.25f, .65f) + tangent * side * Range(.25f, 1) + Vector3.up * Range(-.12f, .55f)) * Range(speed * .45f, speed);
                bool steelContact = kind == WuxiaContactKind.Guard || kind == WuxiaContactKind.Parry;
                Color sparkColor = steelContact ? Color.Lerp(Gold, Paper, Range(.15f, .68f)) : Color.Lerp(Fog, Paper, .65f);
                sparkColor.a = steelContact ? Range(.65f, .95f) : .48f;
                Emit(sparks, point + Scatter() * .018f, velocity, sparkColor, Range(.025f, .055f), Range(.12f, .28f));
            }
            for (int i = 0; i < chipCount; i++)
            {
                Color chipColor = kind == WuxiaContactKind.GuardBreak ? Color.Lerp(Ink, Cinnabar, Range(.15f, .65f)) : Color.Lerp(Ink, Fog, Range(.05f, .25f));
                chipColor.a = .5f;
                Emit(inkChips, point + Scatter() * .045f, (direction + Scatter() * .7f) * Range(.35f, 1.1f), chipColor, Range(.025f, .065f), Range(.18f, .38f));
            }
            if (kind == WuxiaContactKind.Hurt || kind == WuxiaContactKind.GuardBreak)
                EmitDust(point, direction * .25f, kind == WuxiaContactKind.GuardBreak ? 5 : 3, .12f);
            StartFlash(point, direction, contactColor, flashSize * .4f, flashLife);
        }

        public void PlayStep(Vector3 point, bool heavy = false)
        {
            if (!Finite(point) || !TrySurface(point, out float surfaceY, out bool water)) return;
            EnsureInitialized();
            Vector3 surfacePoint = new Vector3(point.x, surfaceY, point.z);
            point.y = surfaceY + .035f;
            if (!water) { EmitDust(point, Vector3.zero, heavy ? 7 : 3, heavy ? .18f : .11f); return; }
            int count = heavy ? 10 : 5;
            for (int i = 0; i < count; i++)
            {
                float angle = Range(0, Mathf.PI * 2);
                float vertical = Range(heavy ? .85f : .45f, heavy ? 1.6f : .95f);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Range(.18f, heavy ? .85f : .55f) + Vector3.up * vertical;
                Emit(droplets, point + Scatter() * .035f, velocity, WithAlpha(Water, Range(.42f, .75f)), Range(.024f, .045f), Mathf.Min(.48f, vertical * .2f));
            }
            StartRipple(surfacePoint, .1f, heavy ? .72f : .48f, heavy ? .72f : .6f, heavy ? .4f : .29f);
            if (heavy) StartRipple(surfacePoint + new Vector3(.025f, 0, -.02f), .06f, .47f, .48f, .22f);
        }
        public void PlayDodge(Vector3 point, Vector3 direction)
        {
            if (!Finite(point) || !Finite(direction) || !TrySurface(point, out float surfaceY, out bool water)) return;
            EnsureInitialized(); direction = GroundDirection(direction);
            Vector3 eventPoint = point;
            Vector3 surfacePoint = new Vector3(point.x, surfaceY, point.z);
            point.y = surfaceY + .04f;
            if (!water) { EmitDust(point, -direction * .65f, 10, .16f); return; }
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            for (int i = 0; i < 17; i++)
            {
                float vertical = Range(.55f, 1.45f);
                var velocity = -direction * Range(.6f, 1.8f) + side * Range(-.65f, .65f) + Vector3.up * vertical;
                Emit(droplets, point + side * Range(-.12f, .12f), velocity, WithAlpha(Water, Range(.4f, .7f)), Range(.023f, .052f), vertical * .19f);
            }
            StartRipple(surfacePoint, .12f, .65f, .62f, .3f);
            Vector3 second = eventPoint + direction * .26f;
            if (TrySurface(second, out float secondY, out bool secondWater) && secondWater)
            {
                second.y = secondY;
                StartRipple(second, .05f, .38f, .46f, .21f);
            }
        }
        public void PlayDeath(Vector3 point)
        {
            if (!Finite(point)) return;
            EnsureInitialized();
            bool hasSurface = TrySurface(point, out float surfaceY, out bool water);
            Vector3 surfacePoint = new Vector3(point.x, surfaceY, point.z);
            point.y = LegacyLevel ? surfaceY + .04f : Mathf.Max(.04f, point.y);
            EmitDust(point + Vector3.up * .08f, Vector3.zero, 12, .15f);
            for (int i = 0; i < 3; i++)
                Emit(leaves, point + Scatter() * .18f + Vector3.up * .12f, new Vector3(Range(-.32f, .32f), Range(.15f, .35f), Range(-.28f, .28f)), WithAlpha(Cinnabar, .45f), Range(.055f, .085f), Range(.65f, 1.1f));
            if (hasSurface && water) StartRipple(surfacePoint, .18f, .85f, 1, .19f);
        }

        void Emit(ParticleSystem ps, Vector3 point, Vector3 velocity, Color color, float size, float lifetime)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = point, velocity = velocity, startColor = color,
                startSize = size, startLifetime = Mathf.Max(.025f, lifetime),
                rotation3D = ps == sparks || ps == droplets ? Vector3.zero : new Vector3(Range(0, 360), Range(0, 360), Range(0, 360)),
                applyShapeToPosition = false
            };
            ps.Emit(emit, 1);
        }
        void EmitDust(Vector3 point, Vector3 drift, int count, float opacity)
        {
            for (int i = 0; i < count; i++)
                Emit(dust, point + Scatter() * .08f, drift + new Vector3(Range(-.2f, .2f), Range(.09f, .28f), Range(-.2f, .2f)),
                    WithAlpha(Color.Lerp(Ink, Fog, Range(.35f, .65f)), opacity), Range(.11f, .24f), Range(.35f, .8f));
        }
        static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
        void StartFlash(Vector3 point, Vector3 direction, Color color, float scale, float duration)
        {
            var flash = flashes[nextFlash]; nextFlash = (nextFlash + 1) % flashes.Length;
            flash.active = true; flash.started = clock; flash.duration = duration; flash.scale = scale; flash.color = color;
            flash.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Direction(direction)) * Quaternion.Euler(0, 0, Range(0, 180)));
            flash.transform.localScale = Vector3.one * scale;
            flash.renderer.enabled = true;
            flash.properties.SetColor(BaseColorId, WithAlpha(color, .9f)); flash.renderer.SetPropertyBlock(flash.properties);
        }
        void StartRipple(Vector3 point, float startRadius, float endRadius, float duration, float alpha)
        {
            var ripple = ripples[nextRipple]; nextRipple = (nextRipple + 1) % ripples.Length;
            ripple.active = true; ripple.started = clock; ripple.duration = duration;
            ripple.startRadius = startRadius; ripple.endRadius = endRadius; ripple.alpha = alpha;
            ripple.transform.SetPositionAndRotation(new Vector3(point.x, point.y + .028f + Range(0, .002f), point.z), Quaternion.Euler(0, Range(0, 360), 0));
            ripple.transform.localScale = new Vector3(startRadius, 1, startRadius);
            ripple.renderer.enabled = true;
            ripple.properties.SetColor(BaseColorId, WithAlpha(Water, alpha)); ripple.renderer.SetPropertyBlock(ripple.properties);
        }

        public void BeginTelegraph(Vector3 origin, Vector3 forward, float radius, float halfAngle, float duration, bool unblockable)
        {
            if (!Finite(origin) || !Finite(forward) || !Finite(radius) || !Finite(halfAngle) || !Finite(duration)) return;
            EnsureInitialized(); ClearTelegraph();
            if (radius <= 0 || halfAngle <= 0 || duration <= 0) return;
            telegraphRadius = radius; telegraphHalfAngle = Mathf.Min(180, halfAngle); telegraphDuration = duration;
            telegraphStarted = clock; telegraphUnblockable = unblockable; telegraphActive = true;
            UpdateTelegraph(origin, forward); BuildTelegraph();
            telegraphRenderer.enabled = true;
            ApplyTelegraphOpacity(0);
        }
        public void UpdateTelegraph(Vector3 origin, Vector3 forward)
        {
            if (!telegraphActive || !Finite(origin) || !Finite(forward)) return;
            telegraphOrigin = origin; telegraphForward = GroundDirection(forward);
            Vector3 surfaceOrigin = origin;
            if (LegacyLevel)
            {
                TrySurface(origin, out float surfaceY, out _);
                // Missing ground retains the event's level instead of jumping to Y=0.
                surfaceOrigin.y = surfaceY + .028f;
            }
            else
            {
                // Preserve the original court's -0.04 m collision-plinth regression.
                surfaceOrigin.y = Mathf.Max(origin.y + .028f, .028f);
            }
            telegraphTransform.SetPositionAndRotation(surfaceOrigin, Quaternion.LookRotation(telegraphForward));
        }
        public void ClearTelegraph()
        {
            telegraphActive = false;
            if (telegraphRenderer) telegraphRenderer.enabled = false;
            if (telegraphMesh) telegraphMesh.Clear();
        }
        static Vector3 Polar(float radius, float angle)
        {
            float radians = angle * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians) * radius, 0, Mathf.Cos(radians) * radius);
        }
        void TelegraphQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int index = telegraphVertices.Count;
            telegraphVertices.Add(a); telegraphVertices.Add(b); telegraphVertices.Add(c); telegraphVertices.Add(d);
            telegraphUv.Add(Vector2.zero); telegraphUv.Add(Vector2.right); telegraphUv.Add(Vector2.one); telegraphUv.Add(Vector2.up);
            for (int i = 0; i < 4; i++) telegraphColors.Add(color);
            telegraphIndices.Add(index); telegraphIndices.Add(index + 1); telegraphIndices.Add(index + 2);
            telegraphIndices.Add(index); telegraphIndices.Add(index + 2); telegraphIndices.Add(index + 3);
        }
        void BuildTelegraph()
        {
            telegraphVertices.Clear(); telegraphIndices.Clear(); telegraphUv.Clear(); telegraphColors.Clear();
            // Blended primitives are ordered: ink backing first, then the authored color strokes.
            // Both layers stay strictly inside the same authoritative sector.
            AppendTelegraphLayer(true);
            AppendTelegraphLayer(false);
            telegraphMesh.SetVertices(telegraphVertices); telegraphMesh.SetUVs(0, telegraphUv);
            telegraphMesh.SetColors(telegraphColors); telegraphMesh.SetTriangles(telegraphIndices, 0); telegraphMesh.RecalculateBounds();
        }
        void AppendTelegraphLayer(bool backing)
        {
            float r = telegraphRadius, half = telegraphHalfAngle;
            int segments = Mathf.Clamp(Mathf.CeilToInt(half * 2 / 3), 8, 120);
            Color outer = backing ? WithAlpha(Ink, 1) : telegraphUnblockable ? Cinnabar : Color.Lerp(Paper, Gold, .36f);
            for (int i = 0; i < segments; i++)
            {
                // The outermost vertices are exactly the supplied radius. Every other vertex is inset.
                float a = Mathf.Lerp(-half, half, (float)i / segments), b = Mathf.Lerp(-half, half, (float)(i + 1) / segments);
                bool omit = telegraphUnblockable ? i % 7 == 4 || i % 7 == 5 : i % 9 == 6;
                if (omit && i != 0 && i != segments - 1) continue;
                float inner = r * (backing ? .955f : telegraphUnblockable ? .978f : .985f);
                TelegraphQuad(Polar(inner, a), Polar(r, a), Polar(r, b), Polar(inner, b), outer);
                if (!telegraphUnblockable && i % 9 < 4)
                    TelegraphQuad(Polar(r * (backing ? .918f : .932f), a), Polar(r * (backing ? .953f : .941f), a),
                        Polar(r * (backing ? .953f : .941f), b), Polar(r * (backing ? .918f : .932f), b), backing ? outer : WithAlpha(Paper, .8f));
            }
            float edgeWidth = Mathf.Min(backing ? 2.4f : 1.15f, half * (backing ? .2f : .1f));
            float edgeStart = r * (backing ? .69f : .71f);
            TelegraphQuad(Polar(edgeStart, -half), Polar(r, -half), Polar(r, -half + edgeWidth), Polar(edgeStart, -half + edgeWidth), outer);
            TelegraphQuad(Polar(edgeStart, half - edgeWidth), Polar(r, half - edgeWidth), Polar(r, half), Polar(edgeStart, half), outer);
            if (telegraphUnblockable)
            {
                // Inward teeth differ from the blockable double arc without filling the attack sector.
                int teeth = half < 45 ? 3 : 5;
                for (int i = 0; i < teeth; i++)
                {
                    float center = Mathf.Lerp(-half * .72f, half * .72f, teeth == 1 ? .5f : (float)i / (teeth - 1));
                    float width = Mathf.Min(backing ? 4.7f : 3.3f, half * (backing ? .15f : .1f));
                    float innerTip = r * (backing ? .815f : .84f), innerBack = r * (backing ? .9f : .88f);
                    float edge = r * (backing ? .94f : .97f);
                    Color tooth = backing ? outer : WithAlpha(Cinnabar, .95f);
                    TelegraphQuad(Polar(edge, center - width), Polar(r, center - width), Polar(innerTip, center), Polar(innerBack, center), tooth);
                    TelegraphQuad(Polar(innerBack, center), Polar(innerTip, center), Polar(r, center + width), Polar(edge, center + width), tooth);
                }
            }
        }
        void ApplyTelegraphOpacity(float phase)
        {
            float opacity = Mathf.Lerp(profile.telegraphStartOpacity, telegraphUnblockable ? profile.unblockableEndOpacity : profile.blockableEndOpacity, Mathf.SmoothStep(0, 1, phase));
            telegraphProperties.SetColor(BaseColorId, new Color(1, 1, 1, opacity));
            telegraphRenderer.SetPropertyBlock(telegraphProperties);
        }

        void LateUpdate() { if (initialized) Tick(Time.deltaTime); }
        void Tick(float dt)
        {
            if (!Finite(dt) || dt < 0) return;
            clock += dt;
            foreach (var blade in blades) TickBlade(blade);
            foreach (var ripple in ripples)
            {
                if (!ripple.active) continue;
                float age = (clock - ripple.started) / ripple.duration;
                if (age >= 1) { ripple.active = false; ripple.renderer.enabled = false; continue; }
                float radius = Mathf.Lerp(ripple.startRadius, ripple.endRadius, 1 - Mathf.Pow(1 - age, 1.6f));
                ripple.transform.localScale = new Vector3(radius, 1, radius);
                ripple.properties.SetColor(BaseColorId, WithAlpha(Water, ripple.alpha * Mathf.Pow(1 - age, 1.45f)));
                ripple.renderer.SetPropertyBlock(ripple.properties);
            }
            foreach (var flash in flashes)
            {
                if (!flash.active) continue;
                float age = (clock - flash.started) / flash.duration;
                if (age >= 1) { flash.active = false; flash.renderer.enabled = false; continue; }
                flash.transform.localScale = Vector3.one * flash.scale * Mathf.Lerp(.85f, 1.16f, age);
                flash.properties.SetColor(BaseColorId, WithAlpha(flash.color, (1 - age) * (1 - age) * .9f));
                flash.renderer.SetPropertyBlock(flash.properties);
            }
            if (telegraphActive)
            {
                float phase = (clock - telegraphStarted) / telegraphDuration;
                // Duration drives the visual envelope only. Gameplay may advance
                // with capped/substepped delta time, so only its confirmed contact
                // or cancellation can clear the authoritative attack warning.
                ApplyTelegraphOpacity(Mathf.Clamp01(phase));
            }
            if (BoundFighterCount > 0 && clock >= nextLeafAt)
            {
                nextLeafAt = clock + Range(profile.ambientLeafIntervalMin, profile.ambientLeafIntervalMax);
                float side = random.Next(2) == 0 ? -1 : 1;
                Vector3 point;
                var level = LegacyLevel;
                if (level)
                {
                    Bounds bounds = level.BossBounds;
                    point = new Vector3(bounds.center.x + side * bounds.extents.x * Range(.72f, .9f),
                        bounds.center.y, Mathf.Lerp(bounds.min.z, bounds.max.z, Range(.15f, .85f)));
                    if (!Finite(point) || !level.TryGroundHeight(point, out float groundY) || !Finite(groundY)) return;
                    point.y = Range(Mathf.Clamp(groundY + 1.7f, bounds.min.y, bounds.max.y),
                        Mathf.Clamp(groundY + 3.1f, bounds.min.y, bounds.max.y));
                }
                else point = new Vector3(side * Range(6.6f, 7.8f), Range(1.7f, 3.1f), Range(-5.7f, 6.3f));
                Emit(leaves, point, new Vector3(-side * Range(.15f, .3f), -.12f, Range(-.15f, .2f)), WithAlpha(Cinnabar, .72f), Range(.07f, .105f), Range(2.4f, 3.8f));
            }
        }
        void TickBlade(Blade blade)
        {
            float lifetime = blade.kind == WuxiaStrikeKind.Heavy ? profile.heavyRibbonLifetime : blade.kind == WuxiaStrikeKind.Thrust ? profile.thrustRibbonLifetime : profile.lightRibbonLifetime;
            int remove = 0;
            while (remove < blade.count && clock - blade.times[remove] >= lifetime) remove++;
            if (remove > 0)
            {
                blade.count -= remove;
                Array.Copy(blade.bases, remove, blade.bases, 0, blade.count);
                Array.Copy(blade.tips, remove, blade.tips, 0, blade.count);
                Array.Copy(blade.times, remove, blade.times, 0, blade.count);
            }
            if (!ValidBlade(blade)) blade.active = false;
            if (blade.active)
            {
                Vector3 from = blade.bladeBase.position, to = blade.bladeTip.position;
                if (Finite(from) && Finite(to) && Vector3.SqrMagnitude(to - from) > .0004f)
                {
                    int last = blade.count - 1;
                    // A teleport or abrupt rebind never draws a bridge across the court.
                    if (last >= 0 && (Vector3.Distance(blade.bases[last], from) > 1.8f || Vector3.Distance(blade.tips[last], to) > 2.6f))
                        blade.count = 0;
                    if (blade.count == 0 || Vector3.SqrMagnitude(blade.bases[blade.count - 1] - from) + Vector3.SqrMagnitude(blade.tips[blade.count - 1] - to) > .000004f)
                    {
                        if (blade.count == RibbonSamples)
                        {
                            Array.Copy(blade.bases, 1, blade.bases, 0, RibbonSamples - 1);
                            Array.Copy(blade.tips, 1, blade.tips, 0, RibbonSamples - 1);
                            Array.Copy(blade.times, 1, blade.times, 0, RibbonSamples - 1); blade.count--;
                        }
                        int index = blade.count++;
                        blade.bases[index] = from; blade.tips[index] = to; blade.times[index] = clock;
                    }
                }
            }
            blade.vertices.Clear(); blade.uv.Clear(); blade.colors.Clear(); blade.indices.Clear();
            if (blade.count < 2) { blade.mesh.Clear(); blade.renderer.enabled = false; return; }
            for (int i = 0; i < blade.count; i++)
            {
                float freshness = Mathf.Clamp01(1 - (clock - blade.times[i]) / lifetime);
                float u = (float)i / (blade.count - 1);
                // Base-to-tip mesh remains on the actual swept blade; no detached crescent billboard.
                Vector3 start = Vector3.Lerp(blade.bases[i], blade.tips[i], .1f);
                Vector3 mid = Vector3.Lerp(blade.bases[i], blade.tips[i], .78f);
                blade.vertices.Add(transform.InverseTransformPoint(start));
                blade.vertices.Add(transform.InverseTransformPoint(mid));
                blade.vertices.Add(transform.InverseTransformPoint(blade.tips[i]));
                blade.uv.Add(new Vector2(u, 0)); blade.uv.Add(new Vector2(u, .78f)); blade.uv.Add(new Vector2(u, 1));
                float alpha = freshness * freshness * (blade.kind == WuxiaStrikeKind.Heavy ? profile.heavyRibbonOpacity : profile.ribbonOpacity);
                blade.colors.Add(WithAlpha(Color.Lerp(Ink, Fog, .55f), alpha * .36f));
                blade.colors.Add(WithAlpha(Fog, alpha * .7f));
                blade.colors.Add(WithAlpha(Paper, alpha));
                if (i == 0) continue;
                int p = (i - 1) * 3, n = i * 3;
                blade.indices.Add(p); blade.indices.Add(n); blade.indices.Add(p + 1);
                blade.indices.Add(p + 1); blade.indices.Add(n); blade.indices.Add(n + 1);
                blade.indices.Add(p + 1); blade.indices.Add(n + 1); blade.indices.Add(p + 2);
                blade.indices.Add(p + 2); blade.indices.Add(n + 1); blade.indices.Add(n + 2);
            }
            blade.mesh.Clear(); blade.mesh.SetVertices(blade.vertices); blade.mesh.SetUVs(0, blade.uv);
            blade.mesh.SetColors(blade.colors); blade.mesh.SetTriangles(blade.indices, 0); blade.mesh.RecalculateBounds();
            blade.renderer.enabled = true;
        }

#if UNITY_EDITOR
        /// <summary>Editor preview only: uses the same local clock and geometry path as LateUpdate.</summary>
        public void EditorSimulate(float dt)
        {
            if (!Finite(dt) || dt < 0) return;
            EnsureInitialized(); Tick(dt);
            foreach (var ps in systems) ps.Simulate(dt, false, false, true);
        }
#endif
        public void ResetEffects()
        {
            if (!initialized) return;
            foreach (var blade in blades) { blade.active = false; blade.count = 0; blade.mesh.Clear(); blade.renderer.enabled = false; }
            foreach (var ps in systems) { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Clear(true); ps.Play(); }
            foreach (var ripple in ripples) { ripple.active = false; ripple.renderer.enabled = false; }
            foreach (var flash in flashes) { flash.active = false; flash.renderer.enabled = false; }
            ClearTelegraph(); nextRipple = nextFlash = 0; clock = 0; nextLeafAt = 2.4f;
        }
        void OnDisable() { ResetEffects(); }
        void OnDestroy()
        {
            foreach (var ps in systems) if (ps) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var node in ownedNodes) if (node) Release(node);
            foreach (var resource in owned) if (resource) Release(resource);
            owned.Clear(); ownedNodes.Clear(); systems.Clear(); initialized = false;
        }
        static void Release(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        Mesh MakeOctahedron(string label, Vector3 scale)
        {
            var mesh = NewMesh(label);
            mesh.vertices = new[] { Vector3.Scale(Vector3.right, scale), Vector3.Scale(Vector3.left, scale), Vector3.Scale(Vector3.up, scale), Vector3.Scale(Vector3.down, scale), Vector3.Scale(Vector3.forward, scale), Vector3.Scale(Vector3.back, scale) };
            mesh.triangles = new[] { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 };
            mesh.colors = new[] { Color.white, WithAlpha(Color.white, .7f), Color.white, WithAlpha(Color.white, .6f), Color.white, WithAlpha(Color.white, .6f) };
            mesh.uv = new[] { Vector2.right, Vector2.zero, Vector2.up, Vector2.zero, Vector2.one, Vector2.zero };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        Mesh MakeSparkMesh()
        {
            // A short faceted chip, not a long star ray. Longitudinal UV locates its hot center.
            var mesh = MakeOctahedron("VFX · 短锐钢屑", new Vector3(.2f, .14f, .6f));
            mesh.uv = new[]
            {
                new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), new Vector2(1, .5f), new Vector2(0, .5f)
            };
            mesh.colors = new[]
            {
                Color.white, Color.white, Color.white, Color.white,
                WithAlpha(Color.white, .45f), WithAlpha(Color.white, .15f)
            };
            return mesh;
        }
        Mesh MakeLeaf()
        {
            var mesh = NewMesh("VFX · 五裂枫叶");
            Vector2[] outline = { new Vector2(0, 1), new Vector2(.19f, .45f), new Vector2(.68f, .66f), new Vector2(.43f, .13f), new Vector2(.92f, .06f), new Vector2(.39f, -.22f), new Vector2(.24f, -.6f), new Vector2(0, -.4f), new Vector2(-.24f, -.6f), new Vector2(-.39f, -.22f), new Vector2(-.92f, .06f), new Vector2(-.43f, .13f), new Vector2(-.68f, .66f), new Vector2(-.19f, .45f) };
            var vertices = new Vector3[outline.Length + 1]; var colors = new Color[vertices.Length]; var uv = new Vector2[vertices.Length];
            var triangles = new int[outline.Length * 3]; vertices[0] = new Vector3(0, .12f, 0); colors[0] = Color.white; uv[0] = Vector2.one * .5f;
            for (int i = 0; i < outline.Length; i++)
            {
                vertices[i + 1] = new Vector3(outline[i].x, i % 2 == 0 ? 0 : .035f, outline[i].y);
                colors[i + 1] = new Color(.68f, .72f, .74f, 1); uv[i + 1] = outline[i] * .5f + Vector2.one * .5f;
                triangles[i * 3] = 0; triangles[i * 3 + 1] = i + 1; triangles[i * 3 + 2] = (i + 1) % outline.Length + 1;
            }
            mesh.vertices = vertices; mesh.colors = colors; mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        Mesh MakeRipple()
        {
            var mesh = NewMesh("VFX · 断边细水纹");
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            const int segments = 72;
            for (int i = 0; i < segments; i++)
            {
                if (i % 17 == 8 || i % 17 == 9) continue;
                float a = i * 360f / segments, b = (i + 1) * 360f / segments;
                float width = .018f + .007f * Mathf.Sin(i * 1.7f);
                int at = vertices.Count;
                vertices.Add(Polar(1 - width, a)); vertices.Add(Polar(1, a)); vertices.Add(Polar(1, b)); vertices.Add(Polar(1 - width, b));
                colors.Add(WithAlpha(Color.white, .25f)); colors.Add(Color.white); colors.Add(Color.white); colors.Add(WithAlpha(Color.white, .25f));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                triangles.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            }
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); return mesh;
        }
        Mesh MakeFlash()
        {
            var mesh = NewMesh("VFX · 三维触刃瞬光");
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var uv = new List<Vector2>(); var indices = new List<int>();
            for (int axis = 0; axis < 3; axis++)
            {
                Quaternion rotation = axis == 0 ? Quaternion.identity : axis == 1 ? Quaternion.Euler(0, 90, 28) : Quaternion.Euler(90, 0, -34);
                int first = vertices.Count;
                vertices.Add(rotation * new Vector3(-1, 0, 0)); vertices.Add(rotation * new Vector3(0, .095f, 0));
                vertices.Add(rotation * new Vector3(1, 0, 0)); vertices.Add(rotation * new Vector3(0, -.095f, 0));
                colors.Add(WithAlpha(Color.white, 0)); colors.Add(Color.white); colors.Add(WithAlpha(Color.white, 0)); colors.Add(Color.white);
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds(); return mesh;
        }
    }
}
