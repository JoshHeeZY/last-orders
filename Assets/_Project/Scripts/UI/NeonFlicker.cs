using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace LastOrders.UI
{
    /// <summary>
    /// Makes UI Toolkit labels buzz like a dodgy neon pub sign: every few seconds the
    /// named elements cut out for a quick burst of flickers, then come back on.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class NeonFlicker : MonoBehaviour
    {
        const string DimClass = "neon--dim";

        [Tooltip("Names of the elements that should flicker.")]
        [SerializeField] string[] elementNames = { "title" };
        [Tooltip("Random wait between flicker bursts, in seconds (min, max).")]
        [SerializeField] Vector2 burstInterval = new(1.5f, 5f);
        [Tooltip("How many on/off flickers happen in one burst (min, max).")]
        [SerializeField] Vector2Int flickersPerBurst = new(2, 6);
        [Tooltip("How long each off or on blink lasts, in seconds (min, max).")]
        [SerializeField] Vector2 blinkDuration = new(0.03f, 0.09f);

        VisualElement[] targets;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            targets = new VisualElement[elementNames.Length];
            for (int i = 0; i < elementNames.Length; i++) targets[i] = root.Q(elementNames[i]);
            StartCoroutine(FlickerLoop());
        }

        void OnDisable() => SetDim(false);

        IEnumerator FlickerLoop()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(Random.Range(burstInterval.x, burstInterval.y));

                int flickers = Random.Range(flickersPerBurst.x, flickersPerBurst.y + 1);
                for (int i = 0; i < flickers; i++)
                {
                    SetDim(true);
                    yield return new WaitForSecondsRealtime(Random.Range(blinkDuration.x, blinkDuration.y));
                    SetDim(false);
                    yield return new WaitForSecondsRealtime(Random.Range(blinkDuration.x, blinkDuration.y));
                }
            }
        }

        void SetDim(bool isDim)
        {
            if (targets == null) return;
            foreach (var target in targets) target?.EnableInClassList(DimClass, isDim);
        }
    }
}
