using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Project-wide Adder settings, edited in Project Settings > Adder and stored in a Resources folder so
    /// players read them too: scheduling defaults, the boot set loaded at start, the panel transitions draw on,
    /// and the catalog of every Scene Set (so saves can find sets by id in a build).
    /// </summary>
    [HelpURL(AdderLinks.Settings)]
    public sealed class AdderProjectSettings : ScriptableObject
    {
        #region Public

        public const string ResourceName = "AdderProjectSettings";
        public const string DefaultAssetPath = "Assets/Settings/Resources/AdderProjectSettings.asset";

        [Header("Scheduling")]
        [Tooltip("Defaults of Adder.Settings when the game starts.")]
        public AdderSettings m_scheduling = new();

        [Space(10), Header("Startup")]
        [Tooltip("The persistent set with the player, cameras, managers and UI. Loaded when the game starts if Load Boot Set On Start is on.")]
        public SceneSet m_bootSet;

        [Tooltip("Load the boot set when the game starts, in players and in Play Mode. Press Play from any level scene: the boot set comes with it.")]
        public bool m_loadBootSetOnStart = true;

        [Space(10), Header("Presentation")]
        [Tooltip("UI Toolkit panel used by transitions (fades) and by default by Loading Screens.")]
        public PanelSettings m_panelSettings;

        [Tooltip("Transition used by Scene Set Loaders and Adder.SwitchTo(set, transition: null) when they ask for the default one.")]
        public AdderTransition m_defaultTransition;

        [Space(10), Header("Catalog")]
        [Tooltip("Every Scene Set of the project, kept up to date by the editor. Lets Adder.Find and saves resolve sets in a build.")]
        public SceneSet[] m_catalog = Array.Empty<SceneSet>();

        /// <summary>The settings asset, or null if the project has none (Project Settings > Adder creates it).</summary>
        public static AdderProjectSettings Instance
        {
            get
            {
                if (!_searched)
                {
                    _instance = Resources.Load<AdderProjectSettings>(ResourceName);
                    _searched = true;
                }
                return _instance;
            }
        }

        #endregion


        #region Private and Protected

        private static AdderProjectSettings _instance;
        private static bool _searched;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _searched = false;
        }

        /// <summary>After the first scene: it is already loaded, so a boot set that lists it adopts it instead of loading it twice.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var settings = Instance;
            if (settings == null || !settings.m_loadBootSetOnStart || settings.m_bootSet == null) return;
            Adder.Load(settings.m_bootSet, LoadPriority.High);
        }

        #endregion


        #region Main API

        /// <summary>A copy of the project's scheduling defaults, or the built-in defaults.</summary>
        public static AdderSettings CreateRuntimeSettings()
        {
            var settings = Instance;
            return settings != null && settings.m_scheduling != null ? JsonUtility.FromJson<AdderSettings>(JsonUtility.ToJson(settings.m_scheduling)) : new AdderSettings();
        }

        /// <summary>Lets the editor swap the instance after creating or reimporting the asset.</summary>
        internal static void SetInstance(AdderProjectSettings settings)
        {
            _instance = settings;
            _searched = true;
        }

        #endregion
    }
}
