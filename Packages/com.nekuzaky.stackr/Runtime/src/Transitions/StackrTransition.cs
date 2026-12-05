using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// How a scene change looks: cover the screen (a fade, a wipe or a closing circle), optionally show the Loading
    /// Screen while the scenes load, then uncover it. Create one with Assets > Create > Stackr > Transition, or
    /// <see cref="Fade"/>, <see cref="Wipe"/> and <see cref="Circle"/> from code.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Transition", menuName = "Stackr/Transition", order = 201)]
    public sealed class StackrTransition : ScriptableObject
    {
        #region Public

        public enum Style
        {
            [Tooltip("The whole screen fades to the colour.")] Fade,
            [Tooltip("The colour slides across the screen, then slides away the same way.")] Wipe,
            [Tooltip("A circle closes on the centre of the screen, then opens again.")] Circle,
        }

        public enum WipeDirection
        {
            [Tooltip("The colour comes in from the right edge and moves to the left.")] Left,
            [Tooltip("The colour comes in from the left edge and moves to the right.")] Right,
            [Tooltip("The colour comes in from the bottom edge and moves up.")] Up,
            [Tooltip("The colour comes in from the top edge and moves down.")] Down,
        }

        [Header("Look")]
        [Tooltip("How the screen is covered: a fade, a wipe or a closing circle.")]
        public Style m_style = Style.Fade;

        [Tooltip("For a wipe: the way the colour moves across the screen.")]
        public WipeDirection m_direction = WipeDirection.Right;

        [Tooltip("The colour that covers the screen.")]
        public Color m_color = Color.black;

        [Tooltip("Optional picture shown at the centre of the cover, a logo for instance.")]
        public Texture2D m_image;

        [Tooltip("The largest share of the screen the picture may take, keeping its aspect.")]
        [Range(0.05f, 1f)] public float m_imageSize = 0.3f;

        [Tooltip("Optional UXML drawn over the cover, for a spinner or a custom layout.")]
        public VisualTreeAsset m_content;

        [Space(10), Header("Timing")]
        [Tooltip("Seconds to cover the screen, in unscaled time.")]
        [Min(0f)] public float m_fadeOutDuration = 0.35f;

        [Tooltip("Seconds to uncover the screen, in unscaled time.")]
        [Min(0f)] public float m_fadeInDuration = 0.35f;

        [Tooltip("Smooth the motion (ease in and out) instead of a linear one.")]
        public bool m_smooth = true;

        [Space(10), Header("While loading")]
        [Tooltip("Show the enabled Loading Screen while covered. Without one, the screen stays covered.")]
        public bool m_showLoadingScreen = true;

        [Tooltip("Stay covered at least this long, in unscaled seconds, even if the scenes load faster.")]
        [Min(0f)] public float m_minimumDuration = 0.2f;

        [Tooltip("Pause the game (Time.timeScale = 0) while the screen is covered.")]
        public bool m_pauseTime;

        #endregion


        #region Main API

        /// <summary>A fade made by code.</summary>
        public static StackrTransition Fade(float fadeOut = 0.35f, float fadeIn = 0.35f, Color? color = null, bool showLoadingScreen = true) =>
            Create("Fade", Style.Fade, fadeOut, fadeIn, color, showLoadingScreen);

        /// <summary>A wipe made by code: the colour slides across the screen towards <paramref name="direction"/>, then slides away.</summary>
        public static StackrTransition Wipe(WipeDirection direction = WipeDirection.Right, float wipeOut = 0.4f, float wipeIn = 0.4f, Color? color = null, bool showLoadingScreen = true)
        {
            var transition = Create("Wipe", Style.Wipe, wipeOut, wipeIn, color, showLoadingScreen);
            transition.m_direction = direction;
            return transition;
        }

        /// <summary>A circle made by code: it closes on the centre of the screen, then opens again.</summary>
        public static StackrTransition Circle(float close = 0.5f, float open = 0.5f, Color? color = null, bool showLoadingScreen = true) =>
            Create("Circle", Style.Circle, close, open, color, showLoadingScreen);

        /// <summary>Eased cover amount for a linear <paramref name="t"/> between 0 and 1.</summary>
        public float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return m_smooth ? t * t * (3f - 2f * t) : t;
        }

        internal static Vector2 WipeOffset(WipeDirection direction, float cover, bool uncovering)
        {
            var away = 1f - Mathf.Clamp01(cover);
            var distance = uncovering ? away : -away;
            return direction switch
            {
                WipeDirection.Left => new Vector2(-distance, 0f),
                WipeDirection.Right => new Vector2(distance, 0f),
                WipeDirection.Up => new Vector2(0f, -distance),
                _ => new Vector2(0f, distance),
            };
        }

        internal static float CircleOuterRadius(float width, float height) => 0.5f * Mathf.Sqrt(width * width + height * height) + 2f;

        internal static float CircleHoleRadius(float cover, float outerRadius) => (1f - Mathf.Clamp01(cover)) * outerRadius;

        #endregion


        #region Tools and Utilities

        private static StackrTransition Create(string name, Style style, float coverDuration, float uncoverDuration, Color? color, bool showLoadingScreen)
        {
            var transition = CreateInstance<StackrTransition>();
            transition.name = name;
            transition.m_style = style;
            transition.m_fadeOutDuration = coverDuration;
            transition.m_fadeInDuration = uncoverDuration;
            transition.m_color = color ?? Color.black;
            transition.m_showLoadingScreen = showLoadingScreen;
            return transition;
        }

        #endregion
    }
}
