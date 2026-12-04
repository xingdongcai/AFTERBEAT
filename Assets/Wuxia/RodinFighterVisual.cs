using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    internal enum DuelAction { Idle, Walk, Light, Heavy, Thrust, Guard, Dodge, Hurt, Death, Parry, BossSlam }

    // The gameplay root supplies displacement. Humanoid clips only animate the model.
    internal sealed class RodinFighterVisual : MonoBehaviour
    {
        Animator animator;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] players;
        AnimationClip[] clips;
        AnimationCurve deathLift;
        float[] weights;
        Transform model, swordGrip, hips;
        Vector3 modelPosition;
        Quaternion modelRotation;
        Vector3 animationRootPosition, animationRootScale;
        Quaternion animationRootRotation;
        Quaternion swordGripRotation;
        DuelAction action;
        float animationClock, actionStarted, hurtUntil, parryUntil, locomotionPhase;
        float walkCycleDistance, lastWalkRate;
        AnimationLayerMixerPlayable bodyLayers;
        AnimationMixerPlayable stopMixer;
        AnimationClipPlayable stopTravel, stopNormal, stopMirrored;
        AvatarMask stopMask;
        bool stopActive, stopMirror, wantedWalking;
        float stopPhase, stopEntry, stopElapsed, stopWeight, stopDistance, stopDuration, stopTravelled, stopLandingPhase, stopLandingWeight, lastMoveSpeed;
        bool stopNeedsLanding;
        Vector3 stopDirection;
        Vector3[,] walkLeft, walkRight;
        Vector2[,] walkSoles;
        bool requested;
        DuelAction requestedAction;
        float requestedPhase;

        internal Transform SwordGrip => swordGrip;
        internal Transform ScabbardMount { get; private set; }
        internal Transform Hand => animator.GetBoneTransform(HumanBodyBones.RightHand);
        // On these Rodin avatars the source's low, planted shoe travels toward local +Z.
        // A fixed reverse sampling direction aligns it with forward world travel without
        // rotating the visible fighter, altering source curves, or reversing time mid-turn.
        internal float WalkingPhase => Mathf.Repeat(-locomotionPhase, 1);
        internal float WalkingWeight => weights[(int)DuelAction.Walk];
        internal float WalkingCycleDistance => walkCycleDistance;
        internal bool Stopping => stopActive;
        internal float StopPhase => stopPhase;
        internal float StopWeight => stopWeight;
        internal float StopLandingWeight => stopLandingWeight;
        internal float StopLandingPhase => stopLandingPhase;
        internal bool StopMirrored => stopMirror;

        internal void Initialize(GameObject prefab, Transform visual)
        {
            model = Instantiate(prefab, visual, false).transform;
            model.name = prefab.name + "_Rodin";
            animator = model.GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                throw new InvalidOperationException(prefab.name + " requires a valid Humanoid Avatar.");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            animationRootPosition = animator.transform.localPosition;
            animationRootRotation = animator.transform.localRotation;
            animationRootScale = animator.transform.localScale;
            // Rodin's mesh pivot is centered. Humanoid motion already measures its body from ground.
            // Keep the bind-pose correction prefab for previews, and cancel its origin height for motion.
            float pivotHeight = animator.transform.position.y - visual.position.y;
            model.position -= Vector3.up * pivotHeight;
            modelPosition = model.localPosition;
            modelRotation = model.localRotation;
            int actionCount = Enum.GetValues(typeof(DuelAction)).Length;
            clips = new AnimationClip[actionCount];
            players = new AnimationClipPlayable[actionCount];
            weights = new float[actionCount];
            graph = PlayableGraph.Create(name + " sword animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            var output = AnimationPlayableOutput.Create(graph, "Humanoid", animator);
            output.SetSourcePlayable(mixer);
            foreach (DuelAction kind in Enum.GetValues(typeof(DuelAction)))
            {
                int index = (int)kind;
                clips[index] = Resources.Load<AnimationClip>("Wuxia/Rodin/Animations/" + kind);
                if (!clips[index] || !clips[index].isHumanMotion)
                    throw new InvalidOperationException("Missing Humanoid duel animation " + kind);
                players[index] = AnimationClipPlayable.Create(graph, clips[index]);
                players[index].SetApplyFootIK(true);
                players[index].SetSpeed(0);
                graph.Connect(players[index], 0, mixer, index);
            }
            // Humanoid root travel is stored in avatar units. Retarget it to this fighter's
            // measured avatar scale, rather than using the catalog's differently sized model.
            var walk = clips[(int)DuelAction.Walk];
            var travel = walk.averageSpeed; travel.y = 0;
            walkCycleDistance = travel.magnitude * walk.length * animator.humanScale * Mathf.Abs(animator.transform.lossyScale.y);
            if (walkCycleDistance < .5f || walkCycleDistance > 3)
                throw new InvalidOperationException("Rodin Walking requires extracted planar root motion, not translation baked into bones.");
            var mirroredWalk = Resources.Load<AnimationClip>("Wuxia/Rodin/Animations/WalkMirror");
            if (!mirroredWalk || !mirroredWalk.isHumanMotion)
                throw new InvalidOperationException("Prepare Rodin Animations must export the original Walking mirror.");
            stopTravel = AnimationClipPlayable.Create(graph, walk);
            stopNormal = AnimationClipPlayable.Create(graph, walk);
            stopMirrored = AnimationClipPlayable.Create(graph, mirroredWalk);
            stopTravel.SetSpeed(0); stopNormal.SetSpeed(0); stopMirrored.SetSpeed(0);
            stopTravel.SetApplyFootIK(true); stopNormal.SetApplyFootIK(true); stopMirrored.SetApplyFootIK(true);
            stopMixer = AnimationMixerPlayable.Create(graph, 3);
            graph.Connect(stopTravel, 0, stopMixer, 0);
            graph.Connect(stopNormal, 0, stopMixer, 1); graph.Connect(stopMirrored, 0, stopMixer, 2);
            stopMixer.SetInputWeight(0, 1);
            bodyLayers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(mixer, 0, bodyLayers, 0); graph.Connect(stopMixer, 0, bodyLayers, 1);
            bodyLayers.SetInputWeight(0, 1);
            stopMask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) stopMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            stopMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, true);
            stopMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, true);
            stopMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, true);
            stopMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, true);
            stopMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, true);
            bodyLayers.SetLayerMaskFromAvatarMask(1, stopMask);
            output.SetSourcePlayable(bodyLayers);
            weights[0] = 1;
            mixer.SetInputWeight(0, 1);
            graph.Play();
            // At the imported rest pose, the blade extends forward from the hand.
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            swordGrip = new GameObject("SwordGrip").transform;
            swordGrip.SetParent(hand, false);
            var inheritedScale = hand.lossyScale;
            swordGrip.localScale = new Vector3(1 / inheritedScale.x, 1 / inheritedScale.y, 1 / inheritedScale.z);
            var fingers = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (!fingers) fingers = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            swordGrip.position = TrySkinBoneCenter(hand, out var palm)
                ? palm : fingers ? Vector3.Lerp(hand.position, fingers.position, .7f) : hand.position;
            var indexKnuckle = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var littleKnuckle = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            if (indexKnuckle && littleKnuckle && fingers)
            {
                Vector3 indexPosition = TrySkinBoneCenter(indexKnuckle, out var indexCenter) ? indexCenter : indexKnuckle.position;
                Vector3 littlePosition = TrySkinBoneCenter(littleKnuckle, out var littleCenter) ? littleCenter : littleKnuckle.position;
                Vector3 bladeDirection = (indexPosition - littlePosition).normalized;
                Vector3 fingerDirection = ((indexPosition + littlePosition) * .5f - swordGrip.position).normalized;
                Vector3 palmNormal = Vector3.Cross(fingerDirection, bladeDirection).normalized;
                swordGrip.rotation = Quaternion.LookRotation(palmNormal, bladeDirection);
            }
            else swordGrip.rotation = model.rotation * Quaternion.Euler(90, 0, 0);
            swordGripRotation = swordGrip.localRotation;
            ScabbardMount = new GameObject("ScabbardMount").transform;
            ScabbardMount.SetParent(hips, false);
            ScabbardMount.position = hips.position + model.rotation * new Vector3(.19f, -.06f, -.035f);
            ScabbardMount.rotation = model.rotation * Quaternion.Euler(0, 0, -20);
            var hipScale = hips.lossyScale;
            ScabbardMount.localScale = new Vector3(1 / hipScale.x, 1 / hipScale.y, 1 / hipScale.z);
            var sword = Resources.Load<GameObject>("Wuxia/Rodin/Sword/Sword");
            if (sword) Instantiate(sword, swordGrip, false);
            ResetPose();
            CalibrateSoles(visual);
            CalibrateDeathGrounding(visual);
            CacheOriginalFootPoses();
        }

        void RestoreMotionRoot()
        {
            model.localPosition = modelPosition; model.localRotation = modelRotation;
            animator.transform.localPosition = animationRootPosition;
            animator.transform.localRotation = animationRootRotation;
            animator.transform.localScale = animationRootScale;
        }

        void CacheOriginalFootPoses()
        {
            var left = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var right = animator.GetBoneTransform(HumanBodyBones.RightToes);
            var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            var selected = new byte[skins.Length][];
            for (int k = 0; k < skins.Length; k++)
            {
                var skin = skins[k]; var bones = skin.bones; var vertexWeights = skin.sharedMesh.boneWeights;
                selected[k] = new byte[vertexWeights.Length];
                for (int v = 0; v < vertexWeights.Length; v++)
                {
                    var w = vertexWeights[v]; float l = 0, r = 0;
                    void Add(int index, float amount)
                    {
                        var bone = bones[index]; if (!bone) return;
                        if (bone == leftFoot || bone.IsChildOf(leftFoot)) l += amount;
                        if (bone == rightFoot || bone.IsChildOf(rightFoot)) r += amount;
                    }
                    Add(w.boneIndex0,w.weight0); Add(w.boneIndex1,w.weight1); Add(w.boneIndex2,w.weight2); Add(w.boneIndex3,w.weight3);
                    selected[k][v] = l >= .5f ? (byte)1 : r >= .5f ? (byte)2 : (byte)0;
                }
            }
            walkLeft = new Vector3[2,120]; walkRight = new Vector3[2,120]; walkSoles = new Vector2[2,120];
            var baked = new Mesh(); bodyLayers.SetInputWeight(1,1);
            for (int side=0;side<2;side++) for (int i=0;i<120;i++)
            {
                float time=i/120f*clips[(int)DuelAction.Walk].length;
                stopNormal.SetTime(time); stopMirrored.SetTime(time);
                stopMixer.SetInputWeight(0,0); stopMixer.SetInputWeight(1,side==0?1:0); stopMixer.SetInputWeight(2,side);
                graph.Evaluate(0); RestoreMotionRoot();
                walkLeft[side,i]=transform.InverseTransformPoint(left.position);
                walkRight[side,i]=transform.InverseTransformPoint(right.position);
                var sole=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                for(int k=0;k<skins.Length;k++)
                {
                    var skin=skins[k]; skin.BakeMesh(baked,false); var vertices=baked.vertices;
                    for(int v=0;v<vertices.Length;v++)
                    {
                        byte foot=selected[k][v]; if(foot==0) continue;
                        float y=(skin.transform.position+skin.transform.rotation*vertices[v]).y-transform.position.y;
                        if(foot==1) sole.x=Mathf.Min(sole.x,y); else sole.y=Mathf.Min(sole.y,y);
                    }
                }
                walkSoles[side,i]=sole;
            }
            if(Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            Debug.Log($"RODIN WALK MIRROR CHECK {name} phase=.608333 normalL={walkLeft[0,73]:F4} normalR={walkRight[0,73]:F4} mirrorL={walkLeft[1,73]:F4} mirrorR={walkRight[1,73]:F4} normalSoles={walkSoles[0,73]:F4} mirrorSoles={walkSoles[1,73]:F4}");
            for(int side=0;side<2;side++)
            {
                int closest=0; float lowest=float.PositiveInfinity;
                for(int i=0;i<120;i++) if(Mathf.Max(walkSoles[side,i].x,walkSoles[side,i].y)<lowest)
                {lowest=Mathf.Max(walkSoles[side,i].x,walkSoles[side,i].y);closest=i;}
                Debug.Log($"RODIN WALK SOLE MIN {name} mirror={side==1} phase={closest/120f:F6} soles={walkSoles[side,closest]:F6}");
            }
            ResetPose();
        }

        internal void CancelStop()
        {
            stopActive=wantedWalking=false; stopWeight=stopElapsed=stopLandingWeight=0;
            if(bodyLayers.IsValid()) bodyLayers.SetInputWeight(1,0);
        }

        internal Vector3 ResolveLocomotionMove(Vector3 requestedDelta,bool wantsMovement,float dt)
        {
            if(wantsMovement)
            {
                if(stopActive)
                {
                    // Restart from the visible original pose, matching only once.
                    var l=transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftToes).position);
                    var r=transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightToes).position);
                    int closest=0; float best=float.PositiveInfinity;
                    for(int i=0;i<120;i++)
                    {
                        float error=(walkLeft[0,i]-l).sqrMagnitude+(walkRight[0,i]-r).sqrMagnitude;
                        if(error<best){best=error;closest=i;}
                    }
                    locomotionPhase=-closest/120f;
                }
                stopActive=false; wantedWalking=true;
                lastMoveSpeed=requestedDelta.magnitude/Mathf.Max(dt,.00001f);
                stopWeight=Mathf.MoveTowards(stopWeight,0,dt/.12f);
                return requestedDelta;
            }
            if(wantedWalking&&!stopActive)
            {
                wantedWalking=false; stopActive=true; stopElapsed=stopTravelled=stopLandingWeight=0;
                stopEntry=stopPhase=WalkingPhase; stopMirror=false; stopNeedsLanding=false;
                stopDirection=requestedDelta.sqrMagnitude>.0000001f?requestedDelta.normalized:transform.forward;
                float speed=Mathf.Clamp(lastMoveSpeed,.05f,1.8f);
                float maxDistance=Mathf.Min(.27f,speed*.15f), minDistance=0;
                stopDistance=Mathf.Min(maxDistance,speed*.10f);
                float best=float.PositiveInfinity;
                // Search only the reachable original forward-playback interval. No waiting
                // for a whole cycle: the control root stops within .30 seconds / .27 metres.
                for(int i=0;i<=32;i++)
                {
                    float distance=Mathf.Lerp(minDistance,maxDistance,i/32f);
                    float phase=Mathf.Repeat(stopEntry-distance/walkCycleDistance,1);
                    int index=Mathf.RoundToInt(phase*120)%120; var sole=walkSoles[0,index];
                    if(Mathf.Max(sole.x,sole.y)>.035f) continue;
                    float score=Mathf.Max(sole.x,sole.y)+distance*.04f;
                    if(score<best){best=score;stopDistance=distance;}
                }
                stopNeedsLanding=float.IsPositiveInfinity(best);
                stopDuration=Mathf.Clamp(2*stopDistance/speed,.04f,.30f);
                float endPhase=Mathf.Repeat(stopEntry-stopDistance/walkCycleDistance,1);
                stopLandingPhase=endPhase;
                stopWeight=weights[(int)DuelAction.Walk];
                if(stopNeedsLanding)
                {
                    int end=Mathf.RoundToInt(endPhase*120)%120; best=float.PositiveInfinity;
                    for(int side=0;side<2;side++) for(int i=0;i<120;i++)
                    {
                        // The mirrored avatar's shoe sole is ~3cm above the plane at this
                        // matching stance. Do not reject it for 5mm and swap the legs' stride.
                        var sole=walkSoles[side,i]; if(Mathf.Max(sole.x,sole.y)>.04f) continue;
                        float error=(walkLeft[side,i]-walkLeft[0,end]).sqrMagnitude+(walkRight[side,i]-walkRight[0,end]).sqrMagnitude+
                            .1f*sole.sqrMagnitude;
                        if(error<best){best=error;stopMirror=side==1;stopLandingPhase=i/120f;}
                    }
                    if(float.IsPositiveInfinity(best)) throw new InvalidOperationException("Original Walking has no measured low-shoe stance for this avatar.");
                }
            }
            if(!stopActive) return requestedDelta;
            float before=stopTravelled;
            stopElapsed=Mathf.Min(stopDuration,stopElapsed+dt);
            float u=stopElapsed/stopDuration;
            stopTravelled=stopDistance*(2*u-u*u);
            stopPhase=Mathf.Repeat(stopEntry-stopTravelled/walkCycleDistance,1);
            stopWeight=Mathf.MoveTowards(stopWeight,1,dt/.08f);
            // When a landing lies outside the control budget, use a short standard blend
            // into the nearest grounded original/mirrored Walk pose instead of hanging a foot.
            // This preserves input response but can retain measurable retargeting foot slide.
            stopLandingWeight=stopNeedsLanding?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,u)):0;
            return stopDirection*(stopTravelled-before);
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

        void CalibrateSoles(Transform visual)
        {
            float bottom = BakedBottom();
            float correction = visual.position.y - bottom;
            if (float.IsInfinity(bottom) || Mathf.Abs(correction) > .35f)
                throw new InvalidOperationException("Rodin Humanoid has an invalid motion origin: " + correction);
            modelPosition += visual.InverseTransformVector(Vector3.up * correction);
            model.localPosition = modelPosition;
        }

        float BakedBottom()
        {
            // The project already bakes Rodin FBX unit scale into these vertices.
            float bottom = float.PositiveInfinity;
            var baked = new Mesh();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, false);
                foreach (var vertex in baked.vertices)
                    bottom = Mathf.Min(bottom, (skin.transform.position + skin.transform.rotation * vertex).y);
            }
            if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            return bottom;
        }

        void CalibrateDeathGrounding(Transform visual)
        {
            var keys = new Keyframe[11];
            for (int i = 0; i < keys.Length; i++)
            {
                float phase = i / 10f;
                SamplePose(DuelAction.Death, phase);
                keys[i] = new Keyframe(phase, Mathf.Max(0, visual.position.y - BakedBottom()));
            }
            deathLift = new AnimationCurve(keys);
            ResetPose();
        }

        internal void SetAction(DuelAction kind, float phase)
        {
            CancelStop();
            requested = true;
            requestedAction = kind;
            requestedPhase = MapAttackPhase(kind, Mathf.Clamp01(phase));
        }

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

        internal void Parry() { CancelStop(); parryUntil = animationClock + .20f; }

        internal void Flinch() { CancelStop(); hurtUntil = animationClock + .22f; }

        internal void ResetPose()
        {
            CancelStop();
            requested = false;
            hurtUntil = parryUntil = 0;
            animationClock = actionStarted = locomotionPhase = 0;
            lastWalkRate = 1 / clips[(int)DuelAction.Walk].length;
            action = DuelAction.Idle;
            for (int i = 0; i < weights.Length; i++) weights[i] = i == 0 ? 1 : 0;
            Pose(0, 0, 0, 0, 0, false, 0);
        }

        internal void Pose(float stride, float swing, float guard, float crouch, float fall, bool moving = false, float simulationDelta = -1, Vector3 movementDelta = default)
        {
            float delta = simulationDelta >= 0 ? simulationDelta : Time.deltaTime;
            animationClock += delta;
            if (requested || guard > .5f || crouch > .5f || fall > .5f || hurtUntil > animationClock || parryUntil > animationClock) CancelStop();
            DuelAction next = requested ? requestedAction : DuelAction.Idle;
            if (!requested && moving && !stopActive) next = DuelAction.Walk;
            if (guard > .5f) next = DuelAction.Guard;
            if (crouch > .5f) next = DuelAction.Dodge;
            if (parryUntil > animationClock) next = DuelAction.Parry;
            if (hurtUntil > animationClock) next = DuelAction.Hurt;
            if (fall > .5f) next = DuelAction.Death;
            bool locomotionTransition = (action == DuelAction.Idle || action == DuelAction.Walk) &&
                (next == DuelAction.Idle || next == DuelAction.Walk);
            if (next != action) { action = next; actionStarted = animationClock; }
            float elapsed = animationClock - actionStarted;
            float phase = requested && next == requestedAction ? requestedPhase : elapsed / clips[(int)next].length;
            bool looping = next == DuelAction.Idle || next == DuelAction.Walk || next == DuelAction.Guard;
            phase = looping ? Mathf.Repeat(phase, 1) : Mathf.Clamp01(phase);
            if (next == DuelAction.Walk)
            {
                // The gameplay root turns toward its walking direction. Accumulate distance
                // continuously instead of changing playback direction when local Z crosses zero.
                float advance = movementDelta.magnitude / walkCycleDistance;
                locomotionPhase += advance;
                if (delta > .00001f) lastWalkRate = advance / delta;
                phase = WalkingPhase;
            }
            else if (weights[(int)DuelAction.Walk] > .001f)
                locomotionPhase += lastWalkRate * delta;
            if (stopActive) locomotionPhase=-stopPhase;
            if (next == DuelAction.Parry) phase = Mathf.Clamp01(elapsed / .20f);
            if (next == DuelAction.Dodge) phase = Mathf.Clamp01(elapsed / .37f);
            // Crossfade from moving samples, not a frozen outgoing walk or an idle restarted
            // at frame zero. Both loops retain continuous time across a start or stop.
            players[(int)DuelAction.Idle].SetTime(Mathf.Repeat(animationClock, clips[(int)DuelAction.Idle].length));
            players[(int)DuelAction.Walk].SetTime(WalkingPhase * clips[(int)DuelAction.Walk].length);
            if (next != DuelAction.Idle && next != DuelAction.Walk)
                players[(int)next].SetTime(phase * clips[(int)next].length);
            float blend = 1 - Mathf.Exp(-delta * (locomotionTransition ? 12 : 28));
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Mathf.Lerp(weights[i], i == (int)next ? 1 : 0, blend);
                mixer.SetInputWeight(i, weights[i]);
            }
            if (bodyLayers.IsValid())
            {
                float length=clips[(int)DuelAction.Walk].length;
                stopTravel.SetTime(stopPhase*length);
                stopNormal.SetTime(stopLandingPhase*length); stopMirrored.SetTime(stopLandingPhase*length);
                stopMixer.SetInputWeight(0,1-stopLandingWeight);
                stopMixer.SetInputWeight(1,stopMirror?0:stopLandingWeight);
                stopMixer.SetInputWeight(2,stopMirror?stopLandingWeight:0);
                bodyLayers.SetInputWeight(1, stopWeight);
            }
            graph.Evaluate(0);
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
            animator.transform.localPosition = animationRootPosition;
            animator.transform.localRotation = animationRootRotation;
            animator.transform.localScale = animationRootScale;
            ApplySourceGrip(next);
            if (next == DuelAction.Death && deathLift != null)
                model.position += Vector3.up * deathLift.Evaluate(phase) * weights[(int)DuelAction.Death];
            requested = false;
        }

        internal void SamplePose(DuelAction kind, float phase)
        {
            for (int i = 0; i < players.Length; i++)
            {
                players[i].SetTime(Mathf.Clamp01(phase) * clips[i].length);
                mixer.SetInputWeight(i, i == (int)kind ? 1 : 0);
            }
            graph.Evaluate(0);
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
            animator.transform.localPosition = animationRootPosition;
            animator.transform.localRotation = animationRootRotation;
            animator.transform.localScale = animationRootScale;
            ApplySourceGrip(kind);
            if (kind == DuelAction.Death && deathLift != null)
                model.position += Vector3.up * deathLift.Evaluate(phase);
        }

        void ApplySourceGrip(DuelAction kind)
        {
            // One fixed weapon mounting for the original Quaternius Sword_Regular_C source.
            // This never changes hand/arm poses or source curves; other sources keep their existing grip.
            swordGrip.localRotation = swordGripRotation * (kind == DuelAction.BossSlam
                ? Quaternion.Euler(0, 0, -45) : Quaternion.identity);
        }

#if UNITY_EDITOR
        internal void SetReviewClip(DuelAction kind, AnimationClip clip)
        {
            int index = (int)kind;
            graph.Disconnect(mixer, index);
            graph.DestroyPlayable(players[index]);
            clips[index] = clip;
            players[index] = AnimationClipPlayable.Create(graph, clip);
            players[index].SetApplyFootIK(true);
            players[index].SetSpeed(0);
            graph.Connect(players[index], 0, mixer, index);
        }
#endif

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (stopMask) { if (Application.isPlaying) Destroy(stopMask); else DestroyImmediate(stopMask); }
        }
    }
}
