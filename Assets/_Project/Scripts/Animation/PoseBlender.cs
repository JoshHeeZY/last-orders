using UnityEngine;

namespace LastOrders.Animation
{
    /// <summary>Smoothly blends from the current <see cref="BodyPose"/> to a target pose over a set time.</summary>
    public class PoseBlender
    {
        BodyPose blendFrom;
        BodyPose target;
        float duration;
        float elapsed;

        /// <summary>The blended pose after the last <see cref="Tick"/>.</summary>
        public BodyPose Current { get; private set; }

        /// <summary>The pose being blended towards.</summary>
        public BodyPose Target => target;

        /// <summary>Jumps straight to <paramref name="pose"/> with no blend.</summary>
        public void Snap(BodyPose pose)
        {
            blendFrom = target = pose;
            Current = pose;
            duration = elapsed = 0f;
        }

        /// <summary>Starts blending from the current pose to <paramref name="pose"/> over <paramref name="seconds"/>.</summary>
        public void BlendTo(BodyPose pose, float seconds)
        {
            blendFrom = Current;
            target = pose;
            duration = Mathf.Max(0f, seconds);
            elapsed = 0f;
        }

        /// <summary>Advances the blend by <paramref name="deltaTime"/> and returns the new pose.</summary>
        public BodyPose Tick(float deltaTime)
        {
            elapsed += deltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            Current = BodyPose.Lerp(blendFrom, target, SmoothStep(t));
            return Current;
        }

        static float SmoothStep(float t) => t * t * (3f - 2f * t);
    }
}
