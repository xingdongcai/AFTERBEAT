using System;
using System.Collections;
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
    /// <summary>Reads the original route/gates, then exports the requested continuous Y=0 outdoor ground.</summary>
    public static class WuxiaLegacyLevelBake
    {
        public const string Folder = "Assets/Wuxia/Resources/Wuxia/LegacyLevel";
        public const string PrefabPath = Folder + "/WuxiaLegacyCollision.prefab";
        const string LayoutPath = "Assets/MidnightMusicRoom/Config/BC1RearLevel.asset";
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        static readonly List<Mesh> savedMeshes = new();
        static readonly List<WuxiaLegacyLevel.Surface> surfaces = new();
        static readonly List<Collider> ground = new();
        static readonly List<string> copiedSources = new();
        static readonly List<Vector3> supports = new();
        static readonly List<WuxiaLegacyLevel.TerrainMesh> terrain = new();
        static Transform outputPhysics;
        static GameObject export;

        [MenuItem("AFTERBEAT/Prepare Legacy Rodin Modules")]
        public static void PrepareModules()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            var prepare = typeof(RodinAssetSetup).GetMethod("PrepareModel", PrivateStatic);
            if (prepare == null) throw new MissingMethodException("RodinAssetSetup.PrepareModel");
            foreach (var pair in new[] { ("GateFrame",4.6f), ("DoorLeaf",3.3f), ("MapleCanopy",1.8f) })
            {
                string folder = RodinAssetSetup.Root + "/" + pair.Item1;
                string fbx = folder + "/base_basic_pbr.fbx";
                if (!File.Exists(fbx)) { Debug.LogWarning("Rodin download not complete: " + pair.Item1); continue; }
                prepare.Invoke(null, new object[] { fbx, pair.Item1, pair.Item2, false });
            }
            AssetDatabase.SaveAssets();
            WuxiaOutdoorMaterials.Prepare();
            Debug.Log("Prepared outdoor Rodin gates/canopy and painted environment materials.");
        }

        [MenuItem("AFTERBEAT/Bake Wuxia Legacy Level")]
        [MenuItem("AFTERBEAT/Bake Wuxia Flat Outdoor Level")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake in Edit Mode.");
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(LayoutPath);
            if (!layout) throw new FileNotFoundException(LayoutPath);
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            savedMeshes.Clear(); surfaces.Clear(); ground.Clear(); copiedSources.Clear(); supports.Clear(); terrain.Clear();
            WuxiaOutdoorMaterials.Prepare();
            Scene previous = SceneManager.GetActiveScene();
            Scene scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scratch);
            try
            {
                // These are the exact factories used by FreeCombatPrototype. No controller instance is created.
                var courtyard = ClockyardEnvironment.BuildFree(out _);
                var route = ClockyardEnvironment.BuildLevel(layout.CreateDefinition(), 1.2f, true);
                route.transform.position = FreeRhythmCombatController.ClockyardOrigin;
                foreach (var behaviour in courtyard.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var behaviour in route.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                var ramp = typeof(FreeRhythmCombatController).GetMethod("BuildApproachRamp", PrivateStatic);
                if (ramp == null) throw new MissingMethodException("Original BuildApproachRamp is required, never approximate it.");
                ramp.Invoke(null, new object[] { route.transform });
                BuildOriginalStaticE(route);

                export = new GameObject("WuxiaLegacyCollision");
                outputPhysics = NewNode("LegacyPhysics", export.transform);
                var level = export.AddComponent<WuxiaLegacyLevel>();
                level.flatOutdoor = true;
                level.sourceLayoutGuid = AssetDatabase.AssetPathToGUID(LayoutPath);
                var gatesRoot = NewNode("Gates", export.transform);
                var props = route.transform.Find("02_ReplaceableProps");
                var sourceGateRoots = new[] { courtyard.transform.Find("02_ReplaceableProps/06_WarmExit"), props.Find("04_ThresholdDoors"), props.Find("06_SideDoors") };
                level.gates = new WuxiaLegacyLevel.Gate[3];
                var stopMethod = typeof(FreeRhythmCombatController).GetMethod("DoorStop", PrivateStatic);
                if (stopMethod == null) throw new MissingMethodException("Original DoorStop");
                stopMethod.Invoke(null, new object[] { sourceGateRoots[1], 3.62f });
                stopMethod.Invoke(null, new object[] { sourceGateRoots[2], 2.35f });
                var sourceBlockers = new[] { courtyard.transform.Find("01_StaticArchitecture/FreeNorthBoundary_Run"), sourceGateRoots[1].Find("ClosedDoorCollision"), sourceGateRoots[2].Find("ClosedDoorCollision") };
                for (int i=0;i<3;i++)
                {
                    var target = NewNode("Gate_"+i,gatesRoot);
                    target.SetPositionAndRotation(sourceGateRoots[i].position,sourceGateRoots[i].rotation);
                    var blockers = new List<Collider>();
                    foreach (var collider in sourceBlockers[i].GetComponentsInChildren<Collider>(true))
                        if (collider.enabled) blockers.Add(CopyCollider(collider,target));
                    // Shift the whole doorway and its blockers by the original floor height.
                    // XZ/rotation and door proportions remain the original route's values.
                    target.position = new Vector3(target.position.x,0,target.position.z);
                    level.gates[i] = new WuxiaLegacyLevel.Gate { root=target,blockers=blockers.ToArray(),width=i==1?3.18f:2.2f,height=i==1?4.24f:3.3f };
                }
                foreach (var root in new[] { courtyard, route })
                    foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                    {
                        if (!collider.enabled || collider.isTrigger) continue;
                        if (sourceBlockers.Any(t => collider.transform==t || collider.transform.IsChildOf(t))) continue;
                        // Outdoor adaptation: preserve only the original walkable supports. High walls,
                        // indoor pillars and roofs must neither render nor invisibly block the camera.
                        if (!IsOriginalGround(collider)) continue;
                        var copy = CopyCollider(collider,outputPhysics);
                        CollectSurface(collider, copy);
                        CopyTerrainMesh(collider,copy);
                    }
                AddOriginalExitLanding(route,level);
                int originalGroundCount = ground.Count;
                if (originalGroundCount!=49 || supports.Count!=9 || level.gates.Any(g=>g.blockers.Length==0))
                    throw new InvalidOperationException("Incomplete source route before flat conversion.");
                BuildContinuousFlatGround();
                level.surfaces = MergeFloorSurfaces(surfaces).ToArray();
                level.groundColliders = ground.ToArray(); level.bridgeSupports = supports.ToArray();
                level.terrainMeshes = terrain.ToArray();
                AddMarkers(level);
                if (ground.Count!=1 || terrain.Count!=1)
                    throw new InvalidOperationException("FlatOutdoor must export exactly one continuous ground mesh/collider.");
                foreach (var renderer in export.GetComponentsInChildren<Renderer>(true))
                    throw new InvalidOperationException("Physics prefab unexpectedly contains visible art: "+renderer.name);
                SaveMeshes();
                PrefabUtility.SaveAsPrefabAsset(export,PrefabPath);
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory("Docs/WuxiaBossDuel/LegacyLevel");
                File.WriteAllText("Docs/WuxiaBossDuel/LegacyLevel/PhysicsBake.json", JsonUtility.ToJson(new BakeReport {
                    sourceScene="Assets/Scenes/FreeCombatPrototype.unity",layout=LayoutPath,layoutGuid=level.sourceLayoutGuid,
                    buildMode=WuxiaLegacyLevel.BuildMode,originalGroundReferences=originalGroundCount,terrainMeshes=terrain.Count,
                    physicsColliders=export.GetComponentsInChildren<Collider>(true).Length,groundColliders=ground.Count,
                    artSurfaces=level.surfaces.Length,bridgeSupports=level.bridgeSupports,colliderSources=copiedSources.ToArray(),
                    notes="FLAT OUTDOOR: original BuildFree/BuildLevel route, doorway XZ and encounter markers retained; all gameplay ground and markers are Y=0. One continuous 480m soil-textured plane fills all former bridge gaps and replaces stairs/platforms. Three gate groups retain four blocker colliders shifted to ground. No old walls, roofs, vertical skirts, water or reflection capture. artSurfaces is source-route metadata only, not rendered Rodin placements."
                },true)+"\n");
                Debug.Log("Wuxia FlatOutdoor baked: Y=0 continuous ground, 1 mesh/collider, 3 gate groups/4 blockers, original route XZ retained, no water or raised platforms.");
            }
            finally
            {
                // Old factories own transient art resources. Clear their edit-mode unsafe Destroy lists before closing this disposable scene.
                CleanupScratch(scratch);
                if(previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scratch,true);
                export=null; outputPhysics=null;
            }
        }

        [Serializable] sealed class BakeReport
        {
            public string sourceScene,layout,layoutGuid,notes,buildMode;
            public int physicsColliders,groundColliders,artSurfaces,originalGroundReferences,terrainMeshes;
            public Vector3[] bridgeSupports;
            public string[] colliderSources;
        }
        static Transform NewNode(string name,Transform parent)
        {var node=new GameObject(name).transform;node.SetParent(parent,false);return node;}
        static string PathOf(Transform node)
        {return node.parent ? PathOf(node.parent)+"/"+node.name : node.name;}

        static void BuildContinuousFlatGround()
        {
            // The old footprint is still recorded for route provenance, but no old raised
            // collision or render mesh survives in the exported level.
            for(int i=outputPhysics.childCount-1;i>=0;i--) Object.DestroyImmediate(outputPhysics.GetChild(i).gameObject);
            foreach(var mesh in savedMeshes) if(mesh) Object.DestroyImmediate(mesh);
            savedMeshes.Clear(); ground.Clear(); terrain.Clear();
            for(int i=0;i<supports.Count;i++) supports[i]=new Vector3(supports[i].x,0,supports[i].z);
            for(int i=0;i<surfaces.Count;i++)
            {
                var surface=surfaces[i];surface.center.y=0;surface.size.y=0;surface.rotation=Quaternion.identity;
                surfaces[i]=surface;
            }
            var node=NewNode("FlatContinuousGround_Y0",outputPhysics);
            node.localPosition=new Vector3(31,0,23);
            // The 180m-radius backdrop lies inside this ground extent, so no platform rim
            // or floating slab edge is exposed on the horizon. This mesh has only a top face.
            const float halfExtent=240;
            var meshGround=new Mesh{name="FlatOutdoor_ContinuousSoilGround"};
            // Keep the same continuous plane, with modest triangle edges for PhysX.
            const int cells=8;
            var vertices=new Vector3[(cells+1)*(cells+1)];
            var triangles=new int[cells*cells*6];int index=0;
            for(int z=0;z<=cells;z++)for(int x=0;x<=cells;x++)
                vertices[z*(cells+1)+x]=new Vector3(-halfExtent+x*halfExtent*2/cells,0,-halfExtent+z*halfExtent*2/cells);
            for(int z=0;z<cells;z++)for(int x=0;x<cells;x++)
            {
                int a=z*(cells+1)+x,b=a+cells+1;
                triangles[index++]=a;triangles[index++]=b;triangles[index++]=b+1;
                triangles[index++]=a;triangles[index++]=b+1;triangles[index++]=a+1;
            }
            meshGround.vertices=vertices;meshGround.triangles=triangles;
            var uv=new Vector2[vertices.Length];
            for(int i=0;i<uv.Length;i++)uv[i]=new Vector2((vertices[i].x+31)/4,(vertices[i].z+23)/4);
            meshGround.uv=uv;meshGround.RecalculateNormals();meshGround.RecalculateTangents();meshGround.RecalculateBounds();
            savedMeshes.Add(meshGround);
            var collider=node.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=meshGround;
            ground.Add(collider);terrain.Add(new WuxiaLegacyLevel.TerrainMesh{root=node,mesh=meshGround});
        }

        static Collider CopyCollider(Collider original,Transform parent)
        {
            var node=NewNode(original.name,parent);
            node.SetPositionAndRotation(original.transform.position,original.transform.rotation);
            node.localScale=original.transform.lossyScale;
            var copy=(Collider)node.gameObject.AddComponent(original.GetType());
            EditorUtility.CopySerialized(original,copy);copy.enabled=true;copy.isTrigger=false;
            if(copy is MeshCollider mesh && mesh.sharedMesh)
            {
                var duplicate=Object.Instantiate(mesh.sharedMesh);duplicate.name="LegacyCollision_"+savedMeshes.Count;
                savedMeshes.Add(duplicate);mesh.sharedMesh=duplicate;
            }
            copiedSources.Add(PathOf(original.transform));
            return copy;
        }
        static bool ESlab(string name) => name=="S_Fixed" || name=="REST_Fixed" || name.StartsWith("Moving_") || name=="E_SquareArena_9_6m" || name=="R2_FixedNeck";
        static bool IsOriginalGround(Collider collider)
            => collider is MeshCollider || collider is BoxCollider && (collider.name.StartsWith("BossFloor_") || ESlab(collider.name) || collider.name=="06_ExitLanding");
        static void CopyTerrainMesh(Collider original,Collider copy)
        {
            Mesh mesh;
            if (copy is MeshCollider meshCollider) mesh=meshCollider.sharedMesh;
            else
            {
                var source=original.GetComponent<MeshFilter>();
                if (!source || !source.sharedMesh) throw new InvalidOperationException("Missing original ground mesh: "+original.name);
                mesh=Object.Instantiate(source.sharedMesh); mesh.name="LegacyTerrain_"+savedMeshes.Count;
                savedMeshes.Add(mesh);
            }
            terrain.Add(new WuxiaLegacyLevel.TerrainMesh {root=copy.transform,mesh=mesh});
        }
        static void CollectSurface(Collider original,Collider copy)
        {
            string path=PathOf(original.transform),name=original.name;
            if(original is MeshCollider mesh)
            {
                ground.Add(copy);
                var vertices=mesh.sharedMesh.vertices;var indices=mesh.sharedMesh.triangles;
                var seen=new HashSet<string>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=original.transform.TransformPoint(vertices[indices[i]]),b=original.transform.TransformPoint(vertices[indices[i+1]]),c=original.transform.TransformPoint(vertices[indices[i+2]]);
                    Vector3 normal=Vector3.Cross(b-a,c-a).normalized;if(normal.y<.55f)continue;
                    var bounds=new Bounds(a,Vector3.zero);bounds.Encapsulate(b);bounds.Encapsulate(c);
                    string key=bounds.center.ToString("F4")+bounds.size.ToString("F4");if(!seen.Add(key))continue;
                    Quaternion rotation=Quaternion.FromToRotation(Vector3.up,normal);
                    surfaces.Add(new WuxiaLegacyLevel.Surface { source=path,kind=WuxiaLegacyLevel.SurfaceKind.Floor,center=bounds.center,
                        size=new Vector3(bounds.size.x,.18f,bounds.size.z/Mathf.Max(normal.y,.55f)),rotation=rotation });
                }
                return;
            }
            if(!(original is BoxCollider box))return;
            Vector3 size=Vector3.Scale(box.size,original.transform.lossyScale);
            size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
            Vector3 center=original.transform.TransformPoint(box.center);
            bool floor=name.StartsWith("BossFloor_")||ESlab(name)||name=="06_ExitLanding";
            if(floor)ground.Add(copy);
            bool ceiling=name.Contains("Roof")||name.Contains("Ceiling")||name.Contains("Lintel");
            bool wall=path.Contains("WallSegment")||name.Contains("Wall")||name.Contains("Rail")||name.Contains("Pier")||name.Contains("Arch");
            var kind=floor?WuxiaLegacyLevel.SurfaceKind.Floor:ceiling?WuxiaLegacyLevel.SurfaceKind.Ceiling:wall?WuxiaLegacyLevel.SurfaceKind.Wall:WuxiaLegacyLevel.SurfaceKind.Obstacle;
            if(floor)center+=original.transform.up*size.y*.5f;
            // Gate-frame piers retain their exact collision but are already covered by the dedicated Rodin doorway.
            if(path.Contains("04_ChurchThreshold")||path.Contains("CathedralFacade"))return;
            if(kind==WuxiaLegacyLevel.SurfaceKind.Wall && size.z>size.x)
            {size=new Vector3(size.z,size.y,size.x);surfaces.Add(new WuxiaLegacyLevel.Surface { source=path,kind=kind,center=center,size=size,rotation=original.transform.rotation*Quaternion.Euler(0,90,0) });}
            else surfaces.Add(new WuxiaLegacyLevel.Surface { source=path,kind=kind,center=center,size=size,rotation=original.transform.rotation });
        }

        static void BuildOriginalStaticE(GameObject route)
        {
            // Reuse original geometry methods directly, without Initialize(owner), audio or a controller.
            var original=route.AddComponent<ClockyardBeatStairRoute>();original.enabled=false;
            var type=typeof(ClockyardBeatStairRoute);
            var x=(float[])type.GetField("X",PrivateStatic).GetValue(null);
            var h=(float[])type.GetField("H",PrivateStatic).GetValue(null);
            var slab=type.GetMethod("Slab",PrivateInstance);var wall=type.GetMethod("Wall",PrivateInstance);
            if(x.Length!=9||h.Length!=9||slab==null||wall==null)throw new InvalidOperationException("Original E source changed; review instead of approximating.");
            var root=NewNode("E_BeatStair_RealCollision",route.transform);
            var material=route.transform.Find("01_StaticArchitecture/StoneFloor").GetComponent<Renderer>().sharedMaterial;
            void Slab(string name,Rect rect,float top)=>slab.Invoke(original,new object[]{root,name,rect,top,material});
            void Wall(string name,Vector3 center,Vector3 size)=>wall.Invoke(original,new object[]{root,name,center,size,material});
            for(int i=0;i<8;i++)
            {
                float length=i==4?2.4f:1.8f,width=i==4?4.8f:3.6f;
                var rect=i==0?new Rect(6,45.6f,3,3.6f):new Rect(x[i]-length*.5f,47.4f-width*.5f,length,width);
                float top=ClockyardBeatStairRoute.Upper+h[i];
                Slab(i==0?"S_Fixed":i==4?"REST_Fixed":"Moving_"+i,rect,top);
                supports.Add(new Vector3(i==0?8.4f:x[i],top,47.4f));
            }
            Slab("E_SquareArena_9_6m",new Rect(26.4f,45.6f,9.6f,9.6f),.36f);
            supports.Add(new Vector3(27.6f,.36f,47.4f));
            Slab("R2_FixedNeck",new Rect(36,51.6f,.6f,3.6f),.36f);
            Wall("E_North",new Vector3(16.2f,1.46f,50.4f),new Vector3(20.4f,2.2f,.18f));
            Wall("E_South",new Vector3(16.2f,1.46f,44.4f),new Vector3(20.4f,2.2f,.18f));
            Wall("Arena_North",new Vector3(31.2f,.91f,55.2f),new Vector3(9.6f,1.1f,.18f));
            Wall("Arena_South",new Vector3(31.2f,.91f,45.6f),new Vector3(9.6f,1.1f,.18f));
            Wall("Arena_WestNorth",new Vector3(26.4f,.91f,52.2f),new Vector3(.18f,1.1f,6));
            Wall("Arena_EastSouth",new Vector3(36,.91f,48.6f),new Vector3(.18f,1.1f,6));
            foreach(float z in new[]{51.6f,55.2f})Wall("R2_NeckRail",new Vector3(36.3f,.91f,z),new Vector3(.6f,1.1f,.18f));
        }
        static void AddOriginalExitLanding(GameObject route,WuxiaLegacyLevel level)
        {
            var node=NewNode("06_ExitLanding",route.transform);
            node.localPosition=ClockyardRouteGeometry.ExpandLocal(new Vector3(19*1.2f,-.11f,14.71f*1.2f),1.2f)+ClockyardBossHallLayout.ExitShift;
            node.localScale=new Vector3(1.22f,.22f,.65f);
            var collider=node.gameObject.AddComponent<BoxCollider>();var copy=CopyCollider(collider,outputPhysics);CollectSurface(collider,copy);
            // Original exit landing was an ordinary cube; reuse Unity's same primitive mesh.
            var primitive=GameObject.CreatePrimitive(PrimitiveType.Cube);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=primitive.GetComponent<MeshFilter>().sharedMesh;
            CopyTerrainMesh(collider,copy);Object.DestroyImmediate(primitive);
        }
        static IEnumerable<WuxiaLegacyLevel.Surface> MergeFloorSurfaces(List<WuxiaLegacyLevel.Surface> source)
        {
            // Merge adjacent coplanar original quads only for art placement. Physics stays byte-identical.
            var remaining=new List<WuxiaLegacyLevel.Surface>(source);
            for(int i=0;i<remaining.Count;i++)
            {
                var a=remaining[i];
                if(a.kind!=WuxiaLegacyLevel.SurfaceKind.Floor||Quaternion.Angle(a.rotation,Quaternion.identity)>.01f)continue;
                bool changed;
                do
                {
                    changed=false;
                    for(int j=i+1;j<remaining.Count;j++)
                    {
                        var b=remaining[j];
                        if(b.kind!=a.kind||a.source!=b.source||Mathf.Abs(a.center.y-b.center.y)>.001f||Quaternion.Angle(b.rotation,Quaternion.identity)>.01f)continue;
                        bool alongX=Mathf.Abs(a.center.z-b.center.z)<.001f&&Mathf.Abs(a.size.z-b.size.z)<.001f&&Mathf.Abs(Mathf.Abs(a.center.x-b.center.x)-(a.size.x+b.size.x)*.5f)<.001f&&a.size.x+b.size.x<=3.6001f;
                        bool alongZ=Mathf.Abs(a.center.x-b.center.x)<.001f&&Mathf.Abs(a.size.x-b.size.x)<.001f&&Mathf.Abs(Mathf.Abs(a.center.z-b.center.z)-(a.size.z+b.size.z)*.5f)<.001f&&a.size.z+b.size.z<=3.6001f;
                        if(!alongX&&!alongZ)continue;
                        float areaA=a.size.x*a.size.z,areaB=b.size.x*b.size.z;
                        a.center=(a.center*areaA+b.center*areaB)/(areaA+areaB);
                        if(alongX)a.size.x+=b.size.x;else a.size.z+=b.size.z;
                        remaining.RemoveAt(j);changed=true;break;
                    }
                }while(changed);
                remaining[i]=a;
            }
            return remaining;
        }
        static void AddMarkers(WuxiaLegacyLevel level)
        {
            var root=NewNode("Markers",export.transform);
            void Marker(string name,Vector3 position){var node=NewNode(name,root);node.position=position;}
            Marker("Spawn",level.Spawn);Marker("FirstCheckpoint",level.FirstCheckpoint);Marker("UpperCheckpoint",level.UpperCheckpoint);
            Marker("TutorialEnemy",new Vector3(0,0,6.6f));
            for(int i=0;i<level.GuardPositions.Length;i++)Marker("Guard_"+i,level.GuardPositions[i]);
            Marker("Boss",level.BossSpawn);Marker("Exit",level.Exit);
            for(int i=0;i<supports.Count;i++)Marker("BridgeSupport_"+i,supports[i]);
        }
        static void SaveMeshes()
        {
            const string path=Folder+"/CollisionMeshes.asset";
            if(AssetDatabase.LoadAssetAtPath<Object>(path))AssetDatabase.DeleteAsset(path);
            for(int i=0;i<savedMeshes.Count;i++)
            {if(i==0)AssetDatabase.CreateAsset(savedMeshes[i],path);else AssetDatabase.AddObjectToAsset(savedMeshes[i],path);}
        }
        static void CleanupScratch(Scene scene)
        {
            var transient=new HashSet<Object>();
            foreach(var root in scene.GetRootGameObjects())
                foreach(var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    component.enabled=false;
                    for(Type type=component.GetType();type!=null&&type!=typeof(MonoBehaviour);type=type.BaseType)
                        foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
                        {
                            object value=field.GetValue(component);
                            if(value is Object obj && obj && !EditorUtility.IsPersistent(obj))
                            {
                                if(!(obj is Component)&&!(obj is GameObject))transient.Add(obj);
                                if(!field.IsInitOnly)field.SetValue(component,null);
                            }
                            else if(value is IList list && !list.IsFixedSize)
                            {
                                foreach(var item in list)if(item is Object asset&&asset&&!EditorUtility.IsPersistent(asset)&&!(asset is Component)&&!(asset is GameObject))transient.Add(asset);
                                list.Clear();
                            }
                            else if(value is IDictionary dictionary)dictionary.Clear();
                        }
                }
            foreach(var asset in transient)if(asset&&!EditorUtility.IsPersistent(asset))Object.DestroyImmediate(asset);
        }
    }
}
