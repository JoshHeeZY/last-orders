using System;
using System.Collections;
using LastOrders.Core;
using LastOrders.Player;
using UnityEngine;

namespace LastOrders.Enemies
{
    /// <summary>
    /// A fight area. When the player walks in (or on level load, if enabled), the camera locks, the player is kept
    /// on screen, and enemies spawn in waves from off-screen. Waves can overlap. Clearing the last wave unlocks everything.
    /// Needs a trigger BoxCollider2D wide enough for the player to walk into.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class EncounterZone : MonoBehaviour
    {
        /// <summary>Which edge of the locked view enemies enter from.</summary>
        public enum SpawnSide { Left, Right, Alternate }

        /// <summary>A group of identical enemies within a wave.</summary>
        [Serializable]
        public class SpawnEntry
        {
            public EnemyAI enemyPrefab;
            [Min(1)] public int count = 1;
            public SpawnSide side = SpawnSide.Alternate;
        }

        /// <summary>Enemies that arrive together. The next wave starts once all of them are dead.</summary>
        [Serializable]
        public class Wave
        {
            public float delayBeforeWave = 0.75f;
            public float delayBetweenSpawns = 0.35f;
            [Tooltip("The next wave starts once this many enemies (or fewer) are left alive, so fights overlap. " +
                     "0 = wait until everyone is down. Ignored for the last wave.")]
            [Min(0)] public int startNextWaveWhenAliveAtOrBelow;
            public SpawnEntry[] spawns;
        }

        const string PlayerTag = "Player";

        [Tooltip("Start as soon as the level loads instead of waiting for the player to walk into the trigger.")]
        [SerializeField] bool startOnLevelLoad;
        [SerializeField] Wave[] waves;

        [Header("Placement")]
        [Tooltip("How far beyond the edge of the view enemies spawn.")]
        [SerializeField] float spawnOffscreenDistance = 1f;
        [Tooltip("How far inside the view edge the player (and enemy spots) are kept.")]
        [SerializeField] float screenEdgeMargin = 0.5f;

        bool hasStarted;
        int aliveCount;
        bool nextAlternateIsLeft = true;

        /// <summary>The encounter currently in progress, or null.</summary>
        public static EncounterZone Active { get; private set; }

        /// <summary>Fired when any encounter is cleared. Handy for HUD messages like "GO →".</summary>
        public static event Action<EncounterZone> AnyEncounterCleared;

        /// <summary>Fired when a wave begins: (wave number starting at 1, total waves).</summary>
        public event Action<int, int> WaveStarted;

        /// <summary>Fired once after the last wave is defeated.</summary>
        public event Action EncounterCleared;

        /// <summary>The wave in progress, starting at 1. 0 before the encounter starts.</summary>
        public int CurrentWave { get; private set; }

        /// <summary>Number of waves in this encounter.</summary>
        public int TotalWaves => waves != null ? waves.Length : 0;

        /// <summary>Enemies from this encounter still alive.</summary>
        public int AliveCount => aliveCount;

        void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Start()
        {
            if (!startOnLevelLoad) return;

            var player = GameObject.FindWithTag(PlayerTag);
            var playerController = player != null ? player.GetComponent<PlayerController>() : null;
            if (playerController != null) Begin(playerController);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var playerController = other.GetComponentInParent<PlayerController>();
            if (playerController == null || !playerController.CompareTag(PlayerTag)) return;

            Begin(playerController);
        }

        void Begin(PlayerController playerController)
        {
            if (hasStarted) return;

            hasStarted = true;
            StartCoroutine(RunEncounter(playerController));
        }

        IEnumerator RunEncounter(PlayerController playerController)
        {
            Active = this;

            var cameraController = CameraController.Instance;
            float centreX = transform.position.x;
            float halfWidth = cameraController != null ? cameraController.ViewHalfWidth : 0f;
            float arenaMinX = centreX - halfWidth + screenEdgeMargin;
            float arenaMaxX = centreX + halfWidth - screenEdgeMargin;

            if (cameraController != null) cameraController.LockAt(centreX);
            playerController.SetHorizontalLimits(arenaMinX, arenaMaxX);

            for (int waveIndex = 0; waveIndex < TotalWaves; waveIndex++)
            {
                Wave wave = waves[waveIndex];
                CurrentWave = waveIndex + 1;
                WaveStarted?.Invoke(CurrentWave, TotalWaves);

                yield return new WaitForSeconds(wave.delayBeforeWave);

                if (wave.spawns != null)
                {
                    foreach (var entry in wave.spawns)
                    {
                        if (entry.enemyPrefab == null) continue;
                        for (int i = 0; i < entry.count; i++)
                        {
                            Spawn(entry, playerController, centreX, halfWidth, arenaMinX, arenaMaxX);
                            yield return new WaitForSeconds(wave.delayBetweenSpawns);
                        }
                    }
                }

                bool isLastWave = waveIndex == TotalWaves - 1;
                int aliveThreshold = isLastWave ? 0 : wave.startNextWaveWhenAliveAtOrBelow;
                yield return new WaitUntil(() => aliveCount <= aliveThreshold);
            }

            // Overlapping waves can leave stragglers; the encounter only clears once everyone is down.
            yield return new WaitUntil(() => aliveCount <= 0);

            if (cameraController != null) cameraController.Unlock();
            playerController.ClearHorizontalLimits();
            Active = null;

            EncounterCleared?.Invoke();
            AnyEncounterCleared?.Invoke(this);
        }

        void Spawn(SpawnEntry entry, PlayerController playerController, float centreX, float halfWidth,
                   float arenaMinX, float arenaMaxX)
        {
            bool fromLeft = entry.side switch
            {
                SpawnSide.Left => true,
                SpawnSide.Right => false,
                _ => NextAlternateSide(),
            };

            float spawnX = fromLeft
                ? centreX - halfWidth - spawnOffscreenDistance
                : centreX + halfWidth + spawnOffscreenDistance;
            Vector2 depthLimits = playerController.DepthLimits;
            float spawnY = UnityEngine.Random.Range(depthLimits.x, depthLimits.y);

            EnemyAI enemy = Instantiate(entry.enemyPrefab, new Vector3(spawnX, spawnY, 0f), Quaternion.identity);
            enemy.SetArena(arenaMinX, arenaMaxX);
            enemy.Aggro();

            aliveCount++;
            enemy.Died += HandleEnemyDied;
        }

        bool NextAlternateSide()
        {
            bool fromLeft = nextAlternateIsLeft;
            nextAlternateIsLeft = !nextAlternateIsLeft;
            return fromLeft;
        }

        void HandleEnemyDied(EnemyAI enemy)
        {
            enemy.Died -= HandleEnemyDied;
            aliveCount--;
        }

        void OnDrawGizmos()
        {
            // Show where the camera will lock, using the main camera's current size and aspect.
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;

            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;
            Gizmos.color = new Color(1f, 0.85f, 0f, 0.6f);
            Gizmos.DrawWireCube(new Vector3(transform.position.x, cam.transform.position.y, 0f),
                                new Vector3(halfWidth * 2f, halfHeight * 2f, 0f));
        }
    }
}
