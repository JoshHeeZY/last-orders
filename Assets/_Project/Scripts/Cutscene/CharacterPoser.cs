using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastOrders.Cutscene
{
    /// <summary>
    /// Poses a cut-out character rig (Dazza, Mick, ...) for cutscenes.
    /// Blends between named <see cref="BodyPose"/>s, adds breathing, an optional looping
    /// front-arm gesture (wiping, ringing a bell) and a walk cycle while moving.
    /// Bones are found by name under this object if they aren't assigned.
    /// Angles are local Z degrees; with the character facing right, positive swings a limb forward.
    /// </summary>
    public class CharacterPoser : MonoBehaviour
    {
        /// <summary>Joint angles for one key pose, plus an optional looping front-arm gesture.</summary>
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
            [Tooltip("Degrees the front upper arm swings back and forth (0 = no gesture).")]
            public float gestureAngle;
            [Tooltip("Gesture swings per second.")]
            public float gestureSpeed;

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
                gestureAngle = Mathf.Lerp(from.gestureAngle, to.gestureAngle, t),
                gestureSpeed = Mathf.Lerp(from.gestureSpeed, to.gestureSpeed, t),
            };
        }

        const string StandPoseName = "Stand";
        const float FullCircle = Mathf.PI * 2f;
        const float ArrivalDistance = 0.01f;

        [Header("Rig (found by name if empty)")]
        [Tooltip("The object flipped to face left or right. Defaults to the parent of Hips.")]
        [SerializeField] Transform flipTarget;
        [SerializeField] Transform hips;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform frontUpperArm;
        [SerializeField] Transform frontForearm;
        [SerializeField] Transform backUpperArm;
        [SerializeField] Transform backForearm;
        [SerializeField] Transform frontThigh;
        [SerializeField] Transform frontShin;
        [SerializeField] Transform backThigh;
        [SerializeField] Transform backShin;

        [Header("Start")]
        [SerializeField] string startPose = StandPoseName;
        [Tooltip("1 = facing right, -1 = facing left.")]
        [SerializeField] int startFacing = 1;

        [Header("Idle")]
        [SerializeField] float breathHeight = 0.01f;
        [SerializeField] float breathSpeed = 1.3f;
        [SerializeField] float breathTorsoAngle = 0.8f;

        [Header("Walk")]
        [SerializeField] float stepsPerUnit = 1.6f;
        [SerializeField] float walkThighSwing = 24f;
        [SerializeField] float walkKneeBend = 32f;
        [SerializeField] float walkArmSwing = 14f;
        [SerializeField] float walkBobHeight = 0.04f;

        [Header("Poses")]
        [SerializeField] List<BodyPose> poses = DefaultPoses();

        BodyPose blendFrom;
        BodyPose targetPose;
        BodyPose currentPose;
        float blendDuration;
        float blendElapsed;
        bool isWalking;
        float walkPhase;
        float gesturePhase;
        Vector3 restHipsPosition;
        float baseFlipScale = 1f;

        /// <summary>The name of the pose the character is in or blending to.</summary>
        public string CurrentPoseName => targetPose.name;

        void Awake()
        {
            FindMissingBones();
            restHipsPosition = hips != null ? hips.localPosition : Vector3.zero;
            if (flipTarget != null) baseFlipScale = Mathf.Abs(flipTarget.localScale.x);

            targetPose = currentPose = blendFrom = FindPose(startPose);
            Face(startFacing);
            Apply(currentPose, 0f);
        }

        void Update()
        {
            if (hips == null) return;

            blendElapsed += Time.deltaTime;
            float t = blendDuration > 0f ? Mathf.Clamp01(blendElapsed / blendDuration) : 1f;
            currentPose = BodyPose.Lerp(blendFrom, targetPose, SmoothStep(t));

            float breath = Mathf.Sin(Time.time * breathSpeed);
            BodyPose shown = currentPose;
            shown.torso += breath * breathTorsoAngle;

            if (shown.gestureAngle > 0f)
            {
                gesturePhase += shown.gestureSpeed * FullCircle * Time.deltaTime;
                shown.frontUpperArm += Mathf.Sin(gesturePhase) * shown.gestureAngle;
            }

            float bob = breath * breathHeight;
            if (isWalking) bob = AddWalkCycle(ref shown);

            Apply(shown, bob);
        }

        /// <summary>Blends to the pose called <paramref name="poseName"/> over <paramref name="duration"/> seconds.</summary>
        public void SetPose(string poseName, float duration)
        {
            blendFrom = currentPose;
            targetPose = FindPose(poseName);
            blendDuration = Mathf.Max(0f, duration);
            blendElapsed = 0f;
        }

        /// <summary>Turns to face right (<paramref name="direction"/> &gt;= 0) or left.</summary>
        public void Face(float direction)
        {
            if (flipTarget == null) return;
            Vector3 scale = flipTarget.localScale;
            scale.x = baseFlipScale * (direction >= 0f ? 1f : -1f);
            flipTarget.localScale = scale;
        }

        /// <summary>Walks to <paramref name="worldPosition"/> at <paramref name="speed"/> units per second, facing the way it goes.</summary>
        public IEnumerator WalkTo(Vector2 worldPosition, float speed)
        {
            Vector3 target = new(worldPosition.x, worldPosition.y, transform.position.z);
            if (Mathf.Abs(target.x - transform.position.x) > ArrivalDistance) Face(target.x - transform.position.x);

            isWalking = true;
            while ((transform.position - target).sqrMagnitude > ArrivalDistance * ArrivalDistance)
            {
                float step = speed * Time.deltaTime;
                walkPhase += step * stepsPerUnit * Mathf.PI;
                transform.position = Vector3.MoveTowards(transform.position, target, step);
                yield return null;
            }
            transform.position = target;
            isWalking = false;
        }

        float AddWalkCycle(ref BodyPose pose)
        {
            float swing = Mathf.Sin(walkPhase);
            pose.frontThigh += swing * walkThighSwing;
            pose.backThigh -= swing * walkThighSwing;
            // Each knee bends while its leg swings forward through the step.
            pose.frontShin -= Mathf.Max(0f, Mathf.Cos(walkPhase)) * walkKneeBend;
            pose.backShin -= Mathf.Max(0f, -Mathf.Cos(walkPhase)) * walkKneeBend;
            pose.backUpperArm += swing * walkArmSwing;
            if (pose.gestureAngle <= 0f) pose.frontUpperArm -= swing * walkArmSwing;
            return Mathf.Abs(Mathf.Cos(walkPhase)) * walkBobHeight;
        }

        BodyPose FindPose(string poseName)
        {
            foreach (BodyPose pose in poses)
                if (string.Equals(pose.name, poseName, StringComparison.OrdinalIgnoreCase)) return pose;

            Debug.LogWarning($"{name}: no pose called '{poseName}'. Using the first pose instead.", this);
            return poses.Count > 0 ? poses[0] : default;
        }

        void Apply(BodyPose pose, float bobY)
        {
            SetAngle(torso, pose.torso);
            SetAngle(head, pose.head);
            SetAngle(frontUpperArm, pose.frontUpperArm);
            SetAngle(frontForearm, pose.frontForearm);
            SetAngle(backUpperArm, pose.backUpperArm);
            SetAngle(backForearm, pose.backForearm);
            SetAngle(frontThigh, pose.frontThigh);
            SetAngle(frontShin, pose.frontShin);
            SetAngle(backThigh, pose.backThigh);
            SetAngle(backShin, pose.backShin);
            if (hips != null) hips.localPosition = restHipsPosition + new Vector3(pose.hipsOffset.x, pose.hipsOffset.y + bobY, 0f);
        }

        void FindMissingBones()
        {
            hips = OrFindBone(hips, "Hips");
            torso = OrFindBone(torso, "Torso");
            head = OrFindBone(head, "Head");
            frontUpperArm = OrFindBone(frontUpperArm, "FrontUpperArm");
            frontForearm = OrFindBone(frontForearm, "FrontForearm");
            backUpperArm = OrFindBone(backUpperArm, "BackUpperArm");
            backForearm = OrFindBone(backForearm, "BackForearm");
            frontThigh = OrFindBone(frontThigh, "FrontThigh");
            frontShin = OrFindBone(frontShin, "FrontShin");
            backThigh = OrFindBone(backThigh, "BackThigh");
            backShin = OrFindBone(backShin, "BackShin");
            if (flipTarget == null && hips != null) flipTarget = hips.parent;
        }

        Transform OrFindBone(Transform assigned, string boneName)
        {
            if (assigned != null) return assigned;
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                if (child.name == boneName) return child;
            return null;
        }

        static void SetAngle(Transform joint, float angle)
        {
            if (joint != null) joint.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        static float SmoothStep(float t) => t * t * (3f - 2f * t);

        /// <summary>Starter pose library shared by the cut-out characters.</summary>
        static List<BodyPose> DefaultPoses() => new()
        {
            new BodyPose { name = StandPoseName, torso = -4f, head = 4f, frontUpperArm = 8f, frontForearm = 22f, backUpperArm = -10f, backForearm = 25f, frontThigh = 10f, frontShin = -6f, backThigh = -12f, backShin = 5f },
            new BodyPose { name = "Wipe", torso = -10f, head = -6f, frontUpperArm = 62f, frontForearm = 30f, backUpperArm = 20f, backForearm = 60f, frontThigh = 10f, frontShin = -6f, backThigh = -12f, backShin = 5f, gestureAngle = 10f, gestureSpeed = 1.1f },
            new BodyPose { name = "Lean", torso = -10f, head = -2f, frontUpperArm = 62f, frontForearm = 30f, backUpperArm = 20f, backForearm = 60f, frontThigh = 10f, frontShin = -6f, backThigh = -12f, backShin = 5f },
            new BodyPose { name = "Count", torso = -8f, head = -14f, frontUpperArm = 38f, frontForearm = 62f, backUpperArm = 30f, backForearm = 70f, frontThigh = 8f, frontShin = -4f, backThigh = -8f, backShin = 4f, gestureAngle = 4f, gestureSpeed = 2.5f },
            new BodyPose { name = "Worried", torso = 2f, head = 6f, frontUpperArm = 20f, frontForearm = 100f, backUpperArm = 15f, backForearm = 105f, frontThigh = 6f, frontShin = -4f, backThigh = -8f, backShin = 4f },
            new BodyPose { name = "LookUp", torso = 4f, head = 14f, frontUpperArm = 6f, frontForearm = 16f, backUpperArm = -8f, backForearm = 20f, frontThigh = 10f, frontShin = -6f, backThigh = -12f, backShin = 5f },
            new BodyPose { name = "RingBell", torso = 2f, head = 12f, frontUpperArm = 150f, frontForearm = 20f, backUpperArm = 10f, backForearm = 90f, frontThigh = 8f, frontShin = -4f, backThigh = -8f, backShin = 4f, gestureAngle = 9f, gestureSpeed = 6f },
            new BodyPose { name = "Reach", torso = -16f, head = -4f, frontUpperArm = 72f, frontForearm = 6f, backUpperArm = -20f, backForearm = 30f, frontThigh = 18f, frontShin = -10f, backThigh = -16f, backShin = 6f, hipsOffset = new Vector2(0.04f, -0.03f) },
            new BodyPose { name = "BatReady", torso = 3f, head = 2f, frontUpperArm = 35f, frontForearm = 118f, backUpperArm = 45f, backForearm = 95f, frontThigh = 16f, frontShin = -8f, backThigh = -18f, backShin = 6f, hipsOffset = new Vector2(0f, -0.04f) },
        };
    }
}
