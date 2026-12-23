using System;
using UnityEngine;

namespace LastOrders.Animation
{
    /// <summary>
    /// The bones of a cut-out character (Hips, Torso, Head, arms and legs) and how to put them into a <see cref="BodyPose"/>.
    /// Bones left empty are found by name under the owner. Shared by cutscene and gameplay animation.
    /// </summary>
    [Serializable]
    public class CutoutRig
    {
        const string HipsBoneName = "Hips";
        const string TorsoBoneName = "Torso";
        const string HeadBoneName = "Head";
        const string FrontUpperArmBoneName = "FrontUpperArm";
        const string FrontForearmBoneName = "FrontForearm";
        const string BackUpperArmBoneName = "BackUpperArm";
        const string BackForearmBoneName = "BackForearm";
        const string FrontThighBoneName = "FrontThigh";
        const string FrontShinBoneName = "FrontShin";
        const string BackThighBoneName = "BackThigh";
        const string BackShinBoneName = "BackShin";

        [Tooltip("The object flipped to face left or right. Defaults to the parent of Hips.")]
        public Transform flipTarget;
        public Transform hips;
        public Transform torso;
        public Transform head;
        public Transform frontUpperArm;
        public Transform frontForearm;
        public Transform backUpperArm;
        public Transform backForearm;
        public Transform frontThigh;
        public Transform frontShin;
        public Transform backThigh;
        public Transform backShin;

        Vector3 restHipsPosition;

        /// <summary>True once the rig has a Hips bone to drive.</summary>
        public bool IsValid => hips != null;

        /// <summary>Finds unassigned bones under <paramref name="root"/> by name and remembers the resting hips position.</summary>
        public void Initialize(Transform root)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            hips = OrFind(hips, HipsBoneName, children);
            torso = OrFind(torso, TorsoBoneName, children);
            head = OrFind(head, HeadBoneName, children);
            frontUpperArm = OrFind(frontUpperArm, FrontUpperArmBoneName, children);
            frontForearm = OrFind(frontForearm, FrontForearmBoneName, children);
            backUpperArm = OrFind(backUpperArm, BackUpperArmBoneName, children);
            backForearm = OrFind(backForearm, BackForearmBoneName, children);
            frontThigh = OrFind(frontThigh, FrontThighBoneName, children);
            frontShin = OrFind(frontShin, FrontShinBoneName, children);
            backThigh = OrFind(backThigh, BackThighBoneName, children);
            backShin = OrFind(backShin, BackShinBoneName, children);
            if (flipTarget == null && hips != null) flipTarget = hips.parent;
            restHipsPosition = hips != null ? hips.localPosition : Vector3.zero;
        }

        /// <summary>Rotates every bone to <paramref name="pose"/> and lifts the hips by <paramref name="bobY"/>.</summary>
        public void Apply(BodyPose pose, float bobY)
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
            if (hips == null) return;
            hips.localPosition = restHipsPosition + new Vector3(pose.hipsOffset.x, pose.hipsOffset.y + bobY, 0f);
            SetAngle(hips, pose.hipsAngle);
        }

        static Transform OrFind(Transform assigned, string boneName, Transform[] candidates)
        {
            if (assigned != null) return assigned;
            foreach (Transform candidate in candidates)
                if (candidate.name == boneName) return candidate;
            return null;
        }

        static void SetAngle(Transform joint, float angle)
        {
            if (joint != null) joint.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
