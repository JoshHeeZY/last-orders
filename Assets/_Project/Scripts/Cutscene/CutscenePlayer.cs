using System.Collections;
using System.Collections.Generic;
using LastOrders.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LastOrders.Cutscene
{
    /// <summary>
    /// Plays a <see cref="CutsceneData"/> step by step: dialogue, character poses and walks,
    /// camera moves, fades, shakes and lights. Steps find scene objects through <see cref="CutsceneActor"/>.
    /// Holding skip (Escape / Start) jumps to the end. When finished it loads the cutscene's next scene.
    /// </summary>
    public class CutscenePlayer : MonoBehaviour
    {
        const float SkipFadeTime = 0.35f;
        const float EndFadeTime = 0.6f;

        [SerializeField] CutsceneData cutscene;
        [SerializeField] CutsceneUI cutsceneUI;
        [Tooltip("Camera moved by Camera steps. Defaults to the main camera.")]
        [SerializeField] Camera cutsceneCamera;
        [Tooltip("Plays Sound steps. Optional.")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] bool playOnStart = true;
        [Tooltip("Seconds skip must be held to skip the cutscene.")]
        [SerializeField] float skipHoldTime = 1f;
        [Tooltip("Testing aid: show a SKIP button and allow Tab to skip instantly. Only works in the editor and development builds.")]
        [SerializeField] bool enableTestSkip = true;

        readonly Dictionary<string, CutsceneActor> actors = new();
        Vector3 cameraBasePosition;
        float shakeTimeLeft;
        float shakeStrength;
        float skipHeldTime;
        bool isPlaying;
        bool isFinishing;

        // Never available to players in release builds.
        bool TestSkipAvailable => enableTestSkip && (Application.isEditor || Debug.isDebugBuild);

        void Awake()
        {
            if (cutsceneCamera == null) cutsceneCamera = Camera.main;
            if (cutsceneCamera != null) cameraBasePosition = cutsceneCamera.transform.position;

            foreach (CutsceneActor actor in FindObjectsByType<CutsceneActor>(FindObjectsInactive.Include))
            {
                if (!actors.TryAdd(actor.ActorId, actor))
                    Debug.LogWarning($"Two cutscene actors are called '{actor.ActorId}'. Only the first will be used.", actor);
            }
        }

        void Start()
        {
            cutsceneUI.SetTestSkipButtonVisible(TestSkipAvailable);
            if (TestSkipAvailable) cutsceneUI.TestSkipClicked += SkipNow;

            if (playOnStart) Play();
        }

        void OnDestroy()
        {
            if (cutsceneUI != null) cutsceneUI.TestSkipClicked -= SkipNow;
        }

        void Update()
        {
            if (!isPlaying || isFinishing) return;

            if (TestSkipAvailable && GameInput.TestSkipPressed())
            {
                SkipNow();
                return;
            }

            skipHeldTime = GameInput.SkipHeld() ? skipHeldTime + Time.unscaledDeltaTime : 0f;
            cutsceneUI.SetSkipProgress(skipHeldTime / skipHoldTime);
            if (skipHeldTime >= skipHoldTime) Finish(SkipFadeTime);
        }

        /// <summary>Skips straight to the end of the cutscene (testing button / Tab).</summary>
        public void SkipNow() => Finish(SkipFadeTime);

        void LateUpdate()
        {
            if (cutsceneCamera == null) return;

            Vector3 shake = Vector3.zero;
            if (shakeTimeLeft > 0f)
            {
                shakeTimeLeft -= Time.unscaledDeltaTime;
                shake = (Vector3)(Random.insideUnitCircle * shakeStrength);
            }
            cutsceneCamera.transform.position = cameraBasePosition + shake;
        }

        /// <summary>Starts the cutscene from the first step.</summary>
        public void Play()
        {
            if (isPlaying || cutscene == null) return;
            StartCoroutine(PlayRoutine());
        }

        IEnumerator PlayRoutine()
        {
            isPlaying = true;
            foreach (CutsceneStep step in cutscene.steps)
            {
                if (step.waitForCompletion) yield return RunStep(step);
                else StartCoroutine(RunStep(step));
            }
            Finish(EndFadeTime);
        }

        /// <summary>Stops any running steps, fades to black and loads the next scene.</summary>
        void Finish(float fadeTime)
        {
            if (isFinishing) return;
            isFinishing = true;

            StopAllCoroutines();
            foreach (CutsceneActor actor in actors.Values)
                if (actor != null && actor.TryGetComponent(out CharacterPoser poser)) poser.StopAllCoroutines();

            cutsceneUI.SetSkipProgress(0f);
            cutsceneUI.SetTestSkipButtonVisible(false);
            cutsceneUI.HideDialogue();
            // Runs on the UI's component because StopAllCoroutines above would stop it here.
            cutsceneUI.StartCoroutine(FadeOutAndLoad(fadeTime));
        }

        IEnumerator FadeOutAndLoad(float fadeTime)
        {
            yield return cutsceneUI.FadeTo(1f, fadeTime);
            if (!string.IsNullOrEmpty(cutscene.nextSceneName)) SceneManager.LoadScene(cutscene.nextSceneName);
        }

        IEnumerator RunStep(CutsceneStep step)
        {
            switch (step.type)
            {
                case CutsceneStepType.Dialogue:
                    yield return cutsceneUI.Say(step.speaker, step.text);
                    break;

                case CutsceneStepType.HideDialogue:
                    cutsceneUI.HideDialogue();
                    break;

                case CutsceneStepType.Pose:
                    if (TryGetPoser(step, out CharacterPoser posed))
                    {
                        posed.SetPose(step.poseName, step.duration);
                        yield return new WaitForSeconds(step.duration);
                    }
                    break;

                case CutsceneStepType.WalkTo:
                    if (TryGetPoser(step, out CharacterPoser walker))
                        yield return walker.StartCoroutine(walker.WalkTo(step.position, step.value));
                    break;

                case CutsceneStepType.MoveTo:
                    if (TryGetActor(step, out CutsceneActor mover))
                        yield return MoveActor(mover.transform, step.position, step.duration);
                    break;

                case CutsceneStepType.Face:
                    if (TryGetPoser(step, out CharacterPoser turner)) turner.Face(step.value);
                    break;

                case CutsceneStepType.SetActive:
                    if (TryGetActor(step, out CutsceneActor toggled)) toggled.gameObject.SetActive(step.flag);
                    break;

                case CutsceneStepType.Wait:
                    yield return new WaitForSeconds(step.duration);
                    break;

                case CutsceneStepType.Camera:
                    yield return MoveCamera(step.position, step.value, step.duration);
                    break;

                case CutsceneStepType.Fade:
                    yield return cutsceneUI.FadeTo(step.value, step.duration);
                    break;

                case CutsceneStepType.Shake:
                    shakeStrength = step.value;
                    shakeTimeLeft = step.duration;
                    break;

                case CutsceneStepType.LightIntensity:
                    if (TryGetActor(step, out CutsceneActor lit) && lit.TryGetComponent(out Light2D light2D))
                        yield return BlendLight(light2D, step.value, step.duration);
                    break;

                case CutsceneStepType.Letterbox:
                    cutsceneUI.SetLetterbox(step.flag);
                    break;

                case CutsceneStepType.Sound:
                    if (audioSource != null && step.sound != null) audioSource.PlayOneShot(step.sound);
                    break;
            }
        }

        IEnumerator MoveActor(Transform target, Vector2 destination, float duration)
        {
            Vector3 start = target.position;
            Vector3 end = new(destination.x, destination.y, start.z);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                target.position = Vector3.Lerp(start, end, SmoothStep(elapsed / duration));
                yield return null;
            }
            target.position = end;
        }

        IEnumerator MoveCamera(Vector2 destination, float orthographicSize, float duration)
        {
            if (cutsceneCamera == null) yield break;

            Vector3 start = cameraBasePosition;
            Vector3 end = new(destination.x, destination.y, start.z);
            float startSize = cutsceneCamera.orthographicSize;
            float endSize = orthographicSize > 0f ? orthographicSize : startSize;

            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = SmoothStep(elapsed / duration);
                cameraBasePosition = Vector3.Lerp(start, end, t);
                cutsceneCamera.orthographicSize = Mathf.Lerp(startSize, endSize, t);
                yield return null;
            }
            cameraBasePosition = end;
            cutsceneCamera.orthographicSize = endSize;
        }

        static IEnumerator BlendLight(Light2D light2D, float intensity, float duration)
        {
            float start = light2D.intensity;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                light2D.intensity = Mathf.Lerp(start, intensity, elapsed / duration);
                yield return null;
            }
            light2D.intensity = intensity;
        }

        bool TryGetActor(CutsceneStep step, out CutsceneActor actor)
        {
            if (step.actorId != null && actors.TryGetValue(step.actorId, out actor) && actor != null) return true;
            Debug.LogWarning($"Cutscene step {step.type}: no actor called '{step.actorId}'.", this);
            actor = null;
            return false;
        }

        bool TryGetPoser(CutsceneStep step, out CharacterPoser poser)
        {
            poser = null;
            if (!TryGetActor(step, out CutsceneActor actor)) return false;
            if (actor.TryGetComponent(out poser)) return true;
            Debug.LogWarning($"Cutscene step {step.type}: '{step.actorId}' has no CharacterPoser.", actor);
            return false;
        }

        static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
