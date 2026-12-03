using System;
using System.Reflection;
using System.IO;
using MidnightMusicRoom.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MidnightMusicRoom.EditorTools
{
    [InitializeOnLoad]
    public static class DuelPlayCheck
    {
        const string Active="Wuxia.PlayCheck";
        static readonly BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        static bool done;
        static DuelPlayCheck(){ EditorApplication.update+=Check; }
        [MenuItem("AFTERBEAT/Validate Duel in Play Mode")]
        public static void RunInEditor()
        {
            SessionState.SetBool("Wuxia.CheckInteractive",true);
            Run();
        }
        public static void Run()
        {
            done=false;
            EditorSceneManager.OpenScene(DuelBuild.Scene);
            SessionState.SetBool(Active,true);
            EditorApplication.EnterPlaymode();
        }
        static void Require(bool condition,string label)
        {
            if(!condition) throw new Exception(label);
            Debug.Log("DUEL PASS "+label);
        }
        static void Finish(bool success,string message)
        {
            SessionState.SetBool(Active,false);
            Directory.CreateDirectory("Docs/WuxiaBossDuel");
            File.WriteAllText("Docs/WuxiaBossDuel/GameplayValidation.txt",message+"\n");
            if(SessionState.GetBool("Wuxia.CheckInteractive",false))
            {
                SessionState.SetBool("Wuxia.CheckInteractive",false);
                EditorApplication.ExitPlaymode();
            }
            else EditorApplication.Exit(success?0:1);
        }
        static void Check()
        {
            if(!SessionState.GetBool(Active,false)||!EditorApplication.isPlaying||done||Time.frameCount<8)return;
            try
            {
                var game=Object.FindAnyObjectByType<WuxiaBossDuel>();
                var t=typeof(WuxiaBossDuel);
                T Get<T>(string name)=>(T)t.GetField(name,Private).GetValue(game);
                void Call(string name,params object[] args)=>t.GetMethod(name,Private).Invoke(game,args);
                done=true;
                var hero=game.transform.Find("少年"); var enemy=game.transform.Find("寒江客");
                Require(hero&&enemy&&Camera.main,"actors and follow camera");
                Require(game.GetComponents<AudioSource>()[0].clip!=null,"independent background score");
                void ResetClose()
                {
                    Call("Restart");
                    var body=enemy.GetComponent<CharacterController>();
                    body.enabled=false; enemy.position=hero.position+Vector3.forward*1.55f; body.enabled=true;
                    Physics.SyncTransforms();
                }
                var rules=Get<FreeCombatRules>("rules");
                ResetClose();
                Call("TickPlayer",.01f,Vector3.zero,false,true,false,false);
                Call("TickPlayer",.21f,Vector3.zero,false,false,false,false);
                Require(Get<int>("bossHP")==20,"light sword contacts once");
                Call("TickPlayer",.20f,Vector3.zero,false,false,false,false);
                Require(Get<int>("bossHP")==20,"recovery cannot repeat damage");
                ResetClose(); Call("TickBoss",.01f);
                Call("TickPlayer",.01f,Vector3.zero,false,false,false,true); Call("TickBoss",.66f);
                Require(rules.Health==10&&Get<string>("feedback")=="弹","timed parry");
                ResetClose(); Call("TickBoss",.01f);
                Call("TickPlayer",.01f,Vector3.zero,false,false,false,true);
                Call("TickPlayer",.3f,Vector3.zero,false,false,false,true); Call("TickBoss",.66f);
                Require(rules.Health==10&&Get<string>("feedback")=="格","held guard");
                ResetClose(); Call("TickBoss",.01f);
                Call("TickPlayer",.03f,Vector3.right,true,false,false,false); Call("TickBoss",.66f);
                Require(rules.Health==10&&hero.position.x>.1f,"dodge movement and immunity");
                ResetClose();
                for(int i=0;i<2;i++)
                {
                    Call("TickBoss",.01f); Call("TickBoss",1.2f); Call("TickBoss",2f);
                }
                int before=rules.Health;
                Call("TickBoss",.01f); Call("TickPlayer",.01f,Vector3.zero,false,false,false,true);
                Call("TickBoss",1.17f);
                Require(before-rules.Health==4,"charged slash penetrates guard");
                ResetClose();
                for(int i=0;i<7;i++){
                    Call("TickPlayer",.01f,Vector3.zero,false,false,true,false);
                    Call("TickPlayer",.8f,Vector3.zero,false,false,false,false);
                }
                Require(rules.Won,"heavy attacks can win duel");
                ResetClose();
                for(int i=0;i<9&&!rules.Dead;i++){
                    Call("TickBoss",.01f);Call("TickBoss",1.3f);Call("TickBoss",2f);
                }
                Require(rules.Dead,"boss attack rotation can defeat player");
                Call("Restart"); Require(rules.Health==10&&Get<int>("bossHP")==21&&!rules.Won,"restart restores both fighters");
                Finish(true,"11 gameplay checks passed");
            }
            catch(Exception ex){Debug.LogException(ex); Finish(false,ex.ToString());}
        }
    }
}
