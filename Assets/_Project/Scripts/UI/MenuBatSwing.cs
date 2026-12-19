using System;
using System.Collections;
using UnityEngine;

namespace LastOrders.UI
{
    /// <summary>
    /// Procedural "bouncer on the door" for Dazza's cut-out rig on the main menu.
    /// He idles with his arms crossed while his bat leans on the wall.
    /// <see cref="AimAt"/> makes him grab the bat and point it at a world position (a hovered button),
    /// <see cref="Swing"/> swings at the current aim, and <see cref="Relax"/> puts the bat back.
    /// Uses scaled time, so <see cref="Core.HitStop"/> freezes the swing on impact.
    /// </summary>
    public class MenuBatSwing : MonoBehaviour
    {
        /// <summary>Joint angles (degrees, local Z) and a hip lunge for one key pose.</summary>
        [Serializable]
        public struct SwingPose
        {
            public float torso;
            public float frontUpperArm;
            public float frontForearm;
            public float backUpperArm;
            public float backForearm;
            public float hipsOffsetX;

            public SwingPose(float torso, float frontUpperArm, float frontForearm, float backUpperArm, float backForearm, float hipsOffsetX)
            {
                this.torso = torso;
                this.frontUpperArm = frontUpperArm;
                this.frontForearm = frontForearm;
                this.backUpperArm = backUpperArm;
                this.backForearm = backForearm;
                this.hipsOffsetX = hipsOffsetX;
            }

            public static SwingPose Lerp(SwingPose from, SwingPose to, float t) => new(
                Mathf.LerpAngle(from.torso, to.torso, t),
                Mathf.LerpAngle(from.frontUpperArm, to.frontUpperArm, t),
                Mathf.LerpAngle(from.frontForearm, to.frontForearm, t),
                Mathf.LerpAngle(from.backUpperArm, to.backUpperArm, t),
                Mathf.LerpAngle(from.backForearm, to.backForearm, t),
                Mathf.Lerp(from.hipsOffsetX, to.hipsOffsetX, t));
        }

        enum State { ArmsCrossed, Holding, Busy }

        const float BackArmTrailAngle = 10f;

        [Header("Rig")]
        [SerializeField] Transform hips;
        [SerializeField] Transform torso;
        [SerializeField] Transform frontUpperArm;
        [SerializeField] Transform frontForearm;
        [SerializeField] Transform backUpperArm;
        [SerializeField] Transform backForearm;

        [Header("Bat")]
        [Tooltip("The bat in Dazza's hand. Hidden while it leans on the wall.")]
        [SerializeField] SpriteRenderer handBat;
        [Tooltip("The bat leaning on the wall. Hidden while Dazza holds it.")]
        [SerializeField] SpriteRenderer leaningBat;
        [Tooltip("The bat sprite's own rotation on the forearm, so the bat tip (not the arm) lines up with the target.")]
        [SerializeField] float batAngleOffset = 6f;

        [Header("Idle")]
        [SerializeField] float idleBreathHeight = 0.012f;
        [SerializeField] float idleBreathSpeed = 1.4f;
        [SerializeField] float idleSwayAngle = 0.6f;

        [Header("Aiming")]
        [Tooltip("How quickly Dazza re-aims at a new target. Higher is snappier.")]
        [SerializeField] float aimSharpness = 12f;
        [Tooltip("Slight bend in the elbow while pointing.")]
        [SerializeField] float aimElbowBend = -4f;
        [Tooltip("How far Dazza leans toward the target, in degrees.")]
        [SerializeField] float aimTorsoLean = -5f;
        [SerializeField] float aimHipsOffsetX = 0.03f;
        [Tooltip("Free arm while pointing one-handed.")]
        [SerializeField] float aimBackUpperArm = -6f;
        [SerializeField] float aimBackForearm = 18f;

        [Header("Swing")]
        [Tooltip("How far the bat is raised back past the aim for the wind-up, in degrees.")]
        [SerializeField] float windupLift = 125f;
        [SerializeField] float windupElbowBend = 45f;
        [SerializeField] float windupTorsoLean = 10f;
        [SerializeField] float windupHipsOffsetX = -0.05f;
        [Tooltip("How far the bat follows through past the aim on impact, in degrees.")]
        [SerializeField] float strikeFollowThrough = 15f;
        [SerializeField] float strikeTorsoLean = -14f;
        [SerializeField] float strikeHipsOffsetX = 0.1f;

        [Header("Timing (seconds)")]
        [SerializeField] float grabTime = 0.12f;
        [SerializeField] float windupTime = 0.15f;
        [SerializeField] float strikeTime = 0.06f;
        [SerializeField] float holdTime = 0.12f;
        [SerializeField] float returnBatTime = 0.2f;

        [Header("Poses")]
        [SerializeField] SwingPose idlePose = new(2f, 18f, -118f, -12f, 110f, 0f);
        [SerializeField] SwingPose grabPose = new(-6f, 40f, 20f, 30f, 20f, 0.03f);

        State state = State.ArmsCrossed;
        SwingPose currentPose;
        Vector2 aimPoint;
        bool hasAimPoint;
        Vector3 restHipsPosition;

        /// <summary>True while grabbing, swinging or putting the bat back.</summary>
        public bool IsBusy => state == State.Busy;

        void Awake()
        {
            restHipsPosition = hips.localPosition;
            SetBatInHand(false);
            currentPose = idlePose;
            Apply(currentPose, 0f);
        }

        void Update()
        {
            if (state == State.Busy) return;

            float breath = Mathf.Sin(Time.time * idleBreathSpeed);
            SwingPose target = state == State.Holding ? AimPose() : idlePose;
            target.torso += breath * idleSwayAngle;

            float blend = 1f - Mathf.Exp(-aimSharpness * Time.deltaTime);
            currentPose = SwingPose.Lerp(currentPose, target, blend);
            Apply(currentPose, breath * idleBreathHeight);
        }

        /// <summary>Points the bat at <paramref name="worldPoint"/>, grabbing it first if needed.</summary>
        public void AimAt(Vector2 worldPoint)
        {
            aimPoint = worldPoint;
            hasAimPoint = true;
            if (state == State.ArmsCrossed) StartCoroutine(GrabRoutine());
        }

        /// <summary>Leans the bat back on the wall and crosses his arms.</summary>
        public void Relax()
        {
            hasAimPoint = false;
            if (state == State.Holding) StartCoroutine(ReturnBatRoutine());
        }

        /// <summary>Swings at the current aim. <paramref name="onImpact"/> runs when the bat connects.</summary>
        public void Swing(Action onImpact)
        {
            if (state == State.Busy)
            {
                onImpact?.Invoke();
                return;
            }
            StartCoroutine(SwingRoutine(onImpact));
        }

        IEnumerator GrabRoutine()
        {
            state = State.Busy;
            yield return Blend(grabPose, grabTime, EaseOutQuad);
            SetBatInHand(true);
            state = State.Holding;
        }

        IEnumerator ReturnBatRoutine()
        {
            state = State.Busy;
            yield return Blend(grabPose, returnBatTime, EaseInOutQuad);
            SetBatInHand(false);
            state = State.ArmsCrossed;
        }

        IEnumerator SwingRoutine(Action onImpact)
        {
            if (state == State.ArmsCrossed) yield return GrabRoutine();
            state = State.Busy;

            SwingPose aim = AimPose();
            float windupArm = aim.frontUpperArm + windupLift;
            float strikeArm = aim.frontUpperArm - strikeFollowThrough;
            var windup = new SwingPose(windupTorsoLean, windupArm, windupElbowBend, windupArm - BackArmTrailAngle, windupElbowBend, windupHipsOffsetX);
            var strike = new SwingPose(strikeTorsoLean, strikeArm, aimElbowBend, strikeArm - BackArmTrailAngle, aimBackForearm, strikeHipsOffsetX);

            yield return Blend(windup, windupTime, EaseOutQuad);
            yield return Blend(strike, strikeTime, EaseInQuad);
            onImpact?.Invoke();
            yield return new WaitForSeconds(holdTime);

            // Smoothly settles back to pointing in Update.
            state = State.Holding;
        }

        /// <summary>Pose that points the bat tip from the front shoulder toward the aim point.</summary>
        SwingPose AimPose()
        {
            if (!hasAimPoint) return grabPose;

            Vector2 shoulder = frontUpperArm.position;
            Vector2 toTarget = aimPoint - shoulder;
            // The arm hangs straight down at 0 degrees, so a world direction maps to atan2(x, -y).
            float worldAngle = Mathf.Atan2(toTarget.x, -toTarget.y) * Mathf.Rad2Deg;
            float upperArm = worldAngle - aimTorsoLean - aimElbowBend - batAngleOffset;

            return new SwingPose(aimTorsoLean, upperArm, aimElbowBend, aimBackUpperArm, aimBackForearm, aimHipsOffsetX);
        }

        IEnumerator Blend(SwingPose to, float duration, Func<float, float> ease)
        {
            SwingPose from = currentPose;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                currentPose = SwingPose.Lerp(from, to, ease(elapsed / duration));
                Apply(currentPose, 0f);
                yield return null;
            }
            currentPose = to;
            Apply(currentPose, 0f);
        }

        void SetBatInHand(bool inHand)
        {
            if (handBat != null) handBat.enabled = inHand;
            if (leaningBat != null) leaningBat.enabled = !inHand;
        }

        void Apply(SwingPose pose, float breathOffsetY)
        {
            SetAngle(torso, pose.torso);
            SetAngle(frontUpperArm, pose.frontUpperArm);
            SetAngle(frontForearm, pose.frontForearm);
            SetAngle(backUpperArm, pose.backUpperArm);
            SetAngle(backForearm, pose.backForearm);
            hips.localPosition = restHipsPosition + new Vector3(pose.hipsOffsetX, breathOffsetY, 0f);
        }

        static void SetAngle(Transform joint, float angle) => joint.localRotation = Quaternion.Euler(0f, 0f, angle);

        static float EaseOutQuad(float t) => 1f - (1f - t) * (1f - t);
        static float EaseInQuad(float t) => t * t;
        static float EaseInOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
    }
}
