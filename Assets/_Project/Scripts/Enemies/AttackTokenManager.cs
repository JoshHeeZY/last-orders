using System.Collections.Generic;
using UnityEngine;

namespace LastOrders.Enemies
{
    /// <summary>
    /// Limits how many enemies may attack the player at the same time.
    /// Enemies ask for a token before moving in to strike; the rest wait at a distance.
    /// Put one on the GameSystems object.
    /// </summary>
    public class AttackTokenManager : MonoBehaviour
    {
        /// <summary>Side of the player an attacker stands on: left of the player.</summary>
        public const int LeftSide = -1;
        /// <summary>Side of the player an attacker stands on: right of the player.</summary>
        public const int RightSide = 1;

        const int DefaultMaxAttackers = 2;

        /// <summary>The manager in the current scene, or null if there isn't one.</summary>
        public static AttackTokenManager Instance { get; private set; }

        [Tooltip("How many enemies may be attacking the player at once.")]
        [Min(1)]
        [SerializeField] int maxAttackers = DefaultMaxAttackers;

        readonly Dictionary<EnemyAI, int> holderSides = new();
        readonly List<EnemyAI> staleHolders = new();

        /// <summary>How many enemies currently hold a token.</summary>
        public int HolderCount => holderSides.Count;

        /// <summary>The maximum number of simultaneous attackers.</summary>
        public int MaxAttackers => maxAttackers;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Asks for permission to attack. Returns true if the enemy holds (or already held) a token,
        /// and outputs which side of the player it should attack from.
        /// </summary>
        public bool TryAcquire(EnemyAI enemy, int preferredSide, out int side)
        {
            RemoveStaleHolders();

            if (holderSides.TryGetValue(enemy, out side)) return true;

            if (holderSides.Count >= maxAttackers)
            {
                side = preferredSide;
                return false;
            }

            side = PickSide(preferredSide);
            holderSides.Add(enemy, side);
            return true;
        }

        /// <summary>Gives the enemy's token back so another enemy can attack.</summary>
        public void Release(EnemyAI enemy) => holderSides.Remove(enemy);

        /// <summary>True if the enemy currently holds a token.</summary>
        public bool Holds(EnemyAI enemy) => holderSides.ContainsKey(enemy);

        // Prefer the side with fewer attackers so the player is flanked rather than stacked on one side.
        int PickSide(int preferredSide)
        {
            int leftCount = 0;
            int rightCount = 0;
            foreach (int takenSide in holderSides.Values)
            {
                if (takenSide == LeftSide) leftCount++;
                else rightCount++;
            }

            if (leftCount == rightCount) return preferredSide;
            return leftCount < rightCount ? LeftSide : RightSide;
        }

        void RemoveStaleHolders()
        {
            staleHolders.Clear();
            foreach (var holder in holderSides.Keys)
                if (holder == null || !holder.isActiveAndEnabled) staleHolders.Add(holder);

            foreach (var holder in staleHolders) holderSides.Remove(holder);
        }
    }
}
