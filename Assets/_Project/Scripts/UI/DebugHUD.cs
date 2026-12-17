using LastOrders.Combat;
using LastOrders.Enemies;
using LastOrders.Player;
using UnityEngine;

namespace LastOrders.UI
{
    /// <summary>
    /// Quick on-screen info while prototyping. Replace with a proper UI later.
    /// Put it on the GameSystems object and drag the Player in.
    /// </summary>
    public class DebugHUD : MonoBehaviour
    {
        const int FontSize = 22;
        const int BigFontSize = 64;
        const float PanelX = 20f;
        const float PanelY = 20f;
        const float PanelWidth = 500f;
        const float PanelHeight = 200f;
        const float BannerWidth = 400f;
        const float BannerHeight = 100f;
        const float BannerRightMargin = 40f;
        const float GoBlinkRate = 4f;
        const string GoMessage = "GO →";

        [SerializeField] Health playerHealth;
        [SerializeField] PlayerCombat playerCombat;
        [Tooltip("How long \"GO →\" stays on screen after a fight is cleared.")]
        [SerializeField] float goMessageDuration = 2f;

        GUIStyle style;
        GUIStyle bannerStyle;
        float goMessageUntil = -1f;

        void OnEnable() => EncounterZone.AnyEncounterCleared += ShowGoMessage;
        void OnDisable() => EncounterZone.AnyEncounterCleared -= ShowGoMessage;

        void ShowGoMessage(EncounterZone _) => goMessageUntil = Time.time + goMessageDuration;

        void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = FontSize, fontStyle = FontStyle.Bold };
            bannerStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = BigFontSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight
            };

            GUILayout.BeginArea(new Rect(PanelX, PanelY, PanelWidth, PanelHeight));
            if (playerHealth != null)
                GUILayout.Label($"HP: {playerHealth.Current} / {playerHealth.Max}", style);
            if (playerCombat != null)
            {
                GUILayout.Label($"Weapon: {playerCombat.Weapon.displayName}", style);
                if (playerCombat.HitCounter > 1)
                    GUILayout.Label($"{playerCombat.HitCounter} HIT COMBO!", style);
            }

            var encounter = EncounterZone.Active;
            if (encounter != null && encounter.CurrentWave > 0)
                GUILayout.Label($"Wave {encounter.CurrentWave} / {encounter.TotalWaves}", style);
            GUILayout.EndArea();

            bool blinkOn = Mathf.FloorToInt(Time.time * GoBlinkRate) % 2 == 0;
            if (Time.time < goMessageUntil && blinkOn)
            {
                var bannerRect = new Rect(Screen.width - BannerWidth - BannerRightMargin,
                                          (Screen.height - BannerHeight) * 0.5f, BannerWidth, BannerHeight);
                GUI.Label(bannerRect, GoMessage, bannerStyle);
            }
        }
    }
}
