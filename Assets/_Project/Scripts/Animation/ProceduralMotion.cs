using System;
using UnityEngine;

namespace LastOrders.Animation
{
    /// <summary>
    /// Procedural layers added on top of a <see cref="BodyPose"/>: idle breathing, a looping arm gesture and a walk cycle.
    /// Shared by cutscene and gameplay animation so every cut-out character moves the same way.
    /// </summary>
    [Serializable]
    public class ProceduralMotion
    {
        const float FullCircle = Mathf.PI * 2f;

        [Header("Idle")]
        public float breathHeight = 0.01f;
        public float breathSpeed = 1.3f;
        public float breathTorsoAngle = 0.8f;

        [Header("Walk")]
        public float stepsPerUnit = 1.6f;
        public float walkThighSwing = 24f;
        public float walkKneeBend = 32f;
        public float walkArmSwing = 14f;
        public float walkBobHeight = 0.04f;

        float walkPhase;
        float gesturePhase;

        /// <summary>Advances the walk cycle by <paramref name="distance"/> world units travelled.</summary>
        public void AdvanceWalk(float distance) => walkPhase += distance * stepsPerUnit * Mathf.PI;

        /// <summary>Adds breathing and the pose's gesture to <paramref name="pose"/>. Returns the hips bob height.</summary>
        public float AddIdle(ref BodyPose pose, float time, float deltaTime)
        {
            float breath = Mathf.Sin(time * breathSpeed);
            pose.torso += breath * breathTorsoAngle;

            if (pose.gestureAngle > 0f)
            {
                gesturePhase += pose.gestureSpeed * FullCircle * deltaTime;
                pose.frontUpperArm += Mathf.Sin(gesturePhase) * pose.gestureAngle;
            }

            return breath * breathHeight;
        }

        /// <summary>
        /// Swings the legs and arms through a step. <paramref name="weight"/> (0–1) fades the cycle in and out.
        /// Returns the hips bob height.
        /// </summary>
        public float AddWalk(ref BodyPose pose, float weight)
        {
            float swing = Mathf.Sin(walkPhase) * weight;
            pose.frontThigh += swing * walkThighSwing;
            pose.backThigh -= swing * walkThighSwing;
            // Each knee bends while its leg swings forward through the step.
            pose.frontShin -= Mathf.Max(0f, Mathf.Cos(walkPhase)) * walkKneeBend * weight;
            pose.backShin -= Mathf.Max(0f, -Mathf.Cos(walkPhase)) * walkKneeBend * weight;
            pose.backUpperArm += swing * walkArmSwing;
            if (pose.gestureAngle <= 0f) pose.frontUpperArm -= swing * walkArmSwing;
            return Mathf.Abs(Mathf.Cos(walkPhase)) * walkBobHeight * weight;
        }
    }
}
