using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace MidnightMusicRoom.EditorTools
{
 public static class RodinInputFacingCheck
 {
  [Serializable] class InputMesh { public Vector3[] vertices; public Vector2[] uv; public int[] indices; }
  [MenuItem("AFTERBEAT/Inspect Rodin Input Facing")]
  public static void Run()
  {
   string output="Docs/WuxiaBossDuel/NativeLocomotion/InputFacing";Directory.CreateDirectory(output);
   var scene=EditorSceneManager.NewPreviewScene();var target=new RenderTexture(640,640,24);var old=RenderTexture.active;
   try {
    var camera=new GameObject("Facing camera").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;camera.targetTexture=target;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.gray;camera.fieldOfView=35;
    var light=new GameObject("Facing light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=2;light.transform.rotation=Quaternion.Euler(30,-30,0);
    foreach(string role in new[]{"Hero","Boss"}) {
     var data=JsonUtility.FromJson<InputMesh>(File.ReadAllText("/tmp/"+role+"-input-mesh.json"));
     var mesh=new Mesh();mesh.vertices=data.vertices;mesh.uv=data.uv.Select(v=>new Vector2(v.x,1-v.y)).ToArray();mesh.triangles=data.indices;mesh.RecalculateNormals();mesh.RecalculateBounds();
     var node=new GameObject(role+" original GLB coordinates");SceneManager.MoveGameObjectToScene(node,scene);node.AddComponent<MeshFilter>().sharedMesh=mesh;
     var material=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Wuxia/Resources/Wuxia/Rodin/"+role+"/Materials/Material_0.mat"));material.shader=Shader.Find("Universal Render Pipeline/Unlit");material.SetFloat("_Cull",0);node.AddComponent<MeshRenderer>().sharedMaterial=material;
     foreach(int sign in new[]{1,-1}) {
      camera.transform.position=new Vector3(0,.15f,sign*3.3f);camera.transform.LookAt(Vector3.zero);
      camera.Render();RenderTexture.active=target;var tex=new Texture2D(640,640,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,640,640),0,0);tex.Apply();File.WriteAllBytes(output+"/"+role+(sign==1?"_FromPlusZ":"_FromMinusZ")+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);
     }
     Object.DestroyImmediate(node);Object.DestroyImmediate(mesh);Object.DestroyImmediate(material);
    }
   } finally {RenderTexture.active=old;EditorSceneManager.ClosePreviewScene(scene);Object.DestroyImmediate(target);}
  }
 }
}
