using UnityEngine;

namespace LastOrders.Cutscene
{
    /// <summary>
    /// Names a scene object so cutscene steps can refer to it by <see cref="ActorId"/>
    /// (characters, props, lights). Works on inactive objects too, so steps can switch them on.
    /// </summary>
    public class CutsceneActor : MonoBehaviour
    {
        [Tooltip("The name cutscene steps use for this object, e.g. \"Dazza\" or \"Headlights\".")]
        [SerializeField] string actorId;

        /// <summary>The name cutscene steps use for this object.</summary>
        public string ActorId => string.IsNullOrEmpty(actorId) ? name : actorId;
    }
}
