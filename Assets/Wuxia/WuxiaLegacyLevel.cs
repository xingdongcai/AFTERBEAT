using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Original Clockyard route in XZ on continuous flat ground; independent actors and outdoor art.</summary>
    public sealed class WuxiaLegacyLevel : MonoBehaviour
    {
        public enum SurfaceKind { Floor, Wall, Obstacle, Ceiling }
        [Serializable] public struct Surface
        {
            public string source;
            public SurfaceKind kind;
            public Vector3 center, size;
            public Quaternion rotation;
        }
        [Serializable] public sealed class Gate
        {
            public Transform root;
            public Collider[] blockers;
            public float width, height;
            [NonSerialized] public Transform left, right;
            [NonSerialized] public bool open;
        }
        [Serializable] public sealed class TerrainMesh
        {
            public Transform root;
            public Mesh mesh;
        }
        public const string ResourcePath = "Wuxia/LegacyLevel/WuxiaLegacyCollision";
        public const string BuildMode = "FlatOutdoor";
        [HideInInspector] public bool flatOutdoor;
        public static WuxiaLegacyLevel Active { get; private set; }
        [HideInInspector] public Surface[] surfaces = Array.Empty<Surface>();
        [HideInInspector] public Collider[] groundColliders = Array.Empty<Collider>();
        [HideInInspector] public Gate[] gates = Array.Empty<Gate>();
        [HideInInspector] public Vector3[] bridgeSupports = Array.Empty<Vector3>();
        [HideInInspector] public string sourceLayoutGuid;
        [HideInInspector] public TerrainMesh[] terrainMeshes = Array.Empty<TerrainMesh>();
        readonly List<UnityEngine.Object> owned = new();
        readonly Dictionary<string, GameObject> models = new();
        readonly Dictionary<string, Bounds> modelBounds = new();
        readonly Dictionary<Material, Material> propMaterials = new();
        bool dressed;

        public Vector3 Spawn => P(0, 0, -10.6f);
        public Vector3 FirstCheckpoint => P(0, 0, 14.6f);
        public Vector3 UpperCheckpoint => P(35.7f, 0, 53.4f);
        public Vector3[] GuardPositions => new[] { P(30.6f, 0, 51.6f), P(33, 0, 48.6f) };
        public Vector3 BossSpawn => P(55.2f, 0, 53.4f);
        public Vector3 Exit => P(58.8f, 0, 63.376f);
        public Bounds WorldBounds => new(P(34.1f, 0, 22.7f), new Vector3(85, 18, 81.4f));
        public Bounds GuardBounds => new(P(31.2f, 0, 50.4f), new Vector3(9.1f, 4, 9.1f));
        // Original encounter XZ safety inset, now on the same flat ground as every checkpoint.
        public Bounds BossBounds => new(P(60.6f, 0, 53.4f), new Vector3(19.4f, 4, 13.4f));
        Vector3 P(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));

        public static WuxiaLegacyLevel Create(Transform parent) => Create(parent, true);
        public static WuxiaLegacyLevel Create(Transform parent, bool dress)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (!prefab) throw new InvalidOperationException("Run AFTERBEAT/Bake Wuxia Legacy Level before entering the complete level.");
            var instance = Instantiate(prefab, parent, false);
            var level = instance.GetComponent<WuxiaLegacyLevel>();
            if (!level.flatOutdoor) throw new InvalidOperationException("Re-bake FlatOutdoor before entering the level.");
            Active = level;
            if (dress) level.Dress();
            for (int i = 0; i < level.gates.Length; i++) level.SetGateOpen(i, false);
            Physics.SyncTransforms();
            return level;
        }

#if UNITY_EDITOR
        public IDisposable EditorActivateForValidation() => new ValidationScope(this);
        sealed class ValidationScope : IDisposable
        {
            readonly WuxiaLegacyLevel previous;
            bool disposed;
            public ValidationScope(WuxiaLegacyLevel level) { previous = Active; Active = level; }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                Active = previous ? previous : null;
            }
        }
#endif

        // Nearby support probe only: at most 1.35m below the supplied feet, never a lower room across a pit.
        public bool TryGroundHeight(Vector3 position, out float y)
        {
            y = float.NegativeInfinity;
            var ray = new Ray(position + Vector3.up * .65f, Vector3.down);
            foreach (var collider in groundColliders)
                if (collider && collider.enabled && collider.gameObject.activeInHierarchy &&
                    collider.Raycast(ray, out var hit, 2) && hit.normal.y > .55f && hit.point.y > y)
                    y = hit.point.y;
            return !float.IsNegativeInfinity(y);
        }

        public void SetGateOpen(int index, bool open)
        {
            if (index < 0 || index >= gates.Length) throw new ArgumentOutOfRangeException(nameof(index));
            Gate gate = gates[index]; gate.open = open;
            foreach (var blocker in gate.blockers) if (blocker) blocker.enabled = !open;
            if (gate.left) gate.left.localRotation = Quaternion.Euler(0, open ? -85 : 0, 0);
            if (gate.right) gate.right.localRotation = Quaternion.Euler(0, open ? 85 : 0, 0);
        }

        // Current art direction is dry, continuous stone ground. Keep the VFX API stable.
        public bool IsWaterAt(Vector3 point) => false;
        public float WaterSurfaceHeightAt(Vector3 position)
            => TryGroundHeight(position, out float y) ? y : P(0,0,0).y;

        GameObject Model(string role)
        {
            if (!models.TryGetValue(role, out var prefab))
            {
                prefab = Resources.Load<GameObject>($"Wuxia/Rodin/{role}/{role}");
                if (!prefab) throw new InvalidOperationException("Missing Rodin level module: " + role);
                models.Add(role, prefab);
            }
            return prefab;
        }
        Transform Group(string name, Transform parent, Vector3 position)
        {
            var node = new GameObject(name).transform; node.SetParent(parent, false); node.localPosition = position; return node;
        }
        Bounds LocalBounds(GameObject instance)
        {
            Bounds bounds = default; bool first = true;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var box = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 p = box.center + Vector3.Scale(box.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    p = instance.transform.InverseTransformPoint(renderer.transform.TransformPoint(p));
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p);
                }
            }
            return bounds;
        }
        Transform Fit(string role, Transform parent, Vector3 center, Vector3 size, Quaternion rotation)
        {
            var mount = Group("Rodin_" + role, parent, center); mount.localRotation = rotation;
            var instance = Instantiate(Model(role), mount, false);
            SoftenProp(instance,role);
            if (!modelBounds.TryGetValue(role, out var bounds)) { bounds = LocalBounds(instance); modelBounds.Add(role, bounds); }
            var scale = new Vector3(size.x / Mathf.Max(.001f, bounds.size.x), size.y / Mathf.Max(.001f, bounds.size.y), size.z / Mathf.Max(.001f, bounds.size.z));
            instance.transform.localScale = Vector3.Scale(instance.transform.localScale, scale);
            instance.transform.localPosition = -Vector3.Scale(bounds.center, scale);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) { collider.enabled = false; if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider); }
            return mount;
        }
        Transform Place(string role, Transform parent, Vector3 feet, float scale = 1, float yaw = 0)
        {
            var instance = Instantiate(Model(role), parent, false);
            SoftenProp(instance,role);
            instance.name = "Rodin_" + role; feet.y = 0; instance.transform.localPosition = feet;
            instance.transform.localRotation = Quaternion.Euler(0, yaw, 0); instance.transform.localScale *= scale;
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) { collider.enabled = false; if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider); }
            return instance.transform;
        }
        void SoftenProp(GameObject instance,string role)
        {
            foreach(var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var source=materials[i];if(!source)continue;
                    if(!propMaterials.TryGetValue(source,out var material))
                    {
                        material=new Material(source){name=source.name+"_OutdoorMatte"};owned.Add(material);propMaterials.Add(source,material);
                        material.SetFloat("_Metallic",0);material.SetFloat("_Smoothness",.055f);material.SetFloat("_BumpScale",0);
                        material.DisableKeyword("_NORMALMAP");material.DisableKeyword("_METALLICSPECGLOSSMAP");
                        material.SetFloat("_SpecularHighlights",0);material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        if(role=="MapleCanopy")
                        {
                            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Wuxia/Environment/OutdoorPainted/MapleCanopyMuted"));
                            material.SetColor("_BaseColor",Color.white);
                        }
                        if(role.StartsWith("Rocks"))
                        {
                            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Wuxia/Environment/OutdoorPainted/RockPainted"));
                            material.SetColor("_BaseColor",Color.white);
                        }
                    }
                    materials[i]=material;
                }
                renderer.sharedMaterials=materials;
            }
        }

        public void Dress()
        {
            if (dressed) return;
            foreach (var role in new[] { "GateFrame", "DoorLeaf", "Lantern", "Flag", "Rocks", "RocksWide", "RocksTall" }) Model(role);
            if (!flatOutdoor || terrainMeshes.Length != 1 || groundColliders.Length != 1)
                throw new InvalidOperationException("Re-bake the continuous FlatOutdoor ground first.");
            dressed = true;
            var art = Group("Outdoor_VisibleArt", transform, Vector3.zero);
            DressTerrain(art);
            foreach (var gate in gates)
            {
                // Match the true empty aperture of the generated freestanding gateway.
                var frameSize = new Vector3((gate.width + .15f) / .54f, (gate.height + .12f) / .62f, .65f);
                Fit("GateFrame", gate.root, Vector3.up * frameSize.y * .5f, frameSize, Quaternion.identity);
                gate.left = Group("Rodin_DoorLeft_Hinge", gate.root, Vector3.left * gate.width * .5f);
                gate.right = Group("Rodin_DoorRight_Hinge", gate.root, Vector3.right * gate.width * .5f);
                Fit("DoorLeaf", gate.left, new Vector3(gate.width * .25f, gate.height * .5f, 0), new Vector3(gate.width * .5f, gate.height, .16f), Quaternion.identity);
                var rightDoor = Fit("DoorLeaf", gate.right, new Vector3(-gate.width * .25f, gate.height * .5f, 0), new Vector3(gate.width * .5f, gate.height, .16f), Quaternion.identity);
                rightDoor.localScale = new Vector3(-1,1,1);
            }
            DressLandmarks(art); Backdrop(art); Lighting(art);
        }

        Material Painted(string name)
        {
            var material=Resources.Load<Material>("Wuxia/Environment/OutdoorPainted/"+name+"Painted");
            if(!material)throw new InvalidOperationException("Prepare Outdoor Painted Materials: "+name);
            return material;
        }
        void DressTerrain(Transform art)
        {
            var material=Resources.Load<Material>("Wuxia/Environment/OpenGround/Soil");
            if(!material) throw new InvalidOperationException("Prepare Open Ground Material before loading the flat outdoor level.");
            foreach(var terrain in terrainMeshes)
            {
                terrain.root.gameObject.AddComponent<MeshFilter>().sharedMesh=terrain.mesh;
                terrain.root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
            // The baked mesh extends past the sky backdrop. There are no raised side faces,
            // platform skirts, water surfaces, stair risers or gaps beneath this flat ground.
        }

        void Backdrop(Transform art)
        {
            const int count=128;const float radius=180;
            var points=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<=count;i++)
            {
                float u=(float)i/count,angle=u*Mathf.PI*2;
                var radial=new Vector3(31+Mathf.Sin(angle)*radius,0,23+Mathf.Cos(angle)*radius);
                points.Add(radial+Vector3.up*(-55));points.Add(radial+Vector3.up*135);
                float panoramaU=.001f+.998f*(.5f+.5f*Mathf.Sin(angle));
                uv.Add(new Vector2(panoramaU,0));uv.Add(new Vector2(panoramaU,1));
                if(i<count){int n=i*2;triangles.AddRange(new[]{n,n+1,n+3,n,n+3,n+2});}
            }
            var mesh=new Mesh{name="OutdoorPaintedMountainSkyArc"};mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();owned.Add(mesh);
            var node=Group("画意天空与远山_无建筑",art,Vector3.zero);node.gameObject.layer=2;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=Painted("Sky");
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        void DressLandmarks(Transform art)
        {
            // The original Rodin trunk plus independently generated solid Rodin crown; no procedural leaves.
            if(Resources.Load<GameObject>("Wuxia/Rodin/MapleCanopy/MapleCanopy"))
                foreach(var p in new[]{new Vector3(-10.2f,-.35f,-7),new Vector3(10.7f,-.25f,7),new Vector3(31,-.15f,58.5f),new Vector3(80,-3.35f,56)})
                {
                    var tree=Group("完整枫树_Rodin树干与Rodin叶冠",art,new Vector3(p.x,0,p.z));
                    tree.localRotation=Quaternion.Euler(0,p.x*7,0);
                    Place("Maple",tree,Vector3.zero,.7f);
                    Fit("MapleCanopy",tree,new Vector3(0,3.65f,0),new Vector3(6.3f,1.8f,5.8f),Quaternion.identity);
                }
            foreach (var p in new[] { new Vector3(-6.8f,0,8.6f), new Vector3(6.8f,0,8.6f), new Vector3(27.5f,.36f,54.2f), new Vector3(34.8f,.36f,46.6f), new Vector3(50,-3.24f,45), new Vector3(74.8f,-3.24f,61.8f) })
                Place("Flag", art, p, .9f, p.x > 30 ? 25 : 0);
            foreach(var entry in new[]{
                (new Vector3(-10.5f,-2.3f,-7),2.0f,25f),(new Vector3(10.6f,-2.1f,7),1.8f,145f),
                (new Vector3(-7.5f,-1.5f,43),1.5f,65f),(new Vector3(31,-2.4f,58.5f),2.1f,190f),
                (new Vector3(80,-5.8f,56),2.3f,40f),(new Vector3(69,-5.5f,67),1.7f,210f)})
                Place("RocksWide",art,entry.Item1,entry.Item2,entry.Item3);
            foreach(var entry in new[]{(new Vector3(-19,-5.5f,5),2.8f,100f),(new Vector3(46,-5.5f,72),3.8f,30f),(new Vector3(84,-5.5f,35),3.0f,230f)})
                Place("RocksTall",art,entry.Item1,entry.Item2,entry.Item3);
            // Broken, separated rock groups give medium-distance overlap without enclosing the route.
            foreach(var entry in new[]{
                (new Vector3(-11,-5.6f,27),2.8f,15f),(new Vector3(-16,-5.7f,31),2.2f,130f),
                (new Vector3(15,-5.7f,38),2.2f,240f),(new Vector3(20,-5.8f,35),2.8f,95f),
                (new Vector3(40,-5.6f,46),1.5f,25f),(new Vector3(44,-5.7f,43),1.8f,165f),
                (new Vector3(75,-5.8f,76),2.8f,80f),(new Vector3(67,-5.7f,78),2.0f,210f),
                (new Vector3(87,-5.8f,60),2.6f,45f)})
                Place("Rocks",art,entry.Item1,entry.Item2,entry.Item3);
            foreach(var entry in new[]{(new Vector3(-18,-5.8f,38),2.0f,190f),(new Vector3(21,-5.8f,30),1.6f,65f),(new Vector3(71,-5.8f,83),2.0f,115f)})
                Place("RocksTall",art,entry.Item1,entry.Item2,entry.Item3);
            var lamps = new List<Vector3>();
            foreach (float z in new[] { -13f, -4, 7f }) { lamps.Add(new Vector3(-7.3f,0,z)); lamps.Add(new Vector3(7.3f,0,z)); }
            foreach (float z in new[] { 15f, 23.2f, 30f, 37.5f, 43.7f }) lamps.Add(new Vector3(z < 21 ? 3.3f : -1.45f,.36f,z));
            lamps.AddRange(new[] { new Vector3(28,.36f,54), new Vector3(34.7f,.36f,46.8f), new Vector3(35.7f,.36f,54.7f),
                new Vector3(47.7f,-3.24f,54.8f), new Vector3(51,-3.24f,45), new Vector3(51,-3.24f,61.5f),
                new Vector3(61,-3.24f,45), new Vector3(61,-3.24f,61.5f), new Vector3(73.5f,-3.24f,45), new Vector3(73.5f,-3.24f,61.5f) });
            foreach (var p in lamps)
            {
                Place("Lantern", art, p, .85f);
                var light = Group("宫灯暖光", art, new Vector3(p.x,1.2f,p.z)).gameObject.AddComponent<Light>();
                light.type = LightType.Point; light.color = Palette.Hex("FFBB68"); light.range = 6; light.intensity = 1.8f;
            }
        }
        void Lighting(Transform art)
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .009f; RenderSettings.fogColor = Palette.Hex("637D94");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("8497AA"); RenderSettings.ambientEquatorColor = Palette.Hex("586873"); RenderSettings.ambientGroundColor = Palette.Hex("303A42");
            var sun = Group("冷天光", art, Vector3.zero).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Palette.Hex("DEE9F6"); sun.intensity = 1.05f;
            sun.transform.rotation = Quaternion.Euler(33,-27,0); sun.shadows = LightShadows.Soft; RenderSettings.sun = sun;
            var sky = new Material(Resources.Load<Shader>("Wuxia/Environment/DuskSky")); owned.Add(sky);
            sky.SetColor("_Horizon",RenderSettings.fogColor); sky.SetColor("_Zenith",Palette.Hex("385570")); RenderSettings.skybox = sky;
            foreach (var p in new[] { new Vector3(0,3,30), new Vector3(61,2,53.4f), new Vector3(70,2,53.4f) })
            {
                var fill = Group("冷雾补光", art, p).gameObject.AddComponent<Light>();
                fill.type = LightType.Point; fill.color = Palette.Hex("A7BDCE"); fill.range = 17; fill.intensity = 2;
            }
            // Dry ground has no water reflection capture or quality-setting override.
        }
        void OnDestroy()
        {
            if (Active == this) Active = null;
            foreach (var asset in owned) if (asset) { if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset); }
        }
    }
}
