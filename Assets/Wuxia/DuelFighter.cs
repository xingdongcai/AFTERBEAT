using UnityEngine;
using static MidnightMusicRoom.DuelArt;

namespace MidnightMusicRoom
{
    internal sealed class DuelFighter
    {
        internal readonly CharacterController body;
        internal Transform Root => body.transform;
        internal Transform SwordRoot => blade;
        internal Transform SwordTip { get; private set; }
        internal Transform BladeBase { get; private set; }
        internal Transform ScabbardMount { get; private set; }
        internal Transform WeaponHand => rodin ? rodin.Hand : arms[1];
        internal TrailRenderer ExistingSwordTrail => trail;
        internal readonly Transform ground,visual;
        readonly Transform[] legs=new Transform[2],arms=new Transform[2];
        readonly Transform blade;
        readonly RodinFighterVisual rodin;
        readonly TrailRenderer trail;
        readonly LineRenderer ripple;
        Vector3 rippleOrigin;
        float rippleAt=-2;
        float walkingDistance, hurtTime=-1;
        Vector3 movedSincePose;
        bool externalEffects;
        internal void UseExternalEffects()
        {
            externalEffects=true;
            trail.emitting=false;
            trail.enabled=false;
            trail.Clear();
            ripple.enabled=false;
        }
        internal void Parry(){if(rodin)rodin.Parry();}
        internal void Flinch(){hurtTime=Time.time; if(rodin)rodin.Flinch();}
        internal void SetAction(DuelAction action,float phase){if(rodin)rodin.SetAction(action,phase);}
        internal void ResetPose()
        {
            hurtTime=rippleAt=-2; walkingDistance=0; trail.Clear();
            movedSincePose=Vector3.zero;
            if(rodin)rodin.ResetPose();
            Pose(0,0,0,0,0,0);
        }
        internal DuelFighter(DuelArt art,bool boss)
        {
            var root=Node(boss?"寒江客":"少年",art.transform,Vector3.zero);
            body=FreeRhythmCombatController.AddBody(root.gameObject,.27f,1.8f);
            ground=Node("GroundAnchor",root,Vector3.zero);
            visual=Node("Visual",root,Vector3.zero);
            string role=boss?"Boss":"Hero";
            var prefab=Resources.Load<GameObject>("Wuxia/Rodin/"+role+"/"+role);
            if(prefab)
            {
                rodin=visual.gameObject.AddComponent<RodinFighterVisual>();
                rodin.Initialize(prefab,visual);
                blade=rodin.SwordGrip;
            }
            else
            {
                var coat=boss?art.ink:art.white;
                var hair=art.ink;
                for(int i=0;i<2;i++)
                {
                    int side=i==0?-1:1;
                    legs[i]=Node("髋",visual,V(side*.108f,.88f,0));
                    art.Form("裤腿",legs[i],Vector3.zero,art.ink,10,V(-.62f,.075f,.075f),V(-.35f,.095f,.09f),V(-.16f,.114f,.106f),V(0,.105f,.105f));
                    art.Form("长靴",legs[i],Vector3.zero,art.wood,10,V(-.88f,.085f,.145f),V(-.80f,.087f,.145f),V(-.7f,.074f,.079f),V(-.4f,.083f,.087f));
                    arms[i]=Node("肩",visual,V(side*.225f,1.45f,0));
                    art.Form("衣袖",arms[i],Vector3.zero,coat,10,V(-.36f,.083f,.09f),V(-.27f,.10f,.11f),V(-.09f,.098f,.102f),V(.02f,.073f,.075f));
                    art.Form("护腕",arms[i],Vector3.zero,art.wood,9,V(-.51f,.052f,.056f),V(-.31f,.074f,.079f));
                    art.Form("手",arms[i],V(0,-.53f,0),art.skin,10,V(-.07f,.035f,.049f),V(0,.052f,.056f),V(.06f,.044f,.044f));
                }
                art.Form("交领外袍",visual,Vector3.zero,coat,16,V(.65f,.27f,.193f),V(.9f,.225f,.155f),V(1.07f,.174f,.132f),V(1.34f,.232f,.146f),V(1.43f,.239f,.136f),V(1.50f,.105f,.09f));
                var collar=Box("斜襟",visual,V(.012f,1.34f,.136f),V(.047f,.34f,.018f),boss?art.slate:art.stone);
                collar.Rotate(0,0,-33);
                art.Form("朱红腰封",visual,V(0,1.025f,0),art.red,16,V(0,.191f,.15f),V(.091f,.187f,.146f));
                var ribbon=Box("短绦",visual,V(-.17f,.85f,.10f),V(.052f,.36f,.028f),art.red); ribbon.Rotate(0,0,-13);
                art.Form("颈",visual,V(0,1.49f,0),art.skin,12,V(0,.067f,.064f),V(.10f,.067f,.066f));
                art.Form("面部",visual,V(0,1.55f,0),art.skin,16,V(0,.055f,.071f),V(.055f,.09f,.093f),V(.15f,.102f,.101f),V(.218f,.081f,.084f));
                art.Form("束发",visual,V(0,1.69f,-.014f),hair,16,V(0,.105f,.101f),V(.071f,.106f,.106f),V(.108f,.078f,.077f),V(.113f,.045f,.043f));
                art.Form("发髻",visual,V(0,1.8f,-.024f),hair,12,V(0,.056f,.055f),V(.05f,.066f,.069f),V(.099f,.035f,.034f));
                var tie=Box("发绳",visual,V(0,1.81f,-.026f),V(.114f,.017f,.109f),art.red);
                tie.Rotate(0,19,0);
                for(int side=-1;side<=1;side+=2)
                {
                    var panel=Box("开衩衣摆",visual,V(side*.117f,.72f,-.126f),V(.20f,.54f,.038f),coat);
                    panel.Rotate(-9,side*18,side*8);
                }
                if(boss) art.Form("斗笠",visual,V(0,1.73f,0),art.wood,24,V(0,.36f,.36f),V(.035f,.35f,.35f),V(.19f,.067f,.067f),V(.195f,.033f,.033f));
                blade=Node("直剑 · 握持点",arms[1],V(0,-.55f,.015f));
                art.Form("柄",blade,Vector3.zero,art.wood,8,V(-.10f,.022f,.02f),V(.10f,.023f,.02f));
                Box("护手",blade,V(0,.11f,0),V(.16f,.028f,.044f),art.gold);
                art.Form("剑身",blade,Vector3.zero,art.steel,4,V(.12f,.037f,.012f),V(.85f,.027f,.009f),V(1,.001f,.001f));
                blade.localRotation=Quaternion.Euler(60,10,-43);
            }
            ScabbardMount=rodin?rodin.ScabbardMount:Node("ScabbardMount",visual,V(-.19f,.98f,-.05f));
            BladeBase=Node("BladeBase",blade,V(0,.12f,0));
            SwordTip=Node("SwordTip",blade,V(0,.90f,0));
            trail=SwordTip.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial=art.mist; trail.time=.105f; trail.startWidth=.07f; trail.endWidth=0;
            trail.emitting=false; trail.minVertexDistance=.04f;
            ripple=Node("水纹",root,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            ripple.sharedMaterial=art.mist; ripple.useWorldSpace=true; ripple.loop=true;
            ripple.positionCount=32; ripple.enabled=false;

        }
        internal void Move(Vector3 delta)
        {
            Vector3 next=Root.position+delta;
            next.x=Mathf.Clamp(next.x,-6.65f,6.65f);
            next.z=Mathf.Clamp(next.z,-8.65f,8.65f);
            var before=Root.position;
            body.Move(next-before);
            float travelled=Vector3.Distance(before,Root.position);
            walkingDistance+=travelled;
            movedSincePose+=Root.position-before;
            if(walkingDistance>.78f && Root.position.z<.5f && Root.position.z>-7.7f)
            {
                walkingDistance=0; rippleOrigin=Root.position+Vector3.up*.025f; rippleAt=Time.time;
            }
        }
        internal void Pose(float stride,float swing,float guard,float crouch,float fall,float simulationDelta=-1)
        {
            bool moving=movedSincePose.sqrMagnitude>.00000001f;
            Vector3 localMovement=Root.InverseTransformDirection(movedSincePose);
            movedSincePose=Vector3.zero;
            if(!externalEffects)
            {
                trail.emitting=Mathf.Abs(swing)>.4f;
                float age=(Time.time-rippleAt)/.6f;
                ripple.enabled=age>=0 && age<1;
                if(ripple.enabled)
                {
                    ripple.startWidth=ripple.endWidth=(1-age)*.018f;
                    for(int i=0;i<ripple.positionCount;i++)
                    {
                        float angle=i*2*Mathf.PI/ripple.positionCount;
                        ripple.SetPosition(i,rippleOrigin+V(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.1f+.42f*age));
                    }
                }
            }
            if(rodin)
            {
                rodin.Pose(stride,swing,guard,crouch,fall,moving,simulationDelta,localMovement);
                return;
            }
            legs[0].localRotation=Quaternion.Euler(stride*23-crouch*18,0,0);
            legs[1].localRotation=Quaternion.Euler(-stride*23+crouch*18,0,0);
            arms[0].localRotation=Quaternion.Euler(-16-stride*15-guard*45,0,-12);
            arms[1].localRotation=Quaternion.Euler(-25+stride*8-guard*52-swing*80,swing*55,12+swing*29);
            visual.localPosition=V(0,-crouch*.16f,0);
            float recoil=Mathf.Clamp01(1-(Time.time-hurtTime)/.22f);
            visual.localRotation=Quaternion.Euler(crouch*17-recoil*14,recoil*9,fall*83);
        }
    }
}
