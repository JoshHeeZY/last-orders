using UnityEngine;

namespace LastOrders.Core
{
    /// <summary>
    /// Smoothly follows the player left/right and handles screen shake.
    /// Can be locked to a fixed X during fights (see <see cref="LockAt"/>).
    /// Put this on the Main Camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [SerializeField] Transform target;
        [SerializeField] float smoothTime = 0.15f;
        [SerializeField] float offsetX = 0f;
        [Tooltip("Beat 'em ups usually only scroll sideways. Turn on to follow up/down too.")]
        [SerializeField] bool followY = false;
        [SerializeField] float offsetY = 1f;

        Camera cam;
        Vector3 basePosition;
        Vector3 velocity;
        float shakeTimeLeft;
        float shakeStrength;
        bool isLocked;
        float lockedCenterX;

        /// <summary>True while the camera is locked for a fight.</summary>
        public bool IsLocked => isLocked;

        /// <summary>Half the visible width of the view in world units.</summary>
        public float ViewHalfWidth => cam.orthographicSize * cam.aspect;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            basePosition = transform.position;
        }

        void LateUpdate()
        {
            float desiredX = isLocked ? lockedCenterX : (target != null ? target.position.x + offsetX : basePosition.x);
            float desiredY = !isLocked && followY && target != null ? target.position.y + offsetY : basePosition.y;
            Vector3 desired = new(desiredX, desiredY, basePosition.z);
            basePosition = Vector3.SmoothDamp(basePosition, desired, ref velocity, smoothTime);

            Vector3 shake = Vector3.zero;
            if (shakeTimeLeft > 0f)
            {
                shakeTimeLeft -= Time.unscaledDeltaTime; // keeps shaking during hit-stop
                shake = (Vector3)(Random.insideUnitCircle * shakeStrength);
            }

            transform.position = basePosition + shake;
        }

        /// <summary>Stops following the target and holds the view centred on <paramref name="centerX"/>.</summary>
        public void LockAt(float centerX)
        {
            isLocked = true;
            lockedCenterX = centerX;
        }

        /// <summary>Resumes following the target.</summary>
        public void Unlock() => isLocked = false;

        /// <summary>Starts a screen shake. Stronger shakes override weaker ones already playing.</summary>
        public static void Shake(float strength, float duration = 0.12f)
        {
            if (Instance == null || strength <= 0f) return;
            Instance.shakeStrength = Instance.shakeTimeLeft > 0f
                ? Mathf.Max(Instance.shakeStrength, strength)
                : strength;
            Instance.shakeTimeLeft = Mathf.Max(Instance.shakeTimeLeft, duration);
        }
    }
}
