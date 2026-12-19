using System;
using LastOrders.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace LastOrders.UI
{
    /// <summary>
    /// Drives the main menu: a "press any key" title screen, then a menu panel with
    /// Start, Options, Credits and Quit. Picking an option makes Dazza grab his bat and
    /// smash it (splinters, flash, shake) before the option runs. Escape or gamepad B goes back.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuController : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string PanelHiddenClass = "menu-panel--hidden";
        const string PromptDimClass = "press-prompt--dim";
        const string SmashedClass = "menu-button--smashed";
        const string FlashShowClass = "impact-flash--show";
        const string SplinterClass = "splinter";
        const long PromptPulseIntervalMs = 900;
        const long FocusDelayMs = 50;
        const long FlashDurationMs = 60;
        const long SplinterLaunchDelayMs = 16;
        const long SplinterLifetimeMs = 520;
        const long PanelShakeStepMs = 16;
        const int PanelShakeSteps = 10;
        const float PanelShakePixels = 8f;
        const int SplinterCount = 14;
        const float SplinterMinDistance = 90f;
        const float SplinterMaxDistance = 260f;
        const float SplinterMaxSpin = 540f;
        const float SplinterSpreadFraction = 0.8f;
        const float SplinterDropPixels = 80f;
        const float MillisecondsPerSecond = 1000f;
        const float AimInsetPixels = 40f;

        static readonly Color[] SplinterColors =
        {
            new(0.9f, 0.88f, 0.82f),
            new(0.55f, 0.05f, 0.05f),
            new(0.45f, 0.3f, 0.18f),
        };

        enum MenuScreen { Title, Main, Options, Credits }

        [Tooltip("Scene loaded when the player picks Start.")]
        [SerializeField] string gameSceneName = "TestPub";
        [Tooltip("Dazza on the menu. If empty, options run straight away without a swing.")]
        [SerializeField] MenuBatSwing batSwing;
        [Tooltip("Seconds between the bat connecting and the option running.")]
        [SerializeField] float delayAfterImpact = 0.4f;
        [SerializeField] float impactShakeStrength = 0.2f;
        [SerializeField] float impactShakeDuration = 0.16f;
        [SerializeField] float impactHitStop = 0.07f;

        VisualElement root;
        VisualElement pressPrompt;
        VisualElement menuPanel;
        VisualElement mainPanel;
        VisualElement optionsPanel;
        VisualElement creditsPanel;
        VisualElement impactFlash;
        Button startButton;
        Button optionsButton;
        Button creditsButton;
        Button quitButton;
        Button optionsBackButton;
        Button creditsBackButton;
        Slider volumeSlider;
        Toggle fullscreenToggle;

        /// <summary>False if Dazza is missing or disabled, so options still work without the swing.</summary>
        bool IsBatSwingAvailable => batSwing != null && batSwing.isActiveAndEnabled;

        MenuScreen currentScreen;
        bool isBusy;
        Action pendingAction;
        Camera mainCamera;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;

            pressPrompt = root.Q("press-prompt");
            menuPanel = root.Q("menu-panel");
            mainPanel = root.Q("main-panel");
            optionsPanel = root.Q("options-panel");
            creditsPanel = root.Q("credits-panel");
            impactFlash = root.Q("impact-flash");
            startButton = root.Q<Button>("start-button");
            optionsButton = root.Q<Button>("options-button");
            creditsButton = root.Q<Button>("credits-button");
            quitButton = root.Q<Button>("quit-button");
            optionsBackButton = root.Q<Button>("options-back-button");
            creditsBackButton = root.Q<Button>("credits-back-button");
            volumeSlider = root.Q<Slider>("volume-slider");
            fullscreenToggle = root.Q<Toggle>("fullscreen-toggle");

            startButton.clicked += () => Smash(startButton, StartGame);
            optionsButton.clicked += () => Smash(optionsButton, () => ShowScreen(MenuScreen.Options));
            creditsButton.clicked += () => Smash(creditsButton, () => ShowScreen(MenuScreen.Credits));
            quitButton.clicked += () => Smash(quitButton, QuitGame);
            optionsBackButton.clicked += () => Smash(optionsBackButton, () => ShowScreen(MenuScreen.Main));
            creditsBackButton.clicked += () => Smash(creditsBackButton, () => ShowScreen(MenuScreen.Main));

            volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            volumeSlider.RegisterValueChangedCallback(evt => GameSettings.MasterVolume = evt.newValue);
            fullscreenToggle.SetValueWithoutNotify(GameSettings.Fullscreen);
            fullscreenToggle.RegisterValueChangedCallback(evt => GameSettings.Fullscreen = evt.newValue);

            // Dazza points his bat at whatever the player hovers or moves focus to.
            mainCamera = Camera.main;
            VisualElement[] aimTargets = { startButton, optionsButton, creditsButton, quitButton, optionsBackButton, creditsBackButton, volumeSlider, fullscreenToggle };
            foreach (var aimTarget in aimTargets)
            {
                aimTarget.RegisterCallback<PointerEnterEvent>(_ => AimBatAt(aimTarget));
                aimTarget.RegisterCallback<FocusInEvent>(_ => AimBatAt(aimTarget));
            }

            pressPrompt.schedule.Execute(() => pressPrompt.ToggleInClassList(PromptDimClass)).Every(PromptPulseIntervalMs);

            ShowScreen(MenuScreen.Title);
        }

        void Update()
        {
            if (isBusy) return;

            if (currentScreen == MenuScreen.Title)
            {
                if (AnyInputPressed()) ShowScreen(MenuScreen.Main);
            }
            else if (currentScreen != MenuScreen.Main && BackPressed())
            {
                Button backButton = currentScreen == MenuScreen.Options ? optionsBackButton : creditsBackButton;
                Smash(backButton, () => ShowScreen(MenuScreen.Main));
            }
        }

        /// <summary>Dazza grabs his bat and smashes the button, then <paramref name="action"/> runs.</summary>
        void Smash(Button button, Action action)
        {
            if (isBusy) return;
            AimBatAt(button);
            isBusy = true;
            pendingAction = action;

            if (!IsBatSwingAvailable)
            {
                OnBatImpact(button);
                return;
            }
            batSwing.Swing(() => OnBatImpact(button));
        }

        void OnBatImpact(Button button)
        {
            SpawnSplinters(button);
            button.AddToClassList(SmashedClass);
            FlashScreen();
            ShakePanel();
            CameraController.Shake(impactShakeStrength, impactShakeDuration);
            HitStop.Play(impactHitStop);

            root.schedule.Execute(() =>
            {
                button.RemoveFromClassList(SmashedClass);
                isBusy = false;
                Action action = pendingAction;
                pendingAction = null;
                action?.Invoke();
            }).StartingIn((long)(delayAfterImpact * MillisecondsPerSecond));
        }

        /// <summary>Makes Dazza point his bat at the left end of <paramref name="target"/>, where its text starts.</summary>
        void AimBatAt(VisualElement target)
        {
            if (!IsBatSwingAvailable || mainCamera == null || isBusy) return;

            Rect bounds = target.worldBound;
            var aimPoint = new Vector2(bounds.xMin + AimInsetPixels, bounds.center.y);
            batSwing.AimAt(PanelToWorld(aimPoint));
        }

        /// <summary>Converts a UI panel position (pixels, y down) to a world position on the menu camera.</summary>
        Vector2 PanelToWorld(Vector2 panelPoint)
        {
            Rect panelRect = root.panel.visualTree.worldBound;
            var screenPoint = new Vector3(
                panelPoint.x / panelRect.width * Screen.width,
                Screen.height - panelPoint.y / panelRect.height * Screen.height,
                -mainCamera.transform.position.z);
            return mainCamera.ScreenToWorldPoint(screenPoint);
        }

        void SpawnSplinters(VisualElement target)
        {
            Rect bounds = target.worldBound;
            Vector2 center = root.WorldToLocal(bounds.center);
            float halfSpread = bounds.width * SplinterSpreadFraction * 0.5f;

            for (int i = 0; i < SplinterCount; i++)
            {
                var splinter = new VisualElement { pickingMode = PickingMode.Ignore };
                splinter.AddToClassList(SplinterClass);
                splinter.style.left = center.x + UnityEngine.Random.Range(-halfSpread, halfSpread);
                splinter.style.top = center.y;
                splinter.style.backgroundColor = SplinterColors[UnityEngine.Random.Range(0, SplinterColors.Length)];
                splinter.style.rotate = new Rotate(UnityEngine.Random.Range(0f, 180f));
                root.Add(splinter);

                // Knocked away from Dazza (to the right), with a little drop.
                Vector2 direction = UnityEngine.Random.insideUnitCircle.normalized;
                direction.x = Mathf.Abs(direction.x);
                float distance = UnityEngine.Random.Range(SplinterMinDistance, SplinterMaxDistance);
                float spin = UnityEngine.Random.Range(-SplinterMaxSpin, SplinterMaxSpin);

                splinter.schedule.Execute(() =>
                {
                    splinter.style.translate = new Translate(direction.x * distance, direction.y * distance + SplinterDropPixels);
                    splinter.style.rotate = new Rotate(spin);
                    splinter.style.opacity = 0f;
                }).StartingIn(SplinterLaunchDelayMs);
                splinter.schedule.Execute(splinter.RemoveFromHierarchy).StartingIn(SplinterLifetimeMs);
            }
        }

        void FlashScreen()
        {
            impactFlash.AddToClassList(FlashShowClass);
            impactFlash.schedule.Execute(() => impactFlash.RemoveFromClassList(FlashShowClass)).StartingIn(FlashDurationMs);
        }

        void ShakePanel()
        {
            int step = 0;
            menuPanel.schedule.Execute(() =>
            {
                step++;
                float strength = PanelShakePixels * (1f - (float)step / PanelShakeSteps);
                menuPanel.style.translate = step >= PanelShakeSteps
                    ? new StyleTranslate(StyleKeyword.Null)
                    : new StyleTranslate(new Translate(UnityEngine.Random.Range(-strength, strength), UnityEngine.Random.Range(-strength, strength)));
            }).Every(PanelShakeStepMs).Until(() => step >= PanelShakeSteps);
        }

        void ShowScreen(MenuScreen screen)
        {
            currentScreen = screen;
            bool isTitle = screen == MenuScreen.Title;

            pressPrompt.EnableInClassList(HiddenClass, !isTitle);
            menuPanel.EnableInClassList(HiddenClass, isTitle);
            if (isTitle && IsBatSwingAvailable) batSwing.Relax();
            // Remove the hidden pose a frame later so the USS transition plays.
            if (isTitle) menuPanel.AddToClassList(PanelHiddenClass);
            else menuPanel.schedule.Execute(() => menuPanel.RemoveFromClassList(PanelHiddenClass));

            mainPanel.EnableInClassList(HiddenClass, screen != MenuScreen.Main);
            optionsPanel.EnableInClassList(HiddenClass, screen != MenuScreen.Options);
            creditsPanel.EnableInClassList(HiddenClass, screen != MenuScreen.Credits);

            Focusable firstControl = screen switch
            {
                MenuScreen.Main => startButton,
                MenuScreen.Options => volumeSlider,
                MenuScreen.Credits => creditsBackButton,
                _ => null
            };
            // Delay focus so the key that opened this screen doesn't also press its first button.
            if (firstControl != null) menuPanel.schedule.Execute(firstControl.Focus).StartingIn(FocusDelayMs);
        }

        void StartGame() => SceneManager.LoadScene(gameSceneName);

        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static bool AnyInputPressed()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var gamepad = Gamepad.current;

            return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                || (gamepad != null && (gamepad.startButton.wasPressedThisFrame || gamepad.buttonSouth.wasPressedThisFrame));
        }

        static bool BackPressed()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;

            return (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
        }
    }
}
