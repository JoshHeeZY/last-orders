using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastOrders.Core
{
    /// <summary>
    /// Makes a 2D light buzz like a failing street lamp: a slight constant shimmer,
    /// plus the odd burst where it cuts out and stutters back on.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class Light2DFlicker : MonoBehaviour
    {
        [Tooltip("Random brightness wobble as a fraction of the base intensity.")]
        [SerializeField] float shimmerAmount = 0.06f;
        [Tooltip("Random wait between cut-outs, in seconds (min, max).")]
        [SerializeField] Vector2 cutOutInterval = new(3f, 8f);
        [Tooltip("How many stutters happen in one cut-out (min, max).")]
        [SerializeField] Vector2Int stuttersPerCutOut = new(2, 5);
        [Tooltip("How long each stutter lasts, in seconds (min, max).")]
        [SerializeField] Vector2 stutterTime = new(0.04f, 0.12f);
        [Tooltip("Brightness during a cut-out, as a fraction of the base intensity.")]
        [SerializeField] float cutOutBrightness = 0.15f;
        [Tooltip("Optional sprites (bulb, glow) dimmed along with the light.")]
        [SerializeField] SpriteRenderer[] linkedSprites;

        Light2D lamp;
        float baseIntensity;
        Color[] linkedBaseColors;
        bool isCutOut;

        void Awake()
        {
            lamp = GetComponent<Light2D>();
            baseIntensity = lamp.intensity;
            linkedBaseColors = new Color[linkedSprites.Length];
            for (int i = 0; i < linkedSprites.Length; i++) linkedBaseColors[i] = linkedSprites[i].color;
        }

        void OnEnable() => StartCoroutine(CutOutLoop());

        void Update()
        {
            if (!isCutOut) SetBrightness(1f + Random.Range(-shimmerAmount, shimmerAmount));
        }

        IEnumerator CutOutLoop()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(Random.Range(cutOutInterval.x, cutOutInterval.y));

                isCutOut = true;
                int stutters = Random.Range(stuttersPerCutOut.x, stuttersPerCutOut.y + 1);
                for (int i = 0; i < stutters; i++)
                {
                    SetBrightness(cutOutBrightness);
                    yield return new WaitForSecondsRealtime(Random.Range(stutterTime.x, stutterTime.y));
                    SetBrightness(1f);
                    yield return new WaitForSecondsRealtime(Random.Range(stutterTime.x, stutterTime.y));
                }
                isCutOut = false;
            }
        }

        void SetBrightness(float fraction)
        {
            lamp.intensity = baseIntensity * fraction;
            for (int i = 0; i < linkedSprites.Length; i++)
            {
                Color color = linkedBaseColors[i];
                color.a *= Mathf.Clamp01(fraction);
                linkedSprites[i].color = color;
            }
        }
    }
}
