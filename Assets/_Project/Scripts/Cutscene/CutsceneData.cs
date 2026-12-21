using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastOrders.Cutscene
{
    /// <summary>What a single cutscene step does. See <see cref="CutsceneStep"/> for which fields each one uses.</summary>
    public enum CutsceneStepType
    {
        /// <summary>Shows <c>speaker</c> and <c>text</c> in the dialogue box and waits for the player.</summary>
        Dialogue,
        /// <summary>Hides the dialogue box.</summary>
        HideDialogue,
        /// <summary>Blends <c>actorId</c>'s <see cref="CharacterPoser"/> to <c>poseName</c> over <c>duration</c>.</summary>
        Pose,
        /// <summary>Walks <c>actorId</c> to <c>position</c> at <c>value</c> units per second.</summary>
        WalkTo,
        /// <summary>Slides <c>actorId</c> to <c>position</c> over <c>duration</c> (props, lights).</summary>
        MoveTo,
        /// <summary>Turns <c>actorId</c> right (<c>value</c> &gt;= 0) or left.</summary>
        Face,
        /// <summary>Switches <c>actorId</c> on or off using <c>flag</c>.</summary>
        SetActive,
        /// <summary>Waits <c>duration</c> seconds.</summary>
        Wait,
        /// <summary>Moves the camera to <c>position</c> with orthographic size <c>value</c> over <c>duration</c>.</summary>
        Camera,
        /// <summary>Fades the screen to black opacity <c>value</c> (0 = clear, 1 = black) over <c>duration</c>.</summary>
        Fade,
        /// <summary>Shakes the camera with strength <c>value</c> for <c>duration</c>.</summary>
        Shake,
        /// <summary>Blends <c>actorId</c>'s 2D light to intensity <c>value</c> over <c>duration</c>.</summary>
        LightIntensity,
        /// <summary>Slides the cinematic letterbox bars in (<c>flag</c> on) or out.</summary>
        Letterbox,
        /// <summary>Plays <c>sound</c> once.</summary>
        Sound,
    }

    /// <summary>One step of a cutscene. Only the fields its <see cref="type"/> needs are used.</summary>
    [Serializable]
    public class CutsceneStep
    {
        public CutsceneStepType type;
        [Tooltip("Off = start this step and move straight on, so it runs alongside the next ones.")]
        public bool waitForCompletion = true;
        [Tooltip("Scene object to act on (its CutsceneActor id).")]
        public string actorId;
        public string speaker;
        [TextArea(2, 4)] public string text;
        public string poseName;
        public Vector2 position;
        [Tooltip("Seconds the step takes.")]
        public float duration;
        [Tooltip("Speed, opacity, camera size, shake strength, light intensity or facing, depending on the type.")]
        public float value;
        public bool flag;
        public AudioClip sound;
    }

    /// <summary>
    /// A cutscene as a list of steps played in order by <see cref="CutscenePlayer"/>.
    /// Make new ones with right-click > Create > Last Orders > Cutscene.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Orders/Cutscene", fileName = "NewCutscene")]
    public class CutsceneData : ScriptableObject
    {
        [Tooltip("Scene loaded when the cutscene ends or is skipped. Leave empty to stay in this scene.")]
        public string nextSceneName;
        public List<CutsceneStep> steps = new();
    }
}
