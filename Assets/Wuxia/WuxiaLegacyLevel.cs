using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    /// <summary>Original Clockyard physics, independently dressed with Rodin assets. No legacy controller or DSP.</summary>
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
        Vector3[] waterOutline;
        const float WaterCentreY = -3.237f, WaterEdgeY = -3.241f, WaterInnerScale = .86f;
        ReflectionProbe waterProbe;
        RenderTexture capturedWaterReflection;
        bool reflectionQualityOverride, previousRealtimeReflections, reflectionCapturePending;
        public bool WaterReflectionCaptured { get; private set; }
        public int WaterReflectionRenderId { get; private set; } = -1;
        public string WaterReflectionFailure { get; private set; }
        bool dressed;

        public Vector3 Spawn => P(0, 0, -10.6f);
        public Vector3 FirstCheckpoint => P(0, .36f, 14.6f);
        public Vector3 UpperCheckpoint => P(35.7f, .36f, 53.4f);
        public Vector3[] GuardPositions => new[] { P(30.6f, .36f, 51.6f), P(33, .36f, 48.6f) };
        public Vector3 BossSpawn => P(55.2f, -3.24f, 53.4f);
        public Vector3 Exit => P(58.8f, -3.24f, 63.376f);
        public Bounds WorldBounds => new(P(34.1f, -1.44f, 22.7f), new Vector3(85, 18, 81.4f));
        public Bounds GuardBounds => new(P(31.2f, .36f, 50.4f), new Vector3(9.1f, 4, 9.1f));
        // Original FightBounds safety inset; physical boss hall remains 28m x 20m.
        public Bounds BossBounds => new(P(60.6f, -3.24f, 53.4f), new Vector3(19.4f, 4, 13.4f));
        Vector3 P(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));

        public static WuxiaLegacyLevel Create(Transform parent) => Create(parent, true);
        public static WuxiaLegacyLevel Create(Transform parent, bool dress)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (!prefab) throw new InvalidOperationException("Run AFTERBEAT/Bake Wuxia Legacy Level before entering the complete level.");
            var instance = Instantiate(prefab, parent, false);
            var level = instance.GetComponent<WuxiaLegacyLevel>();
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

        void EnsureWaterOutline()
        {
            if (waterOutline != null) return;
            waterOutline = new Vector3[64];
            for (int i = 0; i < waterOutline.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / waterOutline.Length;
                float radius = .94f + Mathf.PerlinNoise(i * .19f, 3.5f) * .06f;
                waterOutline[i] = new Vector3(60.6f + Mathf.Cos(angle) * 8.6f * radius,
                    WaterEdgeY, 53.4f + Mathf.Sin(angle) * 6.2f * radius);
            }
        }
        public bool IsWaterAt(Vector3 point)
        {
            EnsureWaterOutline(); point = transform.InverseTransformPoint(point);
            if (Mathf.Abs(point.y + 3.24f) > .65f) return false;
            bool inside = false;
            for (int i = 0, previous = waterOutline.Length - 1; i < waterOutline.Length; previous = i++)
            {
                Vector3 a = waterOutline[previous], b = waterOutline[i];
                Vector2 e = new(b.x - a.x, b.z - a.z), p = new(point.x - a.x, point.z - a.z);
                float along = Mathf.Clamp01(Vector2.Dot(e, p) / e.sqrMagnitude);
                if ((p - e * along).sqrMagnitude < .00000001f) return true;
                if ((a.z > point.z) != (b.z > point.z) && point.x < (b.x - a.x) * (point.z - a.z) / (b.z - a.z) + a.x)
                    inside = !inside;
            }
            return inside;
        }
        public float WaterSurfaceHeightAt(Vector3 position)
        {
            if (!IsWaterAt(position)) return TryGroundHeight(position, out float y) ? y : position.y;
            var local = transform.InverseTransformPoint(position);
            var p = new Vector2(local.x - 60.6f, local.z - 53.4f);
            // Barycentric radius in the same 64 fan sectors used by the rendered shoreline.
            // This keeps footstep/telegraph heights aligned with the narrow, sloping rim.
            for (int i = 0; i < waterOutline.Length; i++)
            {
                var a = new Vector2(waterOutline[i].x - 60.6f, waterOutline[i].z - 53.4f);
                var b = new Vector2(waterOutline[(i + 1) % waterOutline.Length].x - 60.6f,
                    waterOutline[(i + 1) % waterOutline.Length].z - 53.4f);
                float cross = a.x * b.y - a.y * b.x;
                float u = (p.x * b.y - p.y * b.x) / cross;
                float v = (a.x * p.y - a.y * p.x) / cross;
                if (u < -.00001f || v < -.00001f) continue;
                float rim = Mathf.InverseLerp(WaterInnerScale, 1, u + v);
                return P(local.x, Mathf.Lerp(WaterCentreY, WaterEdgeY, rim), local.z).y;
            }
            return P(local.x, WaterCentreY, local.z).y;
        }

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
            instance.name = "Rodin_" + role; instance.transform.localPosition = feet;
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
            if (terrainMeshes.Length != 49) throw new InvalidOperationException("Re-bake the 49 original outdoor terrain meshes first.");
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
            DressLandmarks(art); Backdrop(art); Lighting(art); Water(art); OuterWater(art);
        }

        Material Painted(string name)
        {
            var material=Resources.Load<Material>("Wuxia/Environment/OutdoorPainted/"+name+"Painted");
            if(!material)throw new InvalidOperationException("Prepare Outdoor Painted Materials: "+name);
            return material;
        }
        void DressTerrain(Transform art)
        {
            var material=Painted("Stone");
            var edges=new Dictionary<string,(Vector3 a,Vector3 b,int count)>();
            // Weld by ground-plane position. Consecutive stair treads share a boundary in XZ
            // despite differing Y; that riser is already in the original mesh and must not become a curtain.
            string Key(Vector3 p)=>Mathf.RoundToInt(p.x*1000)+","+Mathf.RoundToInt(p.z*1000);
            void Edge(Vector3 a,Vector3 b)
            {
                string ka=Key(a),kb=Key(b),key=string.CompareOrdinal(ka,kb)<0?ka+"/"+kb:kb+"/"+ka;
                if(edges.TryGetValue(key,out var edge))edges[key]=(edge.a,edge.b,edge.count+1);else edges[key]=(a,b,1);
            }
            foreach(var terrain in terrainMeshes)
            {
                terrain.root.gameObject.AddComponent<MeshFilter>().sharedMesh=terrain.mesh;
                terrain.root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
                var vertices=terrain.mesh.vertices;var indices=terrain.mesh.triangles;
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=transform.InverseTransformPoint(terrain.root.TransformPoint(vertices[indices[i]]));
                    Vector3 b=transform.InverseTransformPoint(terrain.root.TransformPoint(vertices[indices[i+1]]));
                    Vector3 c=transform.InverseTransformPoint(terrain.root.TransformPoint(vertices[indices[i+2]]));
                    if(Vector3.Cross(b-a,c-a).normalized.y<.55f)continue;
                    Edge(a,b);Edge(b,c);Edge(c,a);
                }
            }
            // Split T-junctions at existing world-space vertices before counting shared boundaries.
            // The 4m hall tiles and 1.2m path tiles can otherwise leave a long edge against several short ones.
            var candidates=new List<(Vector3 a,Vector3 b,int count)>();
            var endpoints=new Dictionary<string,Vector3>();
            foreach(var edge in edges.Values)if(edge.count==1)
            {candidates.Add(edge);endpoints[Key(edge.a)]=edge.a;endpoints[Key(edge.b)]=edge.b;}
            edges.Clear();
            foreach(var edge in candidates)
            {
                var a=new Vector2(edge.a.x,edge.a.z);var delta=new Vector2(edge.b.x-edge.a.x,edge.b.z-edge.a.z);
                if(delta.sqrMagnitude<.000001f)continue;
                var cuts=new List<float>{0,1};
                foreach(var point in endpoints.Values)
                {
                    var offset=new Vector2(point.x,point.z)-a;float t=Vector2.Dot(offset,delta)/delta.sqrMagnitude;
                    if(t>.0001f&&t<.9999f&&(offset-delta*t).sqrMagnitude<.000001f)cuts.Add(t);
                }
                cuts.Sort();
                for(int i=1;i<cuts.Count;i++)if(cuts[i]-cuts[i-1]>.0001f)
                    Edge(Vector3.Lerp(edge.a,edge.b,cuts[i-1]),Vector3.Lerp(edge.a,edge.b,cuts[i]));
            }
            // Only real exterior outlines reach 35cm below the existing outdoor water plane.
            // Correct outward winding closes the sides; inward winding had exposed the far faces as thin curtains.
            const float baseY=-5.85f;
            var points=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            foreach(var edge in edges.Values)
            {
                if(edge.count!=1)continue;
                Vector3 a=edge.a,b=edge.b;int n=points.Count;
                points.AddRange(new[]{a,b,new Vector3(b.x,baseY,b.z),new Vector3(a.x,baseY,a.z)});
                float length=Vector3.Distance(a,b)/3;
                uv.AddRange(new[]{new Vector2(0,(a.y-baseY)/3),new Vector2(length,(b.y-baseY)/3),new Vector2(length,0),Vector2.zero});
                triangles.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            var mesh=new Mesh{name="OriginalTerrainBoundaryRockFaces"};mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);
            var skirts=Group("原地形边缘岩面_无新增碰撞",art,Vector3.zero);
            skirts.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            skirts.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Painted("Rock");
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
                    var tree=Group("完整枫树_Rodin树干与Rodin叶冠",art,p);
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
                var light = Group("宫灯暖光", art, p + Vector3.up * 1.2f).gameObject.AddComponent<Light>();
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
            var probe = Group("户外水域环境反光", art, new Vector3(60.6f,-1.7f,53.4f)).gameObject.AddComponent<ReflectionProbe>();
            waterProbe = probe;
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            // Capture from the court, but influence the entire 220m outdoor water plane.
            // An outdoor sky has no enclosing room; box projection would distort its horizon.
            probe.resolution = 128; probe.hdr = true; probe.size = new Vector3(240,32,240);
            probe.center = new Vector3(31-60.6f,0,23-53.4f); probe.boxProjection = false;
            probe.blendDistance = 2; probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.intensity = .65f; probe.cullingMask &= ~(1 << 4); probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.farClipPlane=360;
            if (Application.isPlaying) StartCoroutine(Capture(probe));
            else if (QualitySettings.realtimeReflectionProbes) probe.RenderProbe();
        }
        System.Collections.IEnumerator Capture(ReflectionProbe probe)
        {
            yield return null;
            if (!probe) yield break;
            capturedWaterReflection = new RenderTexture(128,128,16,RenderTextureFormat.DefaultHDR)
            {
                name = "Wuxia_OwnedOutdoorReflection", dimension = TextureDimension.Cube,
                useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            if (!capturedWaterReflection.Create())
            {
                WaterReflectionFailure = "Cubemap allocation failed";
                Debug.LogError("[Wuxia Water] " + WaterReflectionFailure); ReleaseWaterReflection(); yield break;
            }
            // Match ClockyardLowerHallAtmosphere's bounded, one-shot capture. The project
            // disables ongoing realtime probes, so own the result before restoring that setting.
            previousRealtimeReflections = QualitySettings.realtimeReflectionProbes;
            reflectionQualityOverride = true; reflectionCapturePending = true;
            try
            {
                QualitySettings.realtimeReflectionProbes = true;
                yield return null;
                if (!probe || !isActiveAndEnabled) yield break;
                WaterReflectionRenderId = probe.RenderProbe(capturedWaterReflection);
                Debug.Log($"[Wuxia Water] Reflection capture started: id={WaterReflectionRenderId}, previousRealtime={previousRealtimeReflections}, temporaryRealtime={QualitySettings.realtimeReflectionProbes}");
                double deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (probe && isActiveAndEnabled && WaterReflectionRenderId >= 0 &&
                    !probe.IsFinishedRendering(WaterReflectionRenderId) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                if (!probe || !isActiveAndEnabled || WaterReflectionRenderId < 0 ||
                    !probe.IsFinishedRendering(WaterReflectionRenderId) || !capturedWaterReflection || !capturedWaterReflection.IsCreated())
                {
                    WaterReflectionFailure = $"Capture failed or exceeded 5s: id={WaterReflectionRenderId}, probeAlive={(bool)probe}, active={isActiveAndEnabled}";
                    Debug.LogError("[Wuxia Water] " + WaterReflectionFailure); yield break;
                }
                probe.customBakedTexture = capturedWaterReflection;
                probe.mode = ReflectionProbeMode.Custom;
                WaterReflectionCaptured = true;
            }
            finally
            {
                reflectionCapturePending = false; RestoreReflectionQuality();
                if (!WaterReflectionCaptured) ReleaseWaterReflection();
            }
            // Verify the Custom texture on the following frame, with realtime capture disabled again.
            yield return null;
            if (!probe || !capturedWaterReflection) yield break;
            Debug.Log($"[Wuxia Water] Reflection capture complete: texture={capturedWaterReflection.width}px, mode={probe.mode}, textureRetained={probe.customBakedTexture == capturedWaterReflection}, realtimeRestored={QualitySettings.realtimeReflectionProbes}, bounds={probe.bounds}, boxProjection={probe.boxProjection}");
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.gameObject.layer != 4) continue;
                var probes = new List<ReflectionProbeBlendInfo>(); renderer.GetClosestReflectionProbes(probes);
                var material = renderer.sharedMaterial;
                Debug.Log($"[Wuxia Water] {renderer.name}: shader={material.shader.name}, supported={material.shader.isSupported}, queue={material.renderQueue}, probes={probes.Count}, normal={material.IsKeywordEnabled("_ENABLENORMAL")}, refraction={material.IsKeywordEnabled("_ENABLEREFRACTION")}, shoreFade={material.GetFloat("_ShoreFade")}, fresnel={material.GetFloat("_Reflection_Fresnel")}");
            }
        }
        void RestoreReflectionQuality()
        {
            if (!reflectionQualityOverride) return;
            QualitySettings.realtimeReflectionProbes = previousRealtimeReflections;
            reflectionQualityOverride = false;
        }
        void ReleaseWaterReflection()
        {
            if (waterProbe) { waterProbe.enabled = false; waterProbe.customBakedTexture = null; }
            if (!capturedWaterReflection) return;
            capturedWaterReflection.Release();
            if (Application.isPlaying) Destroy(capturedWaterReflection); else DestroyImmediate(capturedWaterReflection);
            capturedWaterReflection = null;
        }
        void OnDisable()
        {
            StopAllCoroutines(); RestoreReflectionQuality();
            if (reflectionCapturePending || !WaterReflectionCaptured)
            { reflectionCapturePending = false; ReleaseWaterReflection(); }
        }
        void Water(Transform art)
        {
            EnsureWaterOutline();
            var centre = new Vector3(60.6f,WaterCentreY,53.4f);
            var points = new List<Vector3> { centre };
            foreach (var edge in waterOutline)
            {
                var inner = Vector3.Lerp(centre, edge, WaterInnerScale); inner.y = WaterCentreY;
                points.Add(inner);
            }
            points.AddRange(waterOutline);
            var triangles = new List<int>();
            for (int i = 0; i < waterOutline.Length; i++)
            {
                int next = (i+1)%waterOutline.Length, a=i+1, b=next+1;
                int c=a+waterOutline.Length, d=b+waterOutline.Length;
                triangles.AddRange(new[] { 0,b,a, a,b,d, a,d,c });
            }
            var mesh = new Mesh { name = "终庭浅水64边界" }; mesh.SetVertices(points); mesh.SetTriangles(triangles,0);
            var uv = new List<Vector2>(); foreach (var p in points) uv.Add(new Vector2(p.x,p.z)); mesh.SetUVs(0,uv);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); owned.Add(mesh);
            var node = Group("MIT_终庭浅水",art,Vector3.zero); node.gameObject.layer=4;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>(); renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes; renderer.probeAnchor=waterProbe.transform;
            var material=new Material(Resources.Load<Material>("Wuxia/Environment/ShallowWater")); material.renderQueue=3000; owned.Add(material); renderer.sharedMaterial=material;
        }
        void OuterWater(Transform art)
        {
            var node=Group("MIT_远处水面_不可行走",art,new Vector3(31,-5.5f,23));node.gameObject.layer=4;
            var mesh=new Mesh{name="OutdoorDistantWaterPlane"};
            mesh.vertices=new[]{new Vector3(-110,0,-110),new Vector3(-110,0,110),new Vector3(110,0,110),new Vector3(110,0,-110)};
            mesh.uv=new[]{new Vector2(-110,-110),new Vector2(-110,110),new Vector2(110,110),new Vector2(110,-110)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();owned.Add(mesh);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=new Material(Resources.Load<Material>("Wuxia/Environment/PoolWater"));owned.Add(material);material.renderQueue=3000;
            material.SetFloat("_Normal_Strength",.08f);material.SetFloat("_Normal_DistanceStrength",.03f);
            var renderer=node.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;renderer.probeAnchor=waterProbe.transform;
        }
        void OnDestroy()
        {
            RestoreReflectionQuality(); ReleaseWaterReflection();
            if (Active == this) Active = null;
            foreach (var asset in owned) if (asset) { if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset); }
        }
    }
}
