using UnityEngine;

namespace MidnightMusicRoom
{
    // Original Rodin root curves accompany the original take. No leg keys are authored here.
    public sealed class RodinStopMotion : ScriptableObject
    {
        public AnimationClip normal, mirrored;
        public AnimationCurve rootX, rootZ;
        public float firstPhase = .98f, lastPhase = .8f, duration = .3f;
    }
}
