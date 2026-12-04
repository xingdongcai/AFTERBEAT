using System;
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
        internal Transform WeaponHand => rodin.Hand;
        internal TrailRenderer ExistingSwordTrail => trail;
        internal readonly Transform ground,visual;
        readonly Transform blade;
        readonly RodinFighterVisual rodin;
        readonly TrailRenderer trail;
        readonly LineRenderer ripple;
        Vector3 rippleOrigin;
        float rippleAt=-2;
        float walkingDistance;
        Vector3 movedSincePose;
        bool externalEffects;
        WuxiaLegacyLevel terrain;
        float verticalSpeed;
        internal void UseTerrain(WuxiaLegacyLevel level)
        {
            terrain = level;
            body.stepOffset = .32f;
            body.slopeLimit = 50;
            verticalSpeed = 0;
        }
        internal void TickGravity(float dt)
        {
            if (!terrain || !body.enabled) return;
            verticalSpeed = body.isGrounded ? -2 : Mathf.Max(-24, verticalSpeed - 18 * dt);
            var flags = body.Move(Vector3.up * (verticalSpeed * dt));
            if ((flags & CollisionFlags.Below) != 0) verticalSpeed = -2;
        }
        internal void ResetGravity() { verticalSpeed = 0; }
        internal void UseExternalEffects()
        {
            externalEffects=true;
            trail.emitting=false;
            trail.enabled=false;
            trail.Clear();
            ripple.enabled=false;
        }
        internal void Parry(){rodin.Parry();}
        internal void Flinch(){rodin.Flinch();}
        internal void SetAction(DuelAction action,float phase){rodin.SetAction(action,phase);}
        internal void ResetPose()
        {
            rippleAt=-2; walkingDistance=0; verticalSpeed=0; trail.Clear();
            movedSincePose=Vector3.zero;
            rodin.ResetPose();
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
            if(!prefab) throw new InvalidOperationException("Missing required Rodin fighter prefab: "+role);
            rodin=visual.gameObject.AddComponent<RodinFighterVisual>();
            rodin.Initialize(prefab,visual);
            blade=rodin.SwordGrip;
            ScabbardMount=rodin.ScabbardMount;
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
            rodin.InvalidateLocomotion();
            MoveBody(delta);
        }
        internal void MoveLocomotion(Vector3 delta,bool wantsMovement,float dt)
        {
            MoveBody(rodin.ResolveLocomotionMove(delta,wantsMovement,dt));
        }
        void MoveBody(Vector3 delta)
        {
            Vector3 next=Root.position+delta;
            if (!terrain)
            {
                next.x=Mathf.Clamp(next.x,-6.65f,6.65f);
                next.z=Mathf.Clamp(next.z,-8.65f,8.65f);
            }
            var before=Root.position;
            body.Move(next-before);
            Vector3 horizontal = Root.position-before; horizontal.y=0;
            float travelled=horizontal.magnitude;
            walkingDistance+=travelled;
            movedSincePose+=horizontal;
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
            rodin.Pose(0,swing,guard,crouch,fall,moving,simulationDelta,localMovement);
        }
    }
}
