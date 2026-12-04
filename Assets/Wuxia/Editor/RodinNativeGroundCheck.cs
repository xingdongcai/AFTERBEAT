using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
namespace MidnightMusicRoom.EditorTools
{
    public static class RodinNativeGroundCheck
    {
        [MenuItem("AFTERBEAT/Inspect Native Ground")]
        public static void Run()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            var result=new System.Text.StringBuilder();
            try {
                foreach(string role in new[]{"Hero","Boss"}) {
                    var actor=new GameObject(role);SceneManager.MoveGameObjectToScene(actor,scene);
                    var type=typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.RodinFighterVisual");
                    var action=typeof(WuxiaBossDuel).Assembly.GetType("MidnightMusicRoom.DuelAction");
                    var visual=actor.AddComponent(type);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    type.GetMethod("Initialize",flags).Invoke(visual,new object[]{Resources.Load<GameObject>("Wuxia/Rodin/"+role+"/"+role),actor.transform});
                    foreach(float phase in new[]{0f,.5f,1f}) {
                        type.GetMethod("SamplePose",flags).Invoke(visual,new object[]{Enum.Parse(action,"Idle"),phase});
                        var bounds=(Bounds)typeof(RodinNativeAnimationSetup).GetMethod("SkinBounds",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{actor});
                        result.AppendLine(role+" phase="+phase+" manual="+bounds+" baked="+type.GetMethod("BakedBottom",flags).Invoke(visual,null));
                        foreach(var t in actor.GetComponentsInChildren<Transform>())if(t.name=="Hips"||t.name=="Armature"||t.name=="Mesh_0"||t.name=="RodinModel")result.AppendLine(t.name+" local="+t.localPosition+" world="+t.position+" rotation="+t.localEulerAngles+" scale="+t.lossyScale);
                    }
                    var rawPath="Assets/Wuxia/Editor/AnimationSources/Native/"+role+"NativeReviewRaw.fbx";
                    var raw=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(rawPath));SceneManager.MoveGameObjectToScene(raw,scene);
                    try {
                        foreach(var a in raw.GetComponentsInChildren<Animator>())a.enabled=false;
                        var liveRoot=actor.GetComponentInChildren<Animator>().transform;
                        var liveBones=liveRoot.GetComponentsInChildren<Transform>().ToDictionary(t=>AnimationUtility.CalculateTransformPath(t,liveRoot));
                        float maxPosition=0,maxAngle=0,maxScale=0;int compared=0;
                        foreach(var pair in new[]{("Idle","human_000093"),("Walk","human_000089"),("Run","human_000067")}) {
                            var clip=AssetDatabase.LoadAllAssetsAtPath(rawPath).OfType<AnimationClip>().Single(c=>c.GetType()==typeof(AnimationClip)&&c.name=="Armature|"+pair.Item2);
                            foreach(float phase in new[]{0f,.2f,.4f,.6f,.8f}) {
                                clip.SampleAnimation(raw,phase*clip.length);
                                type.GetMethod("SamplePose",flags).Invoke(visual,new object[]{Enum.Parse(action,pair.Item1),phase});
                                foreach(var bone in raw.GetComponentsInChildren<Transform>()) {
                                    if(bone==raw.transform)continue;
                                    string path=AnimationUtility.CalculateTransformPath(bone,raw.transform);var live=liveBones[path];
                                    maxPosition=Mathf.Max(maxPosition,Vector3.Distance(live.localPosition,bone.localPosition));
                                    maxAngle=Mathf.Max(maxAngle,Quaternion.Angle(live.localRotation,bone.localRotation));
                                    maxScale=Mathf.Max(maxScale,Vector3.Distance(live.localScale,bone.localScale));compared++;
                                }
                            }
                        }
                        result.AppendLine($"SOURCE EQUALITY {role}: {compared} transforms, max local position {maxPosition:R}, rotation {maxAngle:R} degrees, scale {maxScale:R}");
                        if(maxPosition>.0001f || maxAngle>.1f || maxScale>.0001f)throw new InvalidOperationException(role+" differs from its untouched native in-place skeleton: "+result);
                    }finally{Object.DestroyImmediate(raw);}
                    Object.DestroyImmediate(actor);
                }
                File.WriteAllText("Docs/WuxiaBossDuel/NativeLocomotion/GroundDiagnostic.txt",result.ToString());
            }finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
