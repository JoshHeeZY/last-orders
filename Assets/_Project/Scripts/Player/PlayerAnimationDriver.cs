using LastOrders.Animation;
using UnityEngine;

namespace LastOrders.Player
{
    /// <summary>
    /// Plays the player's combo swings on the <see cref="CutoutAnimator"/>, timed to the equipped weapon.
    /// Walking, hurt and death animations are handled by the animator itself.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    public class PlayerAnimationDriver : MonoBehaviour
    {
        const string FinisherMoveName = "Finisher";

        [Tooltip("The animator on the player's visual. Found in children if empty.")]
        [SerializeField] CutoutAnimator cutoutAnimator;
        [Tooltip("Move names for each combo hit before the finisher, in order. Repeats if the combo is longer.")]
        [SerializeField] string[] comboMoveNames = { "Swing1", "Swing2" };

        PlayerCombat combat;

        void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            if (cutoutAnimator == null) cutoutAnimator = GetComponentInChildren<CutoutAnimator>();
        }

        void OnEnable() => combat.AttackStarted += PlaySwing;
        void OnDisable() => combat.AttackStarted -= PlaySwing;

        void PlaySwing(int comboStep, bool finisher)
        {
            if (cutoutAnimator == null) return;

            string moveName = finisher || comboMoveNames.Length == 0
                ? FinisherMoveName
                : comboMoveNames[comboStep % comboMoveNames.Length];

            var weapon = combat.Weapon;
            cutoutAnimator.PlayAttack(moveName, weapon.windup, weapon.active, combat.RecoveryTime(finisher));
        }
    }
}
