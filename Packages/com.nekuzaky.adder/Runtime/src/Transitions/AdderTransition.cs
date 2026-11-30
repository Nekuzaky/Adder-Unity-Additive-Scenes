using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// How a scene change looks: fade to a colour, optionally show the Loading Screen while the scenes load,
    /// then fade back. Create one with Assets > Create > Adder > Transition, or <see cref="Fade"/> from code.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Transition", menuName = "Adder/Transition", order = 201)]
    [HelpURL(AdderLinks.Transitions)]
    public sealed class AdderTransition : ScriptableObject
    {
        #region Public

        [Header("Fade")]
        [Tooltip("The colour the screen fades to.")]
        public Color m_color = Color.black;

        [Tooltip("Seconds to fade out (to the colour), in unscaled time.")]
        [Min(0f)] public float m_fadeOutDuration = 0.35f;

        [Tooltip("Seconds to fade back in, in unscaled time.")]
        [Min(0f)] public float m_fadeInDuration = 0.35f;

        [Tooltip("Smooth the fades (ease in and out) instead of a linear fade.")]
        public bool m_smooth = true;

        [Space(10), Header("While loading")]
        [Tooltip("Show the enabled Loading Screen between the fades. Without one, the screen stays the fade colour.")]
        public bool m_showLoadingScreen = true;

        [Tooltip("Stay covered at least this long, in unscaled seconds, even if the scenes load faster.")]
        [Min(0f)] public float m_minimumDuration = 0.2f;

        [Tooltip("Pause the game (Time.timeScale = 0) while the screen is covered.")]
        public bool m_pauseTime;

        #endregion


        #region Main API

        /// <summary>A fade made by code.</summary>
        public static AdderTransition Fade(float fadeOut = 0.35f, float fadeIn = 0.35f, Color? color = null, bool showLoadingScreen = true)
        {
            var transition = CreateInstance<AdderTransition>();
            transition.name = "Fade";
            transition.m_fadeOutDuration = fadeOut;
            transition.m_fadeInDuration = fadeIn;
            transition.m_color = color ?? Color.black;
            transition.m_showLoadingScreen = showLoadingScreen;
            return transition;
        }

        /// <summary>Eased fade amount for a linear <paramref name="t"/> between 0 and 1.</summary>
        public float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return m_smooth ? t * t * (3f - 2f * t) : t;
        }

        #endregion
    }
}
