using UnityEngine;

namespace MidnightMusicRoom
{
    // A single Rodin model/rig and its native clips. Combat clips are mechanical
    // conversions of the documented CC0 sources onto this exact skeleton.
    public sealed class RodinNativeAnimationSet : ScriptableObject
    {
        public GameObject model;
        public AnimationClip[] clips;
        public string sourceMotionBone = "Hips";
        public float sourceIdleFloor;
        public float naturalWalkSpeed;
        public float naturalRunSpeed;
        public bool nativeInPlace;
        public string runPreset;
    }
}
