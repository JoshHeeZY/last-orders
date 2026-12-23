using System;
using System.Collections;
using System.Collections.Generic;
using LastOrders.Animation;
using UnityEngine;

namespace LastOrders.Cutscene
{
    /// <summary>
    /// Poses a cut-out character rig (Dazza, Mick, ...) for cutscenes.
    /// Blends between named <see cref="BodyPose"/>s, adds breathing, an optional looping
    /// front-arm gesture (wiping, ringing a bell) and a walk cycle while moving.
    /// Bones are found by name under this object if they aren't assigned.
    /// </summary>
    public class CharacterPoser : MonoBehaviour
    {
        const string StandPoseName = "Stand";
        const float ArrivalDistance = 0.01f;
        const float FullWalkWeight = 1f;

        [Header("Rig (found by name if empty)")]
        [SerializeField] CutoutRig rig = new();

        [Header("Start")]
        [SerializeField] string startPose = StandPoseName;
        [Tooltip("1 = facing right, -1 = facing left.")]
        [SerializeField] int startFacing = 1;

        [Header("Motion")]
        [SerializeField] ProceduralMotion motion = new();

        [Header("Poses")]
        [SerializeField] List<BodyPose> poses = DefaultPoses();

        readonly PoseBlender blender = new();
        bool isWalking;
        float baseFlipScale = 1f;

        /// <summary>The name of the pose the character is in or blending to.</summary>
        public string CurrentPoseName => blender.Target.name;

        void Awake()
        {
            rig.Initialize(transform);
            if (rig.flipTarget != null) baseFlipScale = Mathf.Abs(rig.flipTarget.localScale.x);

            blender.Snap(FindPose(startPose));
            Face(startFacing);
            rig.Apply(blender.Current, 0f);
        }

        void Update()
        {
            if (!rig.IsValid) return;

            BodyPose shown = blender.Tick(Time.deltaTime);
            float bob = motion.AddIdle(ref shown, Time.time, Time.deltaTime);
            if (isWalking) bob = motion.AddWalk(ref shown, FullWalkWeight);
            rig.Apply(shown, bob);
        }

        /// <summary>Blends to the pose called <paramref name="poseName"/> over <paramref name="duration"/> seconds.</summary>
        public void SetPose(string poseName, float duration) => blender.BlendTo(FindPose(poseName), duration);

        /// <summary>Turns to face right (<paramref name="direction"/> &gt;= 0) or left.</summary>
        public void Face(float direction)
        {
            if (rig.flipTarget == null) return;
            Vector3 scale = rig.flipTarget.localScale;
            scale.x = baseFlipScale * (direction >= 0f ? 1f : -1f);
            rig.flipTarget.localScale = scale;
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
                motion.AdvanceWalk(step);
                transform.position = Vector3.MoveTowards(transform.position, target, step);
                yield return null;
            }
            transform.position = target;
            isWalking = false;
        }

        BodyPose FindPose(string poseName)
        {
            foreach (BodyPose pose in poses)
                if (string.Equals(pose.name, poseName, StringComparison.OrdinalIgnoreCase)) return pose;

            Debug.LogWarning($"{name}: no pose called '{poseName}'. Using the first pose instead.", this);
            return poses.Count > 0 ? poses[0] : default;
        }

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
