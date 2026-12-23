using System;
using System.Collections.Generic;
using LastOrders.Combat;
using UnityEngine;

namespace LastOrders.Animation
{
    /// <summary>
    /// Gameplay animation for a cut-out character (player or enemy).
    /// Reads movement, stun and death from the character's Rigidbody2D, HitReaction and Health,
    /// and plays named attack moves when told to. Priority: dead &gt; hurt &gt; attack &gt; walk &gt; idle.
    /// Facing is handled by the character's controller, which flips the visual root.
    /// </summary>
    public class CutoutAnimator : MonoBehaviour
    {
        /// <summary>A two-key attack: wind up into <see cref="windupPose"/>, then swing through to <see cref="strikePose"/>.</summary>
        [Serializable]
        public struct AttackMove
        {
            public string name;
            public BodyPose windupPose;
            public BodyPose strikePose;
        }

        enum AttackPhase { None, Windup, Strike, Recover }

        const float MinimumPhaseTime = 0.03f;
        const float WalkSpeedThreshold = 0.2f;
        const float WalkWeightBlendSpeed = 8f;

        [Header("Rig (found by name if empty)")]
        [SerializeField] CutoutRig rig = new();
        [SerializeField] ProceduralMotion motion = new();

        [Header("Poses")]
        [SerializeField] BodyPose stancePose = DefaultStance();
        [SerializeField] BodyPose hurtPose = DefaultHurt();
        [SerializeField] BodyPose downPose = DefaultDown();
        [SerializeField] List<AttackMove> attackMoves = DefaultAttackMoves();

        [Header("Blend times (seconds)")]
        [SerializeField] float hurtBlendTime = 0.05f;
        [SerializeField] float recoverFromHurtTime = 0.15f;
        [SerializeField] float fallTime = 0.35f;

        [Header("Character (found on parents if empty)")]
        [SerializeField] Rigidbody2D body;
        [SerializeField] HitReaction hitReaction;
        [SerializeField] Health health;

        readonly PoseBlender blender = new();
        AttackPhase attackPhase;
        AttackMove currentMove;
        float attackElapsed;
        float windupTime;
        float strikeTime;
        float recoverTime;
        bool wasHurt;
        bool isDown;
        float walkWeight;

        /// <summary>True while an attack move is playing.</summary>
        public bool IsAttacking => attackPhase != AttackPhase.None;

        void Awake()
        {
            rig.Initialize(transform);
            if (body == null) body = GetComponentInParent<Rigidbody2D>();
            if (hitReaction == null) hitReaction = GetComponentInParent<HitReaction>();
            if (health == null) health = GetComponentInParent<Health>();
            blender.Snap(stancePose);
        }

        void OnEnable()
        {
            if (health != null) health.OnDeath += FallDown;
        }

        void OnDisable()
        {
            if (health != null) health.OnDeath -= FallDown;
        }

        void Update()
        {
            if (!rig.IsValid) return;
            float deltaTime = Time.deltaTime;

            if (!isDown) UpdateState(deltaTime);

            BodyPose shown = blender.Tick(deltaTime);
            float bob = isDown ? 0f : motion.AddIdle(ref shown, Time.time, deltaTime);
            bob = Mathf.Max(bob, UpdateWalk(ref shown, deltaTime));
            rig.Apply(shown, bob);
        }

        /// <summary>
        /// Plays the attack called <paramref name="moveName"/>, timed to match the gameplay hit:
        /// wind-up, then the swing while the hitbox is active, then recovery back to the stance.
        /// </summary>
        public void PlayAttack(string moveName, float windup, float active, float recovery)
        {
            if (isDown || !TryFindMove(moveName, out currentMove)) return;

            windupTime = Mathf.Max(MinimumPhaseTime, windup);
            strikeTime = Mathf.Max(MinimumPhaseTime, active);
            recoverTime = Mathf.Max(MinimumPhaseTime, recovery);
            attackElapsed = 0f;
            attackPhase = AttackPhase.Windup;
            blender.BlendTo(currentMove.windupPose, windupTime);
        }

        /// <summary>Stops any attack and returns to the stance (e.g. when the attack is interrupted).</summary>
        public void CancelAttack()
        {
            if (attackPhase == AttackPhase.None) return;
            attackPhase = AttackPhase.None;
            if (!isDown && !wasHurt) blender.BlendTo(stancePose, recoverFromHurtTime);
        }

        void UpdateState(float deltaTime)
        {
            bool isHurt = hitReaction != null && hitReaction.IsStunned;
            if (isHurt)
            {
                if (!wasHurt)
                {
                    attackPhase = AttackPhase.None;
                    blender.BlendTo(hurtPose, hurtBlendTime);
                }
                wasHurt = true;
                return;
            }

            if (wasHurt)
            {
                wasHurt = false;
                blender.BlendTo(stancePose, recoverFromHurtTime);
            }

            if (attackPhase != AttackPhase.None) AdvanceAttack(deltaTime);
        }

        void AdvanceAttack(float deltaTime)
        {
            attackElapsed += deltaTime;

            if (attackPhase == AttackPhase.Windup && attackElapsed >= windupTime)
            {
                attackPhase = AttackPhase.Strike;
                blender.BlendTo(currentMove.strikePose, strikeTime);
            }
            else if (attackPhase == AttackPhase.Strike && attackElapsed >= windupTime + strikeTime)
            {
                attackPhase = AttackPhase.Recover;
                blender.BlendTo(stancePose, recoverTime);
            }
            else if (attackPhase == AttackPhase.Recover && attackElapsed >= windupTime + strikeTime + recoverTime)
            {
                attackPhase = AttackPhase.None;
            }
        }

        // Fades the walk cycle in while moving freely, so stopping and starting doesn't pop.
        float UpdateWalk(ref BodyPose pose, float deltaTime)
        {
            float speed = body != null ? body.linearVelocity.magnitude : 0f;
            bool canWalk = !isDown && !wasHurt && attackPhase == AttackPhase.None;
            float targetWeight = canWalk && speed > WalkSpeedThreshold ? 1f : 0f;
            walkWeight = Mathf.MoveTowards(walkWeight, targetWeight, WalkWeightBlendSpeed * deltaTime);
            if (walkWeight <= 0f) return 0f;

            motion.AdvanceWalk(speed * deltaTime);
            return motion.AddWalk(ref pose, walkWeight);
        }

        void FallDown()
        {
            isDown = true;
            attackPhase = AttackPhase.None;
            blender.BlendTo(downPose, fallTime);
        }

        bool TryFindMove(string moveName, out AttackMove move)
        {
            foreach (AttackMove candidate in attackMoves)
            {
                if (!string.Equals(candidate.name, moveName, StringComparison.OrdinalIgnoreCase)) continue;
                move = candidate;
                return true;
            }

            Debug.LogWarning($"{name}: no attack move called '{moveName}'.", this);
            move = default;
            return false;
        }

        // ---- Default poses: two-handed cricket bat. The bat follows the front forearm. ----

        static BodyPose DefaultStance() => new()
        {
            name = "Stance", torso = 3f, head = 2f,
            frontUpperArm = 35f, frontForearm = 118f, backUpperArm = 45f, backForearm = 95f,
            frontThigh = 16f, frontShin = -8f, backThigh = -18f, backShin = 6f,
            hipsOffset = new Vector2(0f, -0.04f),
        };

        static BodyPose DefaultHurt() => new()
        {
            name = "Hurt", torso = 16f, head = 18f,
            frontUpperArm = -15f, frontForearm = 45f, backUpperArm = -30f, backForearm = 35f,
            frontThigh = 20f, frontShin = -14f, backThigh = -8f, backShin = 4f,
            hipsOffset = new Vector2(-0.06f, -0.02f),
        };

        static BodyPose DefaultDown() => new()
        {
            name = "Down", torso = 6f, head = 10f,
            frontUpperArm = -10f, frontForearm = 20f, backUpperArm = 200f, backForearm = -5f,
            frontThigh = 20f, frontShin = -10f, backThigh = 6f, backShin = -4f,
            hipsOffset = new Vector2(-0.2f, -0.78f), hipsAngle = 82f,
        };

        static List<AttackMove> DefaultAttackMoves() => new()
        {
            // Combo hit 1: bat cocked back over the shoulder, then a flat forehand swing.
            new AttackMove
            {
                name = "Swing1",
                windupPose = new BodyPose { name = "Swing1Windup", torso = 10f, head = 4f, frontUpperArm = 85f, frontForearm = 140f, backUpperArm = 95f, backForearm = 120f, frontThigh = 12f, frontShin = -6f, backThigh = -20f, backShin = 8f, hipsOffset = new Vector2(-0.04f, -0.04f) },
                strikePose = new BodyPose { name = "Swing1Strike", torso = -12f, head = -4f, frontUpperArm = 80f, frontForearm = 8f, backUpperArm = 70f, backForearm = 20f, frontThigh = 26f, frontShin = -14f, backThigh = -22f, backShin = 8f, hipsOffset = new Vector2(0.07f, -0.06f) },
            },
            // Combo hit 2: drop the bat low, then a rising backhand.
            new AttackMove
            {
                name = "Swing2",
                windupPose = new BodyPose { name = "Swing2Windup", torso = -8f, head = -2f, frontUpperArm = 30f, frontForearm = 15f, backUpperArm = 20f, backForearm = 30f, frontThigh = 22f, frontShin = -12f, backThigh = -16f, backShin = 6f, hipsOffset = new Vector2(0.03f, -0.07f) },
                strikePose = new BodyPose { name = "Swing2Strike", torso = 6f, head = 6f, frontUpperArm = 115f, frontForearm = 40f, backUpperArm = 105f, backForearm = 55f, frontThigh = 18f, frontShin = -8f, backThigh = -20f, backShin = 6f, hipsOffset = new Vector2(0.05f, -0.02f) },
            },
            // Finisher: bat raised high behind the head, then an overhead smash.
            new AttackMove
            {
                name = "Finisher",
                windupPose = new BodyPose { name = "FinisherWindup", torso = 18f, head = 8f, frontUpperArm = 140f, frontForearm = 55f, backUpperArm = 150f, backForearm = 45f, frontThigh = 10f, frontShin = -4f, backThigh = -14f, backShin = 4f, hipsOffset = new Vector2(-0.05f, 0.02f) },
                strikePose = new BodyPose { name = "FinisherStrike", torso = -22f, head = -10f, frontUpperArm = 60f, frontForearm = -5f, backUpperArm = 55f, backForearm = 5f, frontThigh = 34f, frontShin = -24f, backThigh = -24f, backShin = 10f, hipsOffset = new Vector2(0.12f, -0.1f) },
            },
        };
    }
}
