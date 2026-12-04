using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    internal enum DuelAction { Idle, Walk, Light, Heavy, Thrust, Guard, Dodge, Hurt, Death, Parry, BossSlam, Run }

    // One original Rodin model and Generic skeleton. Locomotion reads its own complete
    // in-place clips in forward time; the collision controller supplies translation.
    internal sealed class RodinFighterVisual : MonoBehaviour
    {
        RodinNativeAnimationSet native;
        Animator animator;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] players;
        AnimationClip[] clips;
        float[] weights;
        Transform model, swordGrip, hips;
        Quaternion swordGripRotation;
        DuelAction action, requestedAction;
        float animationClock, actionStarted, hurtUntil, parryUntil, requestedPhase;
        bool requested, locomotionEvaluated;

        internal Transform SwordGrip => swordGrip;
        internal Transform ScabbardMount { get; private set; }
        internal Transform Hand => FindBone("RightHand");
        internal float WalkingPhase => Mathf.Repeat((float)players[(int)DuelAction.Walk].GetTime()/clips[(int)DuelAction.Walk].length,1);
        internal float WalkingWeight => weights[(int)DuelAction.Walk]+weights[(int)DuelAction.Run];
        internal float WalkingCycleDistance => native.naturalWalkSpeed*clips[(int)DuelAction.Walk].length;
        internal float NaturalWalkSpeed => native.naturalWalkSpeed;
        internal float NaturalRunSpeed => native.naturalRunSpeed;
        internal Animator NativeAnimator => animator;
        internal DuelAction CurrentAction => action;
        internal float RunWeight => weights[(int)DuelAction.Run];
        internal float SourcePhase => Mathf.Repeat((float)players[(int)action].GetTime()/clips[(int)action].length,1);
        internal Vector3 LastNativeDelta { get; private set; }
        internal Transform FindBone(string boneName)
        {
            foreach(var bone in model.GetComponentsInChildren<Transform>())
                if(bone.name==boneName || bone.name.EndsWith(":"+boneName,StringComparison.Ordinal)) return bone;
            return null;
        }

        internal Transform Bone(HumanBodyBones kind)
        {
            string name=kind switch
            {
                HumanBodyBones.LeftToes=>"LeftToeBase", HumanBodyBones.RightToes=>"RightToeBase",
                HumanBodyBones.LeftUpperArm=>"LeftArm", HumanBodyBones.RightUpperArm=>"RightArm",
                HumanBodyBones.LeftLowerArm=>"LeftForeArm", HumanBodyBones.RightLowerArm=>"RightForeArm",
                HumanBodyBones.LeftUpperLeg=>"LeftUpLeg", HumanBodyBones.RightUpperLeg=>"RightUpLeg",
                HumanBodyBones.LeftLowerLeg=>"LeftLeg", HumanBodyBones.RightLowerLeg=>"RightLeg",
                HumanBodyBones.RightIndexProximal=>"RightHandIndex1",
                HumanBodyBones.RightMiddleProximal=>"RightHandMiddle1",
                HumanBodyBones.RightLittleProximal=>"RightHandPinky1",
                _=>kind.ToString()
            };
            return FindBone(name) ?? FindBone(kind.ToString());
        }

        internal void Initialize(GameObject prefab,Transform visual)
        {
            string role=prefab.name.Contains("Boss")?"Boss":"Hero";
            native=Resources.Load<RodinNativeAnimationSet>("Wuxia/Rodin/"+role+"/NativeSet");
            if(!native || !native.model) throw new InvalidOperationException("Prepare same-model Rodin NativeSet for "+role);
            model=Instantiate(native.model,visual,false).transform; model.name=role+"_RodinNative";
            animator=model.GetComponentInChildren<Animator>();
            if(!animator || !animator.avatar || !animator.avatar.isValid || animator.avatar.isHuman)
                throw new InvalidOperationException(role+" must use its original Generic Rodin rig, not Humanoid locomotion.");
            if(!native.nativeInPlace) throw new InvalidOperationException(role+" requires Rodin's original in-place export.");
            animator.applyRootMotion=false; animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController=null; hips=FindBone("Hips");
            clips=native.clips;
            int count=Enum.GetValues(typeof(DuelAction)).Length;
            if(clips==null || clips.Length!=count) throw new InvalidOperationException(role+" native animation set is incomplete.");
            weights=new float[count]; players=new AnimationClipPlayable[count];
            graph=PlayableGraph.Create(name+" native Rodin animation"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,count);
            AnimationPlayableOutput.Create(graph,"Original Rodin skeleton",animator).SetSourcePlayable(mixer);
            for(int i=0;i<count;i++)
            {
                if(!clips[i] || clips[i].isHumanMotion) throw new InvalidOperationException(role+" requires a Generic native clip: "+(DuelAction)i);
                players[i]=AnimationClipPlayable.Create(graph,clips[i]); players[i].SetSpeed(0);
                players[i].SetApplyFootIK(false); players[i].SetApplyPlayableIK(false);
                graph.Connect(players[i],0,mixer,i);
            }
            weights[0]=1; mixer.SetInputWeight(0,1); graph.Play(); graph.Evaluate(0);
            var hand=Hand;
            if(!hand) throw new InvalidOperationException(role+" native rig has no RightHand.");
            swordGrip=new GameObject("SwordGrip").transform; swordGrip.SetParent(hand,false);
            var scale=hand.lossyScale; swordGrip.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
            swordGrip.position=TrySkinBoneCenter(hand,out var palm)?palm:hand.position;
            var index=Bone(HumanBodyBones.RightIndexProximal); var little=Bone(HumanBodyBones.RightLittleProximal);
            if(index && little)
            {
                Vector3 ip=TrySkinBoneCenter(index,out var ic)?ic:index.position;
                Vector3 lp=TrySkinBoneCenter(little,out var lc)?lc:little.position;
                var blade=(ip-lp).normalized; var fingers=((ip+lp)*.5f-swordGrip.position).normalized;
                swordGrip.rotation=Quaternion.LookRotation(Vector3.Cross(fingers,blade).normalized,blade);
            }
            else swordGrip.rotation=visual.rotation*Quaternion.Euler(90,0,0);
            swordGripRotation=swordGrip.localRotation;
            ScabbardMount=new GameObject("ScabbardMount").transform; ScabbardMount.SetParent(hips,false);
            ScabbardMount.position=hips.position+visual.rotation*new Vector3(.19f,-.06f,-.035f);
            ScabbardMount.rotation=visual.rotation*Quaternion.Euler(0,0,-20);
            var hs=hips.lossyScale; ScabbardMount.localScale=new Vector3(1/hs.x,1/hs.y,1/hs.z);
            var sword=Resources.Load<GameObject>("Wuxia/Rodin/Sword/Sword"); if(sword) Instantiate(sword,swordGrip,false);
            ResetPose();
        }

        internal Vector3 ResolveLocomotionMove(Vector3 requestedDelta,bool wantsMovement,float dt)
        {
            // A live combat reaction is evaluated once by Pose below. Preserve the
            // controller's allowed displacement without advancing two animation clocks.
            if(requested || hurtUntil>animationClock || parryUntil>animationClock)
            { locomotionEvaluated=false; LastNativeDelta=Vector3.zero; return requestedDelta; }
            float speed=requestedDelta.magnitude/Mathf.Max(dt,.00001f);
            DuelAction next=speed<.025f?DuelAction.Idle:speed>native.naturalWalkSpeed*1.15f?DuelAction.Run:DuelAction.Walk;
            EvaluateLocomotion(next,speed,dt);
            locomotionEvaluated=true;
            LastNativeDelta=Vector3.zero;
            return next == DuelAction.Idle ? Vector3.zero : requestedDelta;
        }

        void EvaluateLocomotion(DuelAction next,float speed,float dt)
        {
            animationClock+=dt;
            if(next!=action){action=next;actionStarted=animationClock;}
            float walkRate=speed/Mathf.Max(.01f,native.naturalWalkSpeed);
            float runRate=speed/Mathf.Max(.01f,native.naturalRunSpeed);
            players[(int)DuelAction.Idle].SetSpeed(1);
            players[(int)DuelAction.Walk].SetSpeed(next==DuelAction.Idle?1:Mathf.Max(0,walkRate));
            players[(int)DuelAction.Run].SetSpeed(next==DuelAction.Idle?1:Mathf.Max(0,runRate));
            Blend(next,dt,18); graph.Evaluate(dt); ApplySourceGrip(next);
        }

        void Blend(DuelAction next,float dt,float rate)
        {
            float blend=1-Mathf.Exp(-Mathf.Max(0,dt)*rate);
            for(int i=0;i<weights.Length;i++)
            { weights[i]=Mathf.Lerp(weights[i],i==(int)next?1:0,blend); mixer.SetInputWeight(i,weights[i]); }
        }

        internal void SetAction(DuelAction kind,float phase)
        { requested=true;requestedAction=kind;requestedPhase=MapAttackPhase(kind,Mathf.Clamp01(phase));locomotionEvaluated=false; }
        internal static float MapAttackPhase(DuelAction kind, float gameplayPhase)
        {
            // Source contacts measured from the Rodin hand-mounted sword trajectory.
            float contact = kind switch
            {
                DuelAction.Light => .20f,
                DuelAction.Heavy => .47f,
                DuelAction.Thrust => .2f,
                DuelAction.BossSlam => .65f,
                _ => .48f
            };
            return gameplayPhase <= .48f
                ? gameplayPhase / .48f * contact
                : Mathf.Lerp(contact, 1, (gameplayPhase - .48f) / .52f);
        }


        internal void Parry(){parryUntil=animationClock+.20f;locomotionEvaluated=false;}
        internal void Flinch(){hurtUntil=animationClock+.22f;locomotionEvaluated=false;}
        internal void InvalidateLocomotion(){locomotionEvaluated=false;}
        internal void ResetPose()
        {
            requested=locomotionEvaluated=false; animationClock=actionStarted=hurtUntil=parryUntil=0;action=DuelAction.Idle;
            for(int i=0;i<players.Length;i++){players[i].SetTime(0);players[i].SetSpeed(0);weights[i]=i==0?1:0;mixer.SetInputWeight(i,weights[i]);}
            graph.Evaluate(0);ApplySourceGrip(DuelAction.Idle);
        }

        internal void Pose(float stride,float swing,float guard,float crouch,float fall,bool moving=false,float simulationDelta=-1,Vector3 movementDelta=default)
        {
            float dt=simulationDelta>=0?simulationDelta:Time.deltaTime;
            bool special=requested || guard>.5f || crouch>.5f || fall>.5f || hurtUntil>animationClock || parryUntil>animationClock;
            if(locomotionEvaluated&&!special){locomotionEvaluated=false;return;}
            locomotionEvaluated=false;
            if(!special)
            {
                float speed=movementDelta.magnitude/Mathf.Max(dt,.00001f);
                EvaluateLocomotion(moving?DuelAction.Walk:DuelAction.Idle,speed,dt);return;
            }
            animationClock+=dt;
            DuelAction next=requested?requestedAction:DuelAction.Idle;
            if(guard>.5f)next=DuelAction.Guard; if(crouch>.5f)next=DuelAction.Dodge;
            if(parryUntil>animationClock)next=DuelAction.Parry; if(hurtUntil>animationClock)next=DuelAction.Hurt;
            if(fall>.5f)next=DuelAction.Death;
            if(next!=action){action=next;actionStarted=animationClock;}
            float elapsed=animationClock-actionStarted;
            float phase=requested&&next==requestedAction?requestedPhase:elapsed/clips[(int)next].length;
            if(next==DuelAction.Parry)phase=elapsed/.20f; if(next==DuelAction.Dodge)phase=elapsed/.37f;
            phase=next==DuelAction.Guard?Mathf.Repeat(phase,1):Mathf.Clamp01(phase);
            for(int i=0;i<players.Length;i++)players[i].SetSpeed(0);
            players[(int)next].SetTime(phase*clips[(int)next].length);
            Blend(next,dt,28);graph.Evaluate(0);ApplySourceGrip(next);requested=false;
        }

        internal void SamplePose(DuelAction kind,float phase)
        {
            for(int i=0;i<players.Length;i++){players[i].SetSpeed(0);players[i].SetTime(Mathf.Clamp01(phase)*clips[i].length);mixer.SetInputWeight(i,i==(int)kind?1:0);}
            graph.Evaluate(0);ApplySourceGrip(kind);
        }

        void ApplySourceGrip(DuelAction kind)
        {
            if(swordGrip)swordGrip.localRotation=swordGripRotation*(kind==DuelAction.BossSlam?Quaternion.Euler(0,0,-45):Quaternion.identity);
        }

        bool TrySkinBoneCenter(Transform bone, out Vector3 center)
        {
            center = Vector3.zero;
            float totalWeight = 0;
            var baked = new Mesh();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int boneIndex = Array.IndexOf(skin.bones, bone);
                if (boneIndex < 0) continue;
                skin.BakeMesh(baked, false);
                var vertices = baked.vertices;
                var boneWeights = skin.sharedMesh.boneWeights;
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight weights = boneWeights[i];
                    float weight = 0;
                    if (weights.boneIndex0 == boneIndex) weight += weights.weight0;
                    if (weights.boneIndex1 == boneIndex) weight += weights.weight1;
                    if (weights.boneIndex2 == boneIndex) weight += weights.weight2;
                    if (weights.boneIndex3 == boneIndex) weight += weights.weight3;
                    if (weight < .55f) continue;
                    center += (skin.transform.position + skin.transform.rotation * vertices[i]) * weight;
                    totalWeight += weight;
                }
            }
            if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            if (totalWeight < 2) return false;
            center /= totalWeight;
            return true;
        }


        float BakedBottom()
        {
            float bottom=float.PositiveInfinity;var baked=new Mesh();
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {skin.BakeMesh(baked,false);foreach(var vertex in baked.vertices)bottom=Mathf.Min(bottom,(skin.transform.position+skin.transform.rotation*vertex).y);}
            if(Application.isPlaying)Destroy(baked);else DestroyImmediate(baked);return bottom;
        }
#if UNITY_EDITOR
        internal void SetReviewClip(DuelAction kind,AnimationClip clip)
        {
            int i=(int)kind;graph.Disconnect(mixer,i);graph.DestroyPlayable(players[i]);clips[i]=clip;
            players[i]=AnimationClipPlayable.Create(graph,clip);players[i].SetSpeed(0);players[i].SetApplyFootIK(false);
            graph.Connect(players[i],0,mixer,i);
        }
#endif
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
