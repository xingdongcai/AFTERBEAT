using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    internal enum DuelAction { Idle, Walk, Light, Heavy, Thrust, Guard, Dodge, Hurt, Death, Parry }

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
        Transform model, swordGrip, hips, spine;
        Vector3 modelPosition;
        Quaternion modelRotation;
        Vector3 animationRootPosition, animationRootScale;
        Quaternion animationRootRotation;
        DuelAction action;
        float animationClock, actionStarted, hurtUntil, parryUntil, locomotionPhase, lowerBodyYaw;
        bool requested;
        DuelAction requestedAction;
        float requestedPhase;

        internal Transform SwordGrip => swordGrip;
        internal Transform ScabbardMount { get; private set; }
        internal Transform Hand => animator.GetBoneTransform(HumanBodyBones.RightHand);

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
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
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
                _ => .48f
            };
            return gameplayPhase <= .48f
                ? gameplayPhase / .48f * contact
                : Mathf.Lerp(contact, 1, (gameplayPhase - .48f) / .52f);
        }

        internal void Parry() { parryUntil = animationClock + .20f; }

        internal void Flinch() { hurtUntil = animationClock + .22f; }

        internal void ResetPose()
        {
            requested = false;
            hurtUntil = parryUntil = 0;
            animationClock = actionStarted = locomotionPhase = lowerBodyYaw = 0;
            action = DuelAction.Idle;
            for (int i = 0; i < weights.Length; i++) weights[i] = i == 0 ? 1 : 0;
            Pose(0, 0, 0, 0, 0, false, 0);
        }

        internal void Pose(float stride, float swing, float guard, float crouch, float fall, bool moving = false, float simulationDelta = -1, Vector3 movementDelta = default)
        {
            float delta = simulationDelta >= 0 ? simulationDelta : Time.deltaTime;
            animationClock += delta;
            DuelAction next = requested ? requestedAction : DuelAction.Idle;
            if (!requested && moving) next = DuelAction.Walk;
            if (guard > .5f) next = DuelAction.Guard;
            if (crouch > .5f) next = DuelAction.Dodge;
            if (parryUntil > animationClock) next = DuelAction.Parry;
            if (hurtUntil > animationClock) next = DuelAction.Hurt;
            if (fall > .5f) next = DuelAction.Death;
            if (next != action) { action = next; actionStarted = animationClock; }
            float elapsed = animationClock - actionStarted;
            float phase = requested && next == requestedAction ? requestedPhase : elapsed / clips[(int)next].length;
            bool looping = next == DuelAction.Idle || next == DuelAction.Walk || next == DuelAction.Guard;
            phase = looping ? Mathf.Repeat(phase, 1) : Mathf.Clamp01(phase);
            if (next == DuelAction.Walk)
            {
                bool backward = movementDelta.z < -Mathf.Abs(movementDelta.x) * .35f;
                locomotionPhase += movementDelta.magnitude / (3.35f * clips[(int)DuelAction.Walk].length) * (backward ? -1 : 1);
                phase = Mathf.Repeat(locomotionPhase, 1);
                Vector3 strideDirection = backward ? -movementDelta : movementDelta;
                float yaw = Mathf.Atan2(strideDirection.x, strideDirection.z) * Mathf.Rad2Deg;
                lowerBodyYaw = Mathf.MoveTowardsAngle(lowerBodyYaw, Mathf.Clamp(yaw, -70, 70), delta * 720);
            }
            else lowerBodyYaw = Mathf.MoveTowardsAngle(lowerBodyYaw, 0, delta * 720);
            if (next == DuelAction.Parry) phase = Mathf.Clamp01(elapsed / .20f);
            if (next == DuelAction.Dodge) phase = Mathf.Clamp01(elapsed / .37f);
            players[(int)next].SetTime(phase * clips[(int)next].length);
            float blend = 1 - Mathf.Exp(-delta * 28);
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Mathf.Lerp(weights[i], i == (int)next ? 1 : 0, blend);
                mixer.SetInputWeight(i, weights[i]);
            }
            graph.Evaluate(0);
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
            animator.transform.localPosition = animationRootPosition;
            animator.transform.localRotation = animationRootRotation;
            animator.transform.localScale = animationRootScale;
            if (next == DuelAction.Walk && spine)
            {
                Quaternion chestFacing = spine.rotation;
                hips.rotation = Quaternion.AngleAxis(lowerBodyYaw, Vector3.up) * hips.rotation;
                spine.rotation = Quaternion.Slerp(spine.rotation, chestFacing, .75f);
            }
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
            if (kind == DuelAction.Death && deathLift != null)
                model.position += Vector3.up * deathLift.Evaluate(phase);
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

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
