using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    // Elliptical rings describe cloth, stone and carved wood in metres (height, X radius, Z radius).
    internal sealed class DuelArt : MonoBehaviour
    {
        readonly List<Object> owned = new();
        readonly Dictionary<string, GameObject> rodinPrefabs = new();
        readonly Dictionary<Material, Material> weatheredMaterials = new();
        ReflectionProbe waterReflection;
        internal Material ink, stone, slate, wood, red, leaves, white, skin, gold, steel, water, lamp;
        internal static Vector3 V(float x, float y, float z) => new(x,y,z);
        internal static Transform Node(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }
        Material Mat(string name,string hex,float glow=0)
        {
            var m=PrimitiveFactory.Material(name,Palette.Hex(hex),glow);
            owned.Add(m);
            return m;
        }
        internal void Prepare()
        {
            ink=Mat("烟墨","25282D"); stone=Mat("青石","626A6D"); slate=Mat("湿石","4B565D");
            wood=Mat("老木","463934"); red=Mat("朱砂","982F31"); leaves=Mat("枫红","822B2B");
            white=Mat("月白","D9D5CB"); skin=Mat("肤色","C3967D"); gold=Mat("古铜","A78550");
            steel=Mat("剑锋","ABB9BE"); steel.SetFloat("_Metallic",.65f);
            water = new Material(Resources.Load<Material>("Wuxia/Environment/PoolWater")) { name = "池水 · Uber Stylized Water" };
            owned.Add(water);
            mist=Mat("浮光","A4B1B1",.12f);
            StoneSurface();
            lamp=Mat("灯纸","FFBB68",1.8f);
            foreach (string role in new[] { "Maple", "MapleFull", "Lantern", "Flag", "Rocks", "RocksWide", "RocksTall", "Steps" })
            {
                var prefab = Resources.Load<GameObject>($"Wuxia/Rodin/{role}/{role}");
                if (prefab != null) rodinPrefabs.Add(role, prefab);
            }
        }
        internal static Transform Box(string name,Transform parent,Vector3 at,Vector3 scale,Material mat,bool solid=false)
            => PrimitiveFactory.Create(name,PrimitiveType.Cube,parent,at,scale,mat,solid).transform;
        internal Transform Form(string name,Transform parent,Vector3 at,Material mat,int sides,params Vector3[] rings)
        {
            var t=Node(name,parent,at);
            var vertices=new List<Vector3>(); var triangles=new List<int>();
            foreach(var r in rings)
                for(int j=0;j<sides;j++)
                {
                    float a=j*2*Mathf.PI/sides;
                    vertices.Add(V(r.y*Mathf.Sin(a),r.x,r.z*Mathf.Cos(a)));
                }
            for(int i=0;i<rings.Length-1;i++)
                for(int j=0;j<sides;j++)
                {
                    int a=i*sides+j,b=i*sides+(j+1)%sides;
                    triangles.AddRange(new[]{a,b,a+sides,b,b+sides,a+sides});
                }
            int top=(rings.Length-1)*sides;
            for(int j=1;j<sides-1;j++) triangles.AddRange(new[]{0,j+1,j,top,top+j,top+j+1});
            var mesh=new Mesh {name=name};
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals();
            owned.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return t;
        }
        internal Material mist;
        static float SurfaceNoise(float u, float v)
        {
            return Mathf.PerlinNoise(u * 3.7f + 11.3f, v * 3.7f + 8.1f) * .55f
                + Mathf.PerlinNoise(u * 13.1f + 5.7f, v * 13.1f + 16.2f) * .3f
                + Mathf.PerlinNoise(u * 39.3f + 4.2f, v * 39.3f + 3.8f) * .15f;
        }

        void StoneSurface()
        {
            const int size = 256;
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var normals = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var roughness = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var colors = new Color[size * size];
            var bumps = new Color[size * size];
            var finish = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float grain = SurfaceNoise(u * 2.2f, v * 2.2f);
                float pits = Mathf.Pow(Mathf.PerlinNoise(u * 104, v * 104), 5);
                float shade = .68f + grain * .3f - pits * .16f;
                colors[y * size + x] = new Color(shade, shade, shade, 1);
                float nx = .5f + (grain - SurfaceNoise((u + .004f) * 2.2f, v * 2.2f)) * .75f;
                float ny = .5f + (grain - SurfaceNoise(u * 2.2f, (v + .004f) * 2.2f)) * .75f;
                bumps[y * size + x] = new Color(nx, ny, 1, nx);
                finish[y * size + x] = new Color(.04f, 0, 0, .38f + grain * .28f);
            }
            albedo.SetPixels(colors); albedo.Apply(true, true);
            normals.SetPixels(bumps); normals.Apply(true, true);
            roughness.SetPixels(finish); roughness.Apply(true, true);
            owned.Add(albedo); owned.Add(normals); owned.Add(roughness);
            foreach (var material in new[] { stone, slate })
            {
                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_BumpMap", normals); material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_MetallicGlossMap", roughness); material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Smoothness", 1);
            }
        }

        void StoneCourt(Transform court)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(418);
            for (int row = 0; row < 20; row++) for (int column = -1; column < 10; column++)
            {
                float left = Mathf.Max(-7, column * 1.4f - 7 + (row % 2) * .7f);
                float right = Mathf.Min(7, (column + 1) * 1.4f - 7 + (row % 2) * .7f);
                if (right - left < .1f) continue;
                float back = row * .9f - 9, front = back + .9f;
                const float seam = .009f, bevel = .018f;
                int start = vertices.Count;
                vertices.AddRange(new[] {
                    V(left + seam + bevel, -.006f, back + seam + bevel), V(left + seam + bevel, -.006f, front - seam - bevel),
                    V(right - seam - bevel, -.006f, front - seam - bevel), V(right - seam - bevel, -.006f, back + seam + bevel),
                    V(left + seam, -.045f, back + seam), V(left + seam, -.045f, front - seam),
                    V(right - seam, -.045f, front - seam), V(right - seam, -.045f, back + seam) });
                var offset = new Vector2((float)random.NextDouble() * 7, (float)random.NextDouble() * 7);
                for (int vertex = start; vertex < vertices.Count; vertex++)
                    uv.Add(new Vector2(vertices[vertex].x, vertices[vertex].z) * .8f + offset);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                for (int edge = 0; edge < 4; edge++)
                {
                    int next = (edge + 1) % 4;
                    triangles.AddRange(new[] { start + edge, start + 4 + edge, start + 4 + next,
                        start + edge, start + 4 + next, start + next });
                }
            }
            var mesh = new Mesh { name = "错缝湿青石" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); owned.Add(mesh);
            var surface = Node("青石决斗庭", court, Vector3.zero);
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface.gameObject.AddComponent<MeshRenderer>().sharedMaterial = stone;
        }

        static readonly Vector3[] WaterOutline = CreateWaterOutline();

        static Vector3[] CreateWaterOutline()
        {
            const int segments = 64;
            var points = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                float irregular = .92f + Mathf.PerlinNoise(i * .19f, 3.5f) * .08f;
                points[i] = V(Mathf.Cos(angle) * 6.85f * irregular, .003f,
                    -3.5f + Mathf.Sin(angle) * 4.5f * irregular);
            }
            return points;
        }

        internal static bool IsWaterAt(Vector3 point)
        {
            if (WuxiaLegacyLevel.Active) return WuxiaLegacyLevel.Active.IsWaterAt(point);
            return IsOriginalCourtWaterAt(point);
        }

        internal static bool IsOriginalCourtWaterAt(Vector3 point)
        {
            bool inside = false;
            for (int i = 0, previous = WaterOutline.Length - 1; i < WaterOutline.Length; previous = i++)
            {
                Vector3 a = WaterOutline[previous], b = WaterOutline[i];
                var edge = new Vector2(b.x - a.x, b.z - a.z);
                var relative = new Vector2(point.x - a.x, point.z - a.z);
                float fraction = Mathf.Clamp01(Vector2.Dot(relative, edge) / edge.sqrMagnitude);
                if ((relative - edge * fraction).sqrMagnitude < .00000001f) return true;
                if ((a.z > point.z) != (b.z > point.z) &&
                    point.x < (b.x - a.x) * (point.z - a.z) / (b.z - a.z) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        void WaterSurface(Transform court)
        {
            // Original MIT upstream shader, textures and Clear preset are in Assets/ThirdParty/UberStylizedWater.
            // The two project materials only adjust that preset's published properties.
            water.renderQueue = 3000;
            var pool = new Mesh { name = "庭外池水平面" };
            pool.vertices = new[] { V(-50, -.485f, -50), V(-50, -.485f, 50), V(50, -.485f, 50), V(50, -.485f, -50) };
            pool.uv = new[] { new Vector2(-50, -50), new Vector2(-50, 50), new Vector2(50, 50), new Vector2(50, -50) };
            pool.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            pool.RecalculateNormals(); pool.RecalculateTangents(); pool.RecalculateBounds(); owned.Add(pool);
            CreateWaterRenderer("庭外池水", court, pool, water);
            var shallow = new Material(Resources.Load<Material>("Wuxia/Environment/ShallowWater")) { name = "浅水 · Uber Stylized Water" };
            owned.Add(shallow);
            shallow.renderQueue = 3000;
            var vertices = new List<Vector3> { V(0, .003f, -3.5f) };
            var uv = new List<Vector2> { new Vector2(vertices[0].x, vertices[0].z) };
            var triangles = new List<int>();
            // Preserve the existing water outline, mesh height and triangulation. Upstream ShoreFade uses camera depth.
            foreach (float radius in new[] { .78f, .9f, 1f })
            {
                int start = vertices.Count;
                for (int i = 0; i < WaterOutline.Length; i++)
                {
                    Vector3 point = Vector3.Lerp(vertices[0], WaterOutline[i], radius);
                    vertices.Add(point); uv.Add(new Vector2(point.x, point.z));
                    int next = (i + 1) % WaterOutline.Length;
                    if (start == 1) triangles.AddRange(new[] { 0, start + next, start + i });
                    else
                    {
                        int inner = start - WaterOutline.Length;
                        triangles.AddRange(new[] { inner + i, inner + next, start + next,
                            inner + i, start + next, start + i });
                    }
                }
            }
            var mesh = new Mesh { name = "浅水平面" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); owned.Add(mesh);
            CreateWaterRenderer("浅水庭", court, mesh, shallow);
            mist=Mat("浮光","A4B1B1",.12f);
        }

        static void CreateWaterRenderer(string name, Transform court, Mesh mesh, Material material)
        {
            var surface = Node(name, court, Vector3.zero);
            surface.gameObject.layer = 4; // Built-in Water layer, excluded only from this court's reflection capture.
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        internal void Court()
        {
            var court=Node("临水台",transform,Vector3.zero);
            Box("台基",court,V(0,-.37f,0),V(14,.66f,18),slate,true);
            StoneCourt(court);
            WaterSurface(court);
            var rng = new System.Random(415);
            for (int side = -1; side <= 1; side += 2)
            {
                if (PlaceRodin("Steps", court, V(0, -.7f, side * 9.4f), side < 0 ? 180 : 0))
                {
                    PlaceRodin("Steps", court, V(-2.22f, -.7f, side * 9.4f), side < 0 ? 180 : 0);
                    PlaceRodin("Steps", court, V(2.22f, -.7f, side * 9.4f), side < 0 ? 180 : 0);
                }
                else
                    for (int step = 0; step < 3; step++)
                        Box("石阶", court, V(0, -.14f - step * .14f, side * (9.3f + step * .55f)), V(6, .28f, .56f), stone);

                // Side banks frame the duel while the full 14 by 18 metre court stays clear.
                Lantern(court, V(side * 7.15f, -.45f, -4.8f));
                Lantern(court, V(side * 7.05f, -.45f, 5.8f));
                Lantern(court, V(side * 4.9f, -.45f, 10.4f));
                Tree(court, V(side * 10.8f, -.65f, side < 0 ? 1.1f : 9.6f), side, rng);
                Flag(court, V(side * 7.8f, -.45f, 8.3f), side * -12);
                for (int bank = 0; bank < 5; bank++)
                {
                    float z = bank * 5.5f - 9;
                    float x = side * (9.3f + (bank % 2) * 2.1f);
                    Rock(court, V(x, -.6f, z), bank * 73 + side * 26, .56f + bank % 3 * .13f, bank % 3);
                }
            }
            // Overlapping near banks lead into two hazier shoulders around the open duel view.
            for (int side = -1; side <= 1; side += 2)
            {
                Rock(court, V(side * 6.8f, -.62f, 18.3f), side * 32, 1.32f, 1);
                Rock(court, V(side * 10.6f, -.8f, 22.8f), side * 73, 1.55f, 0);
                Rock(court, V(side * 14.8f, -.9f, 25.7f), side * 18, 1.85f, 2);
                Rock(court, V(side * 19.8f, -.9f, 29.6f), side * 64, 2.25f, 0);
                Rock(court, V(side * 22.4f, -1.2f, 36.5f), side * 118, 2.8f, 2);
                Rock(court, V(side * 12.7f, -.8f, 35.2f), side * 151, 2.4f, 0);
            }
            Rock(court, V(-2.6f, -.8f, 28.5f), 75, 2.0f, 1);
            Rock(court, V(3.4f, -.9f, 32.7f), -23, 2.25f, 1);
            RenderSettings.fog=true; RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.028f; RenderSettings.fogColor=Palette.Hex("707D87");
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Palette.Hex("8497AA");
            RenderSettings.ambientEquatorColor=Palette.Hex("586873");
            RenderSettings.ambientGroundColor=Palette.Hex("303A42");
            var sun=Node("冷天光",court,Vector3.zero).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional; sun.color=Palette.Hex("DEE9F6"); sun.intensity=.95f;
            sun.transform.rotation=Quaternion.Euler(33,-27,0); sun.shadows=LightShadows.Soft;
            var skyShader = Resources.Load<Shader>("Wuxia/Environment/DuskSky");
            if (skyShader)
            {
                var sky = new Material(skyShader); owned.Add(sky);
                sky.SetColor("_Horizon", RenderSettings.fogColor);
                sky.SetColor("_Zenith", Palette.Hex("243C56"));
                RenderSettings.skybox = sky;
            }
            var grading = Node("水庭色调", court, Vector3.zero).gameObject.AddComponent<UnityEngine.Rendering.Volume>();
            grading.isGlobal = true; grading.priority = 10;
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            owned.Add(profile); grading.sharedProfile = profile;
            var adjustment = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
            adjustment.contrast.Override(8);
            adjustment.saturation.Override(-4);
            owned.Add(adjustment);
            waterReflection = Node("水庭环境反光", court, V(0, 1.5f, 1)).gameObject.AddComponent<ReflectionProbe>();
            waterReflection.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            waterReflection.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            waterReflection.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            waterReflection.size = V(40, 14, 44); waterReflection.resolution = 128;
            waterReflection.boxProjection = true; waterReflection.intensity = .6f;
            waterReflection.cullingMask &= ~(1 << 4);
            waterReflection.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
            waterReflection.farClipPlane = 70;
            if (Application.isPlaying) StartCoroutine(CaptureCourtReflection());
        }
        System.Collections.IEnumerator CaptureCourtReflection()
        {
            yield return null;
            if (waterReflection) waterReflection.RenderProbe();
        }

        void Weathered(GameObject instance)
        {
            var shader = Resources.Load<Shader>("Wuxia/Environment/WeatheredSurface");
            if (!shader) return;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                {
                    var original = materials[index];
                    if (!original) continue;
                    if (!weatheredMaterials.TryGetValue(original, out var material))
                    {
                        material = new Material(original) { name = original.name + " · 冷湿石木", shader = shader };
                        material.SetColor("_BaseColor", new Color(.8f, .84f, .88f));
                        material.SetFloat("_MossSaturation", .12f);
                        material.SetColor("_MistColor", Palette.Hex("707D87"));
                        material.SetFloat("_MistDensity", .028f);
                        material.SetFloat("_Smoothness", .4f);
                        material.SetFloat("_BumpScale", .7f);
                        weatheredMaterials.Add(original, material); owned.Add(material);
                    }
                    materials[index] = material;
                }
                renderer.sharedMaterials = materials;
            }
        }

        Transform PlaceRodin(string role, Transform parent, Vector3 position, float yaw = 0, float scale = 1)
        {
            if (!rodinPrefabs.TryGetValue(role, out var prefab)) return null;
            var instance = Instantiate(prefab, parent, false);
            instance.name = "Rodin_" + role;
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            instance.transform.localScale *= scale;
            if (role.StartsWith("Rocks") || role == "Steps" || role == "Maple") Weathered(instance);
            AddCourtObstacle(instance, role);
            return instance.transform;
        }

        static void AddCourtObstacle(GameObject instance, string role)
        {
            // All solid decoration stays beyond the fighter radius at the court perimeter.
            const float clearX = 7.02f, clearZ = 9.02f;
            Vector3 position = instance.transform.position;
            if (role.StartsWith("Rocks") && Mathf.Abs(position.x) > 7 && Mathf.Abs(position.z) < 20)
            {
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    Bounds meshBounds = renderer.localBounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 vertex = meshBounds.center + Vector3.Scale(meshBounds.extents,
                            V((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                        bounds.Encapsulate(instance.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertex)));
                    }
                }
                var worldBounds = new Bounds(position, Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 vertex = bounds.center + Vector3.Scale(bounds.extents,
                        V((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    worldBounds.Encapsulate(instance.transform.TransformPoint(vertex));
                }
                // Keep the complete local-bounds collider when its rotated extent clears the court.
                if (worldBounds.min.x >= clearX || worldBounds.max.x <= -clearX ||
                    worldBounds.min.z >= clearZ || worldBounds.max.z <= -clearZ)
                {
                    var obstacle = instance.AddComponent<BoxCollider>();
                    obstacle.center = bounds.center; obstacle.size = bounds.size;
                }
                return;
            }
            if (role == "Maple")
            {
                var trunk = instance.AddComponent<CapsuleCollider>();
                trunk.direction = 1; trunk.center = V(0, 2.25f, 0);
                trunk.height = 4.5f; trunk.radius = .65f;
            }
            else if (role == "Lantern")
            {
                var pillar = instance.AddComponent<BoxCollider>();
                pillar.center = V(0, .96f, 0); pillar.size = V(.18f, 1.92f, .18f);
            }
        }

        void Flag(Transform parent, Vector3 position, float yaw)
        {
            if (PlaceRodin("Flag", parent, position, yaw)) return;
            var flag = Node("战旗", parent, position);
            flag.localRotation = Quaternion.Euler(0, yaw, 0);
            Box("旗杆", flag, V(0, 2, 0), V(.09f, 4, .09f), wood);
            Box("横梁", flag, V(.3f, 3.86f, 0), V(1.1f, .07f, .07f), gold);
            Box("旗面", flag, V(.38f, 3.02f, 0), V(.72f, 1.55f, .035f), red);
        }

        void Rock(Transform parent, Vector3 position, float yaw, float scale, int variant = 0)
        {
            string role = variant == 1 ? "RocksWide" : variant == 2 ? "RocksTall" : "Rocks";
            if (PlaceRodin(role, parent, position, yaw, scale)) return;
            if (role != "Rocks" && PlaceRodin("Rocks", parent, position, yaw, scale)) return;
            var rock = Form("山石", parent, position, slate, 7,
                V(0, 1.8f, 1.5f), V(.7f, 1.9f, 1.4f), V(2.1f, .6f, .7f), V(2.35f, .23f, .37f));
            rock.localScale *= scale;
            rock.Rotate(0, yaw, 0);
        }

        void Lantern(Transform parent,Vector3 at)
        {
            var t=Node("宫灯",parent,at);
            if (PlaceRodin("Lantern", t, Vector3.zero))
            {
                WarmLight(t, 1.32f);
                return;
            }
            Form("石座",t,Vector3.zero,slate,8,V(0,.52f,.52f),V(.25f,.46f,.46f),V(.32f,.22f,.22f),V(1,.19f,.19f),V(1.08f,.4f,.4f));
            Form("灯芯",t,V(0,1.09f,0),lamp,8,V(0,.28f,.28f),V(.63f,.3f,.3f));
            for(int j=0;j<4;j++) Box("窗棂",t,V(j%2==0?-.22f:.22f,1.4f,j<2?-.22f:.22f),V(.04f,.66f,.04f),wood);
            Form("灯檐",t,V(0,1.73f,0),ink,8,V(0,.48f,.48f),V(.09f,.37f,.37f),V(.28f,.13f,.13f),V(.36f,.04f,.04f));
            WarmLight(t, 1.43f);
        }
        void WarmLight(Transform parent, float height)
        {
            var light = Node("宫灯暖光", parent, V(0, height, 0)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Palette.Hex("FFB45E");
            light.range = 5.8f;
            light.intensity = 4.5f;
        }
        void Tree(Transform parent,Vector3 at,int side,System.Random rng)
        {
            if (!PlaceRodin("MapleFull", parent, at, side < 0 ? 22 : 161, side < 0 ? .72f : .55f))
                throw new System.InvalidOperationException("Missing complete Rodin MapleFull asset.");
        }
        void OnDestroy()
        {
            foreach (var asset in owned)
            {
                if (!asset) continue;
                if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
            }
        }
    }
}
