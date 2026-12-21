using System;
using System.Collections;
using System.Collections.Generic;
using LastOrders.Combat;
using LastOrders.Data;
using LastOrders.Player;
using UnityEngine;

namespace LastOrders.Enemies
{
    /// <summary>
    /// A basic brawler who walks up beside you, lines up on your lane, and swings (or charges).
    /// State machine: Idle > Chase / Wait > Attack, with Hurt and Dead.
    /// Only enemies holding an attack token (see <see cref="AttackTokenManager"/>) move in to attack;
    /// the rest wait around the player at a distance.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(HitReaction))]
    public class EnemyAI : MonoBehaviour
    {
        enum State { Idle, Chase, Wait, Attack, Hurt, Dead }

        const float ArrivalThreshold = 0.05f;
        const float FacingDeadZone = 0.05f;
        const float StandOffFactor = 0.8f;          // how close to stand relative to attack reach
        const float ReachSafetyMargin = 0.15f;
        const float HurtAttackDelay = 0.4f;         // no instant revenge punch
        const float CrossingLaneOffset = 0.6f;      // step off the player's lane to walk around them
        const float CorpseKnockbackDelay = 0.3f;    // let the knockback play out before blinking
        const float CorpseBlinkRate = 15f;
        const float FullCircleRadians = Mathf.PI * 2f;

        [Header("Attack")]
        [SerializeField] WeaponData attack;
        [Tooltip("Set this to the Player layer.")]
        [SerializeField] LayerMask hittableLayers;
        [SerializeField] float attackCooldown = 1.2f;

        [Header("Movement")]
        [SerializeField] float moveSpeed = 2.5f;
        [SerializeField] float aggroRange = 8f;
        [Tooltip("How close in Y (lane) the player must be before we swing.")]
        [SerializeField] float laneTolerance = 0.2f;
        [SerializeField] float stopDeceleration = 20f;
        [SerializeField] Transform visual;

        [Header("Turn-taking (while waiting for an attack token)")]
        [SerializeField] float waitDistanceMin = 2.5f;
        [SerializeField] float waitDistanceMax = 3.5f;
        [Tooltip("Waiting enemies spread up/down the lanes by up to this much.")]
        [SerializeField] float waitLaneSpread = 0.8f;
        [SerializeField] float waitDriftAmplitude = 0.3f;
        [SerializeField] float waitDriftSpeed = 1.2f;
        [Range(0f, 1f)]
        [SerializeField] float waitMoveSpeedMultiplier = 0.6f;
        [SerializeField] float tokenRetryInterval = 0.3f;
        [Tooltip("Only ask for an attack token within this distance of the player, so far-away enemies don't hog turns.")]
        [SerializeField] float tokenRequestRange = 4.5f;
        [Tooltip("Further than this from their waiting spot, enemies walk at full speed instead of the slower wait speed.")]
        [SerializeField] float waitCatchUpDistance = 1.5f;

        [Header("Entering the fight")]
        [Tooltip("Speed multiplier while outside the encounter arena (i.e. running in from off-screen).")]
        [SerializeField] float entrySpeedMultiplier = 1.25f;

        [Header("Charge attack (optional, e.g. Footy lad)")]
        [Tooltip("Instead of swinging up close, wind up from a distance and dash along the lane.")]
        [SerializeField] bool usesChargeAttack;
        [SerializeField] float chargeStartDistance = 3.5f;
        [SerializeField] float chargeSpeed = 9f;
        [SerializeField] float chargeDistance = 5f;

        [Header("Death")]
        [SerializeField] float corpseTime = 1f;

        Rigidbody2D rb;
        Health health;
        HitReaction reaction;
        Transform player;
        Health playerHealth;
        PlayerController playerController;

        State state = State.Idle;
        int facing = -1;
        float nextAttackTime;
        Coroutine attackRoutine;
        readonly HashSet<IDamageable> hitThisSwing = new();

        bool hasToken;
        int attackSide = AttackTokenManager.LeftSide;
        float nextTokenRequestTime;
        float waitDistance;
        float waitLaneOffset;
        float driftPhase;
        bool isCharging;
        bool hasArena;
        Vector2 arenaLimits;

        /// <summary>Fired when this enemy dies. <see cref="EncounterZone"/> uses it to track waves.</summary>
        public event Action<EnemyAI> Died;

        // Close enough that the front of the hitbox will reach the player.
        float AttackReach => attack.hitboxOffset + attack.hitboxSize.x * 0.5f - ReachSafetyMargin;
        float StandOffDistance => usesChargeAttack ? chargeStartDistance : AttackReach * StandOffFactor;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            health = GetComponent<Health>();
            reaction = GetComponent<HitReaction>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            if (attack == null) attack = WeaponData.Default;

            waitDistance = UnityEngine.Random.Range(waitDistanceMin, waitDistanceMax);
            waitLaneOffset = UnityEngine.Random.Range(-waitLaneSpread, waitLaneSpread);
            driftPhase = UnityEngine.Random.value * FullCircleRadians;
        }

        void OnEnable()
        {
            health.OnHit += HandleHit;
            health.OnDeath += HandleDeath;
        }

        void OnDisable()
        {
            health.OnHit -= HandleHit;
            health.OnDeath -= HandleDeath;
            ReleaseToken();
        }

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                player = p.transform;
                playerHealth = p.GetComponent<Health>();
                playerController = p.GetComponent<PlayerController>();
            }
        }

        /// <summary>Starts chasing the player right away, regardless of aggro range (used by spawners).</summary>
        public void Aggro()
        {
            if (state == State.Idle) state = State.Chase;
        }

        /// <summary>Keeps this enemy's waiting and attack spots between <paramref name="minX"/> and <paramref name="maxX"/>.</summary>
        public void SetArena(float minX, float maxX)
        {
            hasArena = true;
            arenaLimits = new Vector2(minX, maxX);
        }

        void Update()
        {
            if (state == State.Dead) return;

            if (state == State.Hurt && !reaction.IsStunned) state = State.Chase;

            bool playerAlive = player != null && (playerHealth == null || !playerHealth.IsDead);

            if (state == State.Idle && playerAlive &&
                Vector2.Distance(transform.position, player.position) < aggroRange)
                state = State.Chase;

            if (state != State.Chase && state != State.Wait) return;

            if (!playerAlive)
            {
                ReleaseToken();
                state = State.Idle;
                return;
            }

            Vector2 toPlayer = player.position - transform.position;
            if (Mathf.Abs(toPlayer.x) > FacingDeadZone) SetFacing(toPlayer.x > 0f ? 1 : -1);

            bool closeEnoughForToken = toPlayer.magnitude <= tokenRequestRange;
            if (!hasToken && closeEnoughForToken && Time.time >= nextTokenRequestTime)
            {
                nextTokenRequestTime = Time.time + tokenRetryInterval;
                hasToken = TryAcquireToken();
            }

            state = hasToken ? State.Chase : State.Wait;
            if (!hasToken) return;

            if (IsInAttackPosition(toPlayer) && Time.time >= nextAttackTime)
                attackRoutine = StartCoroutine(Attack());
        }

        void FixedUpdate()
        {
            if (isCharging)
            {
                rb.linearVelocity = new Vector2(facing * chargeSpeed, 0f);
                return;
            }

            if (player != null && state == State.Chase)
                MoveTowards(AttackSpot(), moveSpeed * EntryBoost());
            else if (player != null && state == State.Wait)
                MoveTowards(WaitSpot(), WaitMoveSpeed());
            else
                rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero,
                                                        stopDeceleration * Time.fixedDeltaTime);
        }

        // Sprint in from off-screen so new arrivals join the fight quickly.
        float EntryBoost()
        {
            bool outsideArena = hasArena && (rb.position.x < arenaLimits.x || rb.position.x > arenaLimits.y);
            return outsideArena ? entrySpeedMultiplier : 1f;
        }

        // Slow, menacing shuffle near the waiting spot; full speed when far away from it.
        float WaitMoveSpeed()
        {
            bool farFromSpot = Vector2.Distance(rb.position, WaitSpot()) > waitCatchUpDistance;
            float speed = farFromSpot ? moveSpeed : moveSpeed * waitMoveSpeedMultiplier;
            return speed * EntryBoost();
        }

        bool IsInAttackPosition(Vector2 toPlayer)
        {
            if (Mathf.Abs(toPlayer.y) > laneTolerance) return false;
            float maxDistance = usesChargeAttack ? chargeStartDistance + laneTolerance : AttackReach;
            return Mathf.Abs(toPlayer.x) <= maxDistance;
        }

        void MoveTowards(Vector2 spot, float speed)
        {
            Vector2 toSpot = spot - rb.position;
            rb.linearVelocity = toSpot.magnitude > ArrivalThreshold ? toSpot.normalized * speed : Vector2.zero;
        }

        // Stand BESIDE the player on the same lane, on the side our token assigned.
        Vector2 AttackSpot()
        {
            float spotX = player.position.x + attackSide * StandOffDistance;
            if (hasArena && (spotX < arenaLimits.x || spotX > arenaLimits.y))
            {
                attackSide = -attackSide; // the assigned side is off-screen: use the other one
                spotX = player.position.x + attackSide * StandOffDistance;
            }

            float spotY = player.position.y;
            bool onWrongSide = Mathf.Sign(rb.position.x - player.position.x) != attackSide;
            if (onWrongSide) spotY = ClampToFloor(player.position.y + CrossingLaneOffset * DirectionTowardsFloorCentre());

            return new Vector2(spotX, spotY);
        }

        // Hang back at a distance on our current side, drifting a little so we don't look frozen.
        Vector2 WaitSpot()
        {
            int currentSide = rb.position.x < player.position.x ? AttackTokenManager.LeftSide : AttackTokenManager.RightSide;
            int waitSide = currentSide;
            float drift = Mathf.Sin(Time.time * waitDriftSpeed + driftPhase) * waitDriftAmplitude;
            float spotX = player.position.x + waitSide * (waitDistance + drift);

            if (hasArena)
            {
                if (spotX < arenaLimits.x || spotX > arenaLimits.y)
                {
                    waitSide = -waitSide; // no room on this side: wait on the other one
                    spotX = player.position.x + waitSide * (waitDistance + drift);
                }
                spotX = Mathf.Clamp(spotX, arenaLimits.x, arenaLimits.y);
            }

            float laneOffset = waitLaneOffset;
            bool mustCrossPlayer = waitSide != currentSide;
            if (mustCrossPlayer && Mathf.Abs(laneOffset) < CrossingLaneOffset)
                laneOffset = CrossingLaneOffset * DirectionTowardsFloorCentre();

            return new Vector2(spotX, ClampToFloor(player.position.y + laneOffset));
        }

        float DirectionTowardsFloorCentre()
        {
            if (playerController == null) return 1f;
            Vector2 limits = playerController.DepthLimits;
            float floorCentre = (limits.x + limits.y) * 0.5f;
            return player.position.y > floorCentre ? -1f : 1f;
        }

        float ClampToFloor(float y)
        {
            if (playerController == null) return y;
            Vector2 limits = playerController.DepthLimits;
            return Mathf.Clamp(y, limits.x, limits.y);
        }

        bool TryAcquireToken()
        {
            int preferredSide = transform.position.x < player.position.x
                ? AttackTokenManager.LeftSide
                : AttackTokenManager.RightSide;

            var manager = AttackTokenManager.Instance;
            if (manager == null)
            {
                attackSide = preferredSide; // no manager in the scene: everyone may attack
                return true;
            }

            return manager.TryAcquire(this, preferredSide, out attackSide);
        }

        void ReleaseToken()
        {
            if (hasToken && AttackTokenManager.Instance != null) AttackTokenManager.Instance.Release(this);
            hasToken = false;
        }

        IEnumerator Attack()
        {
            state = State.Attack;

            // The windup is the "tell": players need time to see it coming.
            yield return new WaitForSeconds(attack.windup);

            hitThisSwing.Clear();
            HitInfo hit = attack.ToHitInfo(facing, gameObject);

            if (usesChargeAttack)
            {
                isCharging = true;
                float chargeEnd = Time.time + chargeDistance / chargeSpeed;
                while (Time.time < chargeEnd && IsInsideArena())
                {
                    SwingHitbox(hit);
                    yield return null;
                }
                isCharging = false;
            }
            else
            {
                float activeEnd = Time.time + attack.active;
                do
                {
                    SwingHitbox(hit);
                    yield return null;
                } while (Time.time < activeEnd);
            }

            yield return new WaitForSeconds(attack.recovery);

            nextAttackTime = Time.time + attackCooldown;
            nextTokenRequestTime = nextAttackTime; // give the others a turn before asking again
            ReleaseToken();
            attackRoutine = null;
            if (state == State.Attack) state = State.Wait;
        }

        void SwingHitbox(HitInfo hit)
        {
            CombatUtils.HitBox(attack.HitboxCenter(transform.position, facing), attack.hitboxSize,
                               hittableLayers, hit, gameObject, hitThisSwing);
        }

        bool IsInsideArena()
        {
            if (!hasArena) return true;
            float x = rb.position.x;
            return facing > 0 ? x < arenaLimits.y : x > arenaLimits.x;
        }

        void HandleHit(HitInfo _)
        {
            if (state == State.Dead) return;
            CancelAttack();
            ReleaseToken();
            state = State.Hurt;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + HurtAttackDelay);
            nextTokenRequestTime = nextAttackTime;
        }

        void HandleDeath()
        {
            CancelAttack();
            ReleaseToken();
            state = State.Dead;
            foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
            Died?.Invoke(this);
            StartCoroutine(FadeAndDestroy());
        }

        void CancelAttack()
        {
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            isCharging = false;
        }

        IEnumerator FadeAndDestroy()
        {
            yield return new WaitForSeconds(CorpseKnockbackDelay);
            var renderers = GetComponentsInChildren<SpriteRenderer>();
            for (float t = 0f; t < corpseTime; t += Time.deltaTime)
            {
                bool visible = Mathf.FloorToInt(t * CorpseBlinkRate) % 2 == 0; // classic arcade blink
                foreach (var r in renderers) r.enabled = visible;
                yield return null;
            }
            Destroy(gameObject);
        }

        void SetFacing(int direction)
        {
            facing = direction;
            Transform t = visual != null ? visual : transform;
            Vector3 s = t.localScale;
            s.x = Mathf.Abs(s.x) * direction;
            t.localScale = s;
        }

        void OnDrawGizmosSelected()
        {
            var a = attack != null ? attack : WeaponData.Default;
            CombatUtils.DrawBoxGizmo(a.HitboxCenter(transform.position, facing), a.hitboxSize, new Color(1f, 0.5f, 0f));
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, aggroRange);

            if (player != null)
            {
                // Where this enemy hangs back while it waits for a token.
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(player.position, waitDistanceMin);
                Gizmos.DrawWireSphere(player.position, waitDistanceMax);
            }
        }
    }
}
