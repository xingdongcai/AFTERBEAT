using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    public static class RodinPartExport
    {
        [Serializable] sealed class PartSet { public string role; public List<Part> meshes = new(); }
        [Serializable] sealed class Part
        {
            public string name;
            public Vector3[] vertices, normals;
            public Vector2[] uv;
            public int[] triangles;
            public Vector3 min, max;
            public List<Section> submeshes = new();
        }
        [Serializable] sealed class Section { public string material; public int[] triangles; }

        [MenuItem("AFTERBEAT/Export Rodin Separated Parts")]
        public static void Export()
        {
            foreach (string role in new[] { "Hero", "Boss" })
            {
                string path = "Assets/Wuxia/Editor/RodinParts/" + role + "/base_basic_pbr.fbx";
                if (!File.Exists(path)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.isReadable = true;
                importer.SaveAndReimport();
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    var data = new PartSet { role = role };
                    foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = filter.sharedMesh;
                        var renderer = filter.GetComponent<Renderer>();
                        var vertices = mesh.vertices;
                        var normals = mesh.normals;
                        var uv = mesh.uv;
                        var part = new Part {
                            name = filter.name, vertices = new Vector3[vertices.Length],
                            normals = new Vector3[vertices.Length], uv = uv, triangles = mesh.triangles,
                            min = Vector3.positiveInfinity, max = Vector3.negativeInfinity
                        };
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            Vector3 vertex = filter.transform.TransformPoint(vertices[i]);
                            Vector3 normal = normals.Length == vertices.Length ? filter.transform.TransformDirection(normals[i]).normalized : Vector3.up;
                            part.vertices[i] = vertex; part.normals[i] = normal;
                            part.min = Vector3.Min(part.min, vertex); part.max = Vector3.Max(part.max, vertex);
                        }
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                            part.submeshes.Add(new Section { material = renderer.sharedMaterials[sub].name, triangles = mesh.GetTriangles(sub) });
                        data.meshes.Add(part);
                    }
                    Directory.CreateDirectory("/tmp/afterbeat-rodin");
                    File.WriteAllText("/tmp/afterbeat-rodin/" + role + "PartsMeshes.json", JsonUtility.ToJson(data));
                    Debug.Log("Exported Rodin " + role + " parts " + data.meshes.Count);
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }
    }
}
