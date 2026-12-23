using System;
using UnityEngine;

namespace LastOrders.Animation
{
    /// <summary>
    /// Joint angles for one key pose of a cut-out character rig, plus an optional looping front-arm gesture.
    /// Angles are local Z degrees with the character facing right:
    /// for limbs that hang down, positive swings forward; for the torso and head, positive leans back.
    /// </summary>
    [Serializable]
    public struct BodyPose
    {
        public string name;
        public float torso;
        public float head;
        public float frontUpperArm;
        public float frontForearm;
        public float backUpperArm;
        public float backForearm;
        public float frontThigh;
        public float frontShin;
        public float backThigh;
        public float backShin;
        public Vector2 hipsOffset;
        [Tooltip("Rotates the whole body around the hips. Positive tips the character backwards (used for falling down).")]
        public float hipsAngle;
        [Tooltip("Degrees the front upper arm swings back and forth (0 = no gesture).")]
        public float gestureAngle;
        [Tooltip("Gesture swings per second.")]
        public float gestureSpeed;

        /// <summary>Blends every joint from <paramref name="from"/> to <paramref name="to"/>; <paramref name="t"/> is 0–1.</summary>
        public static BodyPose Lerp(BodyPose from, BodyPose to, float t) => new()
        {
            name = to.name,
            torso = Mathf.LerpAngle(from.torso, to.torso, t),
            head = Mathf.LerpAngle(from.head, to.head, t),
            frontUpperArm = Mathf.LerpAngle(from.frontUpperArm, to.frontUpperArm, t),
            frontForearm = Mathf.LerpAngle(from.frontForearm, to.frontForearm, t),
            backUpperArm = Mathf.LerpAngle(from.backUpperArm, to.backUpperArm, t),
            backForearm = Mathf.LerpAngle(from.backForearm, to.backForearm, t),
            frontThigh = Mathf.LerpAngle(from.frontThigh, to.frontThigh, t),
            frontShin = Mathf.LerpAngle(from.frontShin, to.frontShin, t),
            backThigh = Mathf.LerpAngle(from.backThigh, to.backThigh, t),
            backShin = Mathf.LerpAngle(from.backShin, to.backShin, t),
            hipsOffset = Vector2.Lerp(from.hipsOffset, to.hipsOffset, t),
            hipsAngle = Mathf.LerpAngle(from.hipsAngle, to.hipsAngle, t),
            gestureAngle = Mathf.Lerp(from.gestureAngle, to.gestureAngle, t),
            gestureSpeed = Mathf.Lerp(from.gestureSpeed, to.gestureSpeed, t),
        };
    }
}
