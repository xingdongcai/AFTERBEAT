using UnityEngine;
using UnityEngine.InputSystem;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public sealed partial class WuxiaBossDuel : MonoBehaviour
    {
        enum BossState { Approach, Windup, Recovery }
        readonly FreeCombatRules rules=new();
        DuelFighter hero,enemy;
        RearFollowCameraRig cameraRig;
        DuelArt art;
        BossState state;
        float stateTime, attackTime, attackLength, dodgeTime, guardAge, feedbackTime;
        int moveIndex,bossHP;
        const int MaxBossHP=21;
        bool heavy,contact,guard;
        Vector3 dodgeDirection;
        string feedback;
        static readonly string[] Names={"横斩","突进斩","破势重斩"};
        static readonly float[] Windups={.65f,.82f,1.16f}, Ranges={2.1f,2.0f,2.5f};
        void Start()
        {
            art=gameObject.AddComponent<DuelArt>(); art.Prepare(); art.Court();
            hero=new DuelFighter(art,false); enemy=new DuelFighter(art,true);
            cameraRig=DuelArt.Node("跟随镜头",transform,Vector3.zero).gameObject.AddComponent<RearFollowCameraRig>();
            cameraRig.distance=4.6f; cameraRig.height=2.3f; cameraRig.lookHeight=1.05f;
            cameraRig.lookAhead=1.6f; cameraRig.ignoredRoot=hero.Root;
            InitAudio(); Restart();
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-wuxiaCapture")>=0)
                StartCoroutine(CaptureOpening());
        }
        System.Collections.IEnumerator CaptureOpening()
        {
            for(int i=0;i<4;i++) yield return new WaitForEndOfFrame();
            string path=System.IO.Path.Combine(Application.persistentDataPath,"WuxiaBossDuel.png");
            var pixels=ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(path,pixels.EncodeToPNG());
            Destroy(pixels);
            Debug.Log("Wuxia capture: "+path);
        }
        void Restart()
        {
            FreeRhythmCombatController.Teleport(hero.body,new Vector3(0,0,-3.5f));
            FreeRhythmCombatController.Teleport(enemy.body,new Vector3(0,0,4));
            hero.Root.rotation=Quaternion.identity; enemy.Root.rotation=Quaternion.Euler(0,180,0);
            rules.Reset(); bossHP=MaxBossHP; state=BossState.Approach; moveIndex=0;
            stateTime=attackTime=dodgeTime=feedbackTime=0; guard=false; contact=false;
            if(cameraRig.OutputCamera==null) cameraRig.Initialize(hero.ground);
            cameraRig.ResetView(new Cell(0,1)); cameraRig.OutputCamera.backgroundColor=RenderSettings.fogColor;
            hero.ResetPose(); enemy.ResetPose();
        }
        void Update()
        {
            var k=Keyboard.current; var m=Mouse.current;
            if(k!=null && k.rKey.wasPressedThisFrame){Restart();return;}
            float dt=Time.deltaTime;
            feedbackTime-=dt;
            if(rules.Won||rules.Dead)
            {
                (rules.Won?enemy:hero).Pose(0,0,0,0,1);
                return;
            }
            Vector3 input=Vector3.zero;
            if(k!=null) input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,
                (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0)).normalized;
            Vector3 toward=enemy.Root.position-hero.Root.position;
            if(toward.sqrMagnitude>.0001f) hero.Root.rotation=Quaternion.LookRotation(toward);
            float yaw=hero.Root.eulerAngles.y;
            cameraRig.SetOrbitAngles(yaw-10,13);
            input=Quaternion.Euler(0,yaw-10,0)*input;
            TickPlayer(dt,input,k!=null&&k.spaceKey.wasPressedThisFrame,
                (k!=null&&k.jKey.wasPressedThisFrame)||(m!=null&&m.leftButton.wasPressedThisFrame),
                k!=null&&k.kKey.wasPressedThisFrame,k!=null&&k.lKey.isPressed);
            if(!rules.Won) TickBoss(dt);
        }
        void TickPlayer(float dt,Vector3 input,bool dodge,bool light,bool strong,bool block)
        {
            bool free=attackTime<=0&&dodgeTime<=0;
            bool guarding=free&&block&&!dodge;
            guardAge=guarding&&guard?guardAge+dt:0; guard=guarding;
            if(free&&dodge)
            {
                dodgeTime=.37f; dodgeDirection=input.sqrMagnitude>.01f?input:-hero.Root.forward;
                Sound(0);
            }
            else if(free&&!guard&&(light||strong))
            {
                heavy=strong; attackLength=heavy?.73f:.39f; attackTime=attackLength;
                contact=false; Sound(heavy?2:1);
            }
            float swing=0, crouch=0, stride=0;
            if(dodgeTime>0)
            {
                hero.Move(dodgeDirection*(6.3f*Mathf.Min(dt,dodgeTime)));
                dodgeTime-=dt; crouch=1;
            }
            else if(attackTime>0)
            {
                attackTime=Mathf.Max(0,attackTime-dt);
                float phase=1-attackTime/attackLength;
                swing=Mathf.Sin(phase*Mathf.PI*2);
                hero.SetAction(heavy?DuelAction.Heavy:DuelAction.Light,phase);
                if(!contact&&phase>=.48f)
                {
                    contact=true;
                    bool hit=InSector(hero,enemy,heavy?2.25f:1.9f,58);
                    var result=rules.ResolveSequencedAttack(1,heavy,false,false,hit,false);
                    if(hit)
                    {
                        enemy.Flinch(); bossHP=Mathf.Max(0,bossHP-result.Damage); Signal(heavy?"重创":"中",3);
                        if(bossHP==0) rules.MarkWon();
                    }
                }
            }
            else
            {
                hero.Move(input*(guard?1.1f:3.35f)*dt);
                stride=Mathf.Sin(Time.time*11)*input.magnitude;
            }
            hero.Pose(stride,swing,guard?1:0,crouch,0);
        }
        static bool InSector(DuelFighter from,DuelFighter to,float radius,float halfAngle)
            => FreeRhythmCombatController.ContainsEnemySector(to.Root.position,from.Root.position,from.Root.forward,radius,halfAngle);
        void TickBoss(float dt)
        {
            Vector3 delta=hero.Root.position-enemy.Root.position;
            float stride=0,swing=0;
            stateTime-=dt;
            switch(state)
            {
                case BossState.Approach:
                    if(delta.sqrMagnitude>.001f) enemy.Root.rotation=Quaternion.LookRotation(delta);
                    if(delta.magnitude>(moveIndex==1?3.3f:1.75f))
                    {
                        enemy.Move(delta.normalized*(dt*2.05f)); stride=Mathf.Sin(Time.time*8);
                    }
                    else {state=BossState.Windup; stateTime=Windups[moveIndex]; Sound(6);}
                    break;
                case BossState.Windup:
                    swing=Mathf.Clamp01(1-stateTime/Windups[moveIndex]);
                    enemy.SetAction(BossAction(),swing*.48f);
                    if(moveIndex==1&&stateTime<.25f)
                    {
                        float travelTime=Mathf.Clamp(stateTime+dt,0,.25f)-Mathf.Clamp(stateTime,0,.25f);
                        enemy.Move(enemy.Root.forward*(travelTime*6));
                    }
                    if(stateTime<=0)
                    {
                        state=BossState.Recovery; stateTime=moveIndex==2?1.55f:.93f;
                        if(dodgeTime<=0&&InSector(enemy,hero,Ranges[moveIndex],moveIndex==1?32:76))
                        {
                            if(guard&&moveIndex!=2)
                            {
                                bool parry=guardAge<=.2f;
                                Signal(parry?"弹":"格",parry?5:4);
                                if(parry){enemy.Flinch(); stateTime=2.05f;}
                            }
                            else {hero.Flinch(); rules.Hurt(moveIndex==2?4:2);Signal(moveIndex==2?"破":"伤",7);}
                        }
                    }
                    break;
                case BossState.Recovery:
                    swing=-Mathf.Clamp01(stateTime);
                    float recovery=moveIndex==2?1.55f:.93f;
                    enemy.SetAction(BossAction(),Mathf.Lerp(.48f,1,1-Mathf.Clamp01(stateTime/recovery)));
                    if(stateTime<=0){moveIndex=(moveIndex+1)%3;state=BossState.Approach;}
                    break;
            }
            enemy.Pose(stride,swing,0,0,0);
        }
        DuelAction BossAction() => moveIndex==2?DuelAction.Heavy:moveIndex==1?DuelAction.Thrust:DuelAction.Light;
        void Signal(string message,int cue){feedback=message; feedbackTime=.47f; Sound(cue);}
    }
}
