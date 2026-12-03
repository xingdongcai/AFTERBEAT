using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    internal enum DuelAction { Idle, Walk, Light, Heavy, Thrust, Guard, Dodge, Hurt, Death }

    // The gameplay root supplies displacement. Humanoid clips only animate the model.
    internal sealed class RodinFighterVisual : MonoBehaviour
    {
        Animator animator;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] players;
        AnimationClip[] clips;
        AnimationCurve deathLift;
        readonly float[] weights = new float[9];
        Transform model, swordGrip;
        Vector3 modelPosition;
        Quaternion modelRotation;
        Vector3 animationRootPosition, animationRootScale;
        Quaternion animationRootRotation;
        DuelAction action;
        float actionStarted, hurtUntil;
        bool requested;
        DuelAction requestedAction;
        float requestedPhase;

        internal Transform SwordGrip => swordGrip;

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
            animationRootPosition = animator.transform.localPosition;
            animationRootRotation = animator.transform.localRotation;
            animationRootScale = animator.transform.localScale;
            // Rodin's mesh pivot is centered. Humanoid motion already measures its body from ground.
            // Keep the bind-pose correction prefab for previews, and cancel its origin height for motion.
            float pivotHeight = animator.transform.position.y - visual.position.y;
            model.position -= Vector3.up * pivotHeight;
            modelPosition = model.localPosition;
            modelRotation = model.localRotation;
            clips = new AnimationClip[9];
            players = new AnimationClipPlayable[9];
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
            swordGrip.position = fingers ? Vector3.Lerp(hand.position, fingers.position, .7f) : hand.position;
            swordGrip.rotation = model.rotation * Quaternion.Euler(90, 0, 0);
            var sword = Resources.Load<GameObject>("Wuxia/Rodin/Sword/Sword");
            if (sword) Instantiate(sword, swordGrip, false);
            ResetPose();
            CalibrateSoles(visual);
            CalibrateDeathGrounding(visual);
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
            requestedPhase = Mathf.Clamp01(phase);
        }

        internal void Flinch() { hurtUntil = Time.time + .22f; }

        internal void ResetPose()
        {
            requested = false;
            hurtUntil = 0;
            actionStarted = Time.time;
            action = DuelAction.Idle;
            for (int i = 0; i < weights.Length; i++) weights[i] = i == 0 ? 1 : 0;
            Pose(0, 0, 0, 0, 0);
        }

        internal void Pose(float stride, float swing, float guard, float crouch, float fall, bool moving = false)
        {
            DuelAction next = requested ? requestedAction : DuelAction.Idle;
            if (!requested && moving) next = DuelAction.Walk;
            if (guard > .5f) next = DuelAction.Guard;
            if (crouch > .5f) next = DuelAction.Dodge;
            if (hurtUntil > Time.time) next = DuelAction.Hurt;
            if (fall > .5f) next = DuelAction.Death;
            if (next != action) { action = next; actionStarted = Time.time; }
            float elapsed = Time.time - actionStarted;
            float phase = requested && next == requestedAction ? requestedPhase : elapsed / clips[(int)next].length;
            bool looping = next == DuelAction.Idle || next == DuelAction.Walk || next == DuelAction.Guard;
            phase = looping ? Mathf.Repeat(phase, 1) : Mathf.Clamp01(phase);
            if (next == DuelAction.Dodge) phase = Mathf.Clamp01(elapsed / .37f);
            players[(int)next].SetTime(phase * clips[(int)next].length);
            float blend = 1 - Mathf.Exp(-Time.deltaTime * 28);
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

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
