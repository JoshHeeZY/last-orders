using System.Collections;
using LastOrders.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace LastOrders.Cutscene
{
    /// <summary>
    /// The cutscene overlay: a dialogue box along the bottom with a speaker tag and typewriter text,
    /// cinematic letterbox bars, a black fade and a "hold to skip" hint.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class CutsceneUI : MonoBehaviour
    {
        const string DialogueHiddenClass = "dialogue-box--hidden";
        const string LetterboxHiddenClass = "letterbox--hidden";
        const string ArrowHiddenClass = "continue-arrow--hidden";
        const string ArrowBobClass = "continue-arrow--bob";
        const string SkipActiveClass = "skip-hint--active";
        const string TestSkipHiddenClass = "test-skip-button--hidden";
        const string HiddenTextTag = "<alpha=#00>";
        const long ArrowBobIntervalMs = 450;
        const float FullPercent = 100f;

        [Tooltip("Letters typed per second.")]
        [SerializeField] float charactersPerSecond = 40f;
        [Tooltip("Extra pause after these characters, in seconds.")]
        [SerializeField] float punctuationPause = 0.18f;
        [SerializeField] string pauseCharacters = ".,!?…";

        VisualElement dialogueBox;
        Label speakerLabel;
        Label dialogueLabel;
        VisualElement continueArrow;
        VisualElement letterboxTop;
        VisualElement letterboxBottom;
        VisualElement skipHint;
        VisualElement skipFill;
        VisualElement fade;
        Button testSkipButton;

        /// <summary>Fired when the testing-only skip button is clicked.</summary>
        public event System.Action TestSkipClicked;

        /// <summary>Current black fade opacity (0 = clear, 1 = black).</summary>
        public float FadeAmount { get; private set; } = 1f;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            dialogueBox = root.Q("dialogue-box");
            speakerLabel = root.Q<Label>("speaker");
            dialogueLabel = root.Q<Label>("dialogue-text");
            continueArrow = root.Q("continue-arrow");
            letterboxTop = root.Q("letterbox-top");
            letterboxBottom = root.Q("letterbox-bottom");
            skipHint = root.Q("skip-hint");
            skipFill = root.Q("skip-fill");
            fade = root.Q("fade");
            testSkipButton = root.Q<Button>("test-skip-button");
            if (testSkipButton != null) testSkipButton.clicked += HandleTestSkipClicked;

            continueArrow.schedule.Execute(() => continueArrow.ToggleInClassList(ArrowBobClass)).Every(ArrowBobIntervalMs);
            SetFade(FadeAmount);
            SetSkipProgress(0f);
        }

        void OnDisable()
        {
            if (testSkipButton != null) testSkipButton.clicked -= HandleTestSkipClicked;
        }

        void HandleTestSkipClicked() => TestSkipClicked?.Invoke();

        /// <summary>Shows or hides the testing-only skip button.</summary>
        public void SetTestSkipButtonVisible(bool visible)
        {
            testSkipButton?.EnableInClassList(TestSkipHiddenClass, !visible);
        }

        /// <summary>
        /// Types out <paramref name="text"/> under <paramref name="speaker"/>'s name, then waits for confirm.
        /// Pressing confirm while typing shows the whole line at once.
        /// </summary>
        public IEnumerator Say(string speaker, string text)
        {
            speakerLabel.text = speaker;
            speakerLabel.style.display = string.IsNullOrEmpty(speaker) ? DisplayStyle.None : DisplayStyle.Flex;
            continueArrow.AddToClassList(ArrowHiddenClass);
            dialogueBox.RemoveFromClassList(DialogueHiddenClass);
            text ??= string.Empty;

            float shown = 0f;
            int visibleCount = 0;
            float pauseLeft = 0f;
            ShowTyped(text, 0);
            // Skip the frame the previous line was confirmed on, so one press doesn't do two things.
            yield return null;

            while (visibleCount < text.Length)
            {
                if (GameInput.ConfirmPressed())
                {
                    visibleCount = text.Length;
                    ShowTyped(text, visibleCount);
                    yield return null;
                    break;
                }

                if (pauseLeft > 0f) pauseLeft -= Time.deltaTime;
                else shown += charactersPerSecond * Time.deltaTime;

                int target = Mathf.Min(text.Length, Mathf.FloorToInt(shown));
                if (target > visibleCount)
                {
                    visibleCount = target;
                    ShowTyped(text, visibleCount);
                    if (pauseCharacters.IndexOf(text[visibleCount - 1]) >= 0) pauseLeft = punctuationPause;
                }
                yield return null;
            }

            continueArrow.RemoveFromClassList(ArrowHiddenClass);
            while (!GameInput.ConfirmPressed()) yield return null;
            continueArrow.AddToClassList(ArrowHiddenClass);
        }

        /// <summary>Hides the dialogue box.</summary>
        public void HideDialogue() => dialogueBox.AddToClassList(DialogueHiddenClass);

        /// <summary>Slides the cinematic bars in or out.</summary>
        public void SetLetterbox(bool visible)
        {
            letterboxTop.EnableInClassList(LetterboxHiddenClass, !visible);
            letterboxBottom.EnableInClassList(LetterboxHiddenClass, !visible);
        }

        /// <summary>Sets the black fade opacity (0 = clear, 1 = black).</summary>
        public void SetFade(float amount)
        {
            FadeAmount = Mathf.Clamp01(amount);
            fade.style.opacity = FadeAmount;
        }

        /// <summary>Blends the black fade to <paramref name="amount"/> over <paramref name="duration"/> seconds.</summary>
        public IEnumerator FadeTo(float amount, float duration)
        {
            float start = FadeAmount;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(start, amount, elapsed / duration));
                yield return null;
            }
            SetFade(amount);
        }

        /// <summary>Fills the skip bar (0 to 1) and highlights the hint while skip is held.</summary>
        public void SetSkipProgress(float progress)
        {
            skipFill.style.width = Length.Percent(Mathf.Clamp01(progress) * FullPercent);
            skipHint.EnableInClassList(SkipActiveClass, progress > 0f);
        }

        /// <summary>Shows the first <paramref name="count"/> letters; the rest stay in place but invisible so lines don't re-wrap.</summary>
        void ShowTyped(string text, int count)
        {
            dialogueLabel.text = count >= text.Length
                ? text
                : text.Substring(0, count) + HiddenTextTag + text.Substring(count);
        }
    }
}
